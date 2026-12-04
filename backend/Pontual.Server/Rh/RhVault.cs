using Microsoft.EntityFrameworkCore;
using Pontual.Server.Api;
using Pontual.Server.Data;

namespace Pontual.Server.Rh;

/// <summary>Marca a única rota em que a chave fixa (<c>rhk_</c>) entra mesmo com o cofre exigindo token: a que emite o token.</summary>
public sealed record RhTokenIssueRoute;

/// <summary>
/// O cofre da Central de RH. A chave fixa (<c>rhk_</c>) só serve para pedir um token em <c>POST /api/v1/rh/token</c>;
/// cada token (<c>rht_</c>) vale para UMA requisição e expira em <see cref="Lifetime"/>. Cada token emitido fica
/// registrado em <see cref="RhToken"/> (quem pediu, de que IP, quando e em qual rota foi usado). Os IPs liberados e a
/// exigência do token ficam nas configurações, mudadas pelo superadministrador no painel.
/// </summary>
public static class RhVault
{
    public const string Prefix = "rht_";
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(2);
    /// <summary>Quanto tempo o registro de cada token fica guardado.</summary>
    private static readonly TimeSpan KeepLog = TimeSpan.FromDays(90);

    public sealed record Config(bool RequireToken, string[] AllowedIps);

    public static async Task<Config> ConfigAsync(PontualDb db, CancellationToken ct)
    {
        var rows = await db.TextSettings.AsNoTracking()
            .Where(s => s.Key == TextSetting.RhRequireToken || s.Key == TextSetting.RhAllowedIps)
            .ToDictionaryAsync(s => s.Key, s => s.Value, ct);
        var require = rows.TryGetValue(TextSetting.RhRequireToken, out var r) && r == "1";
        var ips = rows.TryGetValue(TextSetting.RhAllowedIps, out var i) ? i : "";
        return new Config(require, ParseIps(ips));
    }

    public static string[] ParseIps(string? text) =>
        (text ?? "").Split([',', ';', ' ', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.Ordinal).ToArray();

    public static string Ip(HttpContext context)
    {
        var ip = context.Connection.RemoteIpAddress;
        if (ip is null) return "";
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        return ip.ToString();
    }

    /// <summary>
    /// Confere quem chega com chave ou token nas rotas do RH. Devolve a chave dona do pedido ou lança 401/403.
    /// Lista de IPs vazia = qualquer IP (o painel avisa).
    /// </summary>
    public static async Task<RhApiKey> AuthenticateAsync(HttpContext context, Endpoint endpoint, string bearer, CancellationToken ct)
    {
        var db = context.RequestServices.GetRequiredService<PontualDb>();
        var now = context.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;
        var config = await ConfigAsync(db, ct);
        var ip = Ip(context);
        if (config.AllowedIps.Length > 0 && !config.AllowedIps.Contains(ip))
        {
            throw new ApiError(StatusCodes.Status403Forbidden, $"O IP {ip} não está liberado no cofre da Central de RH.");
        }

        if (bearer.StartsWith(Prefix, StringComparison.Ordinal))
        {
            if (endpoint.Metadata.GetMetadata<RhTokenIssueRoute>() is not null)
            {
                throw new ApiError(StatusCodes.Status401Unauthorized, "Para pedir um token novo use a chave de API (rhk_), não um token.");
            }

            var hash = Secrets.Sha256(bearer);
            var route = $"{context.Request.Method} {context.Request.Path}";
            if (route.Length > 200) route = route[..200];

            // Gasta o token numa operação só: dois pedidos com o mesmo token não passam os dois.
            var spent = await db.RhTokens
                .Where(t => t.TokenHash == hash && t.UsedAt == null && t.ExpiresAt > now)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.UsedAt, now).SetProperty(t => t.UsedRoute, route).SetProperty(t => t.UsedIp, ip), ct);
            if (spent == 0)
            {
                throw new ApiError(StatusCodes.Status401Unauthorized, "Token do RH inválido, vencido ou já usado. Peça outro em POST /api/v1/rh/token.");
            }

            var keyId = await db.RhTokens.AsNoTracking().Where(t => t.TokenHash == hash).Select(t => t.KeyId).FirstAsync(ct);
            return await db.RhApiKeys.FirstOrDefaultAsync(k => k.Id == keyId && k.RevokedAt == null, ct)
                ?? throw new ApiError(StatusCodes.Status401Unauthorized, "A chave que emitiu este token foi revogada.");
        }

        var key = await RhKeys.FindAsync(db, bearer, now, ct)
            ?? throw new ApiError(StatusCodes.Status401Unauthorized, "Chave de API do RH inválida ou revogada.");
        if (config.RequireToken && endpoint.Metadata.GetMetadata<RhTokenIssueRoute>() is null)
        {
            throw new ApiError(StatusCodes.Status401Unauthorized, "O cofre exige um token por requisição. Peça um em POST /api/v1/rh/token com a chave e mande o token (rht_…) no Authorization.");
        }

        return key;
    }

    /// <summary>Emite um token de uso único para a chave. Aproveita para apagar registros com mais de 90 dias.</summary>
    public static async Task<(RhToken Row, string Token)> IssueAsync(PontualDb db, RhApiKey key, string ip, DateTime now, CancellationToken ct)
    {
        var token = Prefix + Secrets.NewToken();
        var row = new RhToken
        {
            Id = Guid.NewGuid(), KeyId = key.Id, KeyName = key.Name, TokenHash = Secrets.Sha256(token),
            IssuedAt = now, ExpiresAt = now + Lifetime, IssuedIp = ip,
        };
        db.RhTokens.Add(row);
        await db.SaveChangesAsync(ct);

        var old = now - KeepLog;
        await db.RhTokens.Where(t => t.IssuedAt < old).ExecuteDeleteAsync(ct);
        return (row, token);
    }
}
