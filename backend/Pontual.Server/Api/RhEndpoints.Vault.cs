using Microsoft.EntityFrameworkCore;
using Pontual.Server.Data;
using Pontual.Server.Rh;

namespace Pontual.Server.Api;

/// <summary>O cofre da Central de RH: emissão do token de uso único e a tela do superadministrador.</summary>
public static partial class RhEndpoints
{
    private sealed record VaultBody(bool? RequireToken, string? AllowedIps);

    public static void MapVault(RouteGroupBuilder api)
    {
        // A Central de RH troca a chave fixa por um token que vale uma requisição só.
        api.MapPost("/rh/token", IssueTokenAsync).Rh().WithMetadata(new RhTokenIssueRoute()).RequireRateLimiting(TokenRateLimit);

        api.MapGet("/rh/vault", VaultAsync).Panel(Access);
        api.MapPut("/rh/vault", SaveVaultAsync).Panel(Access);
    }

    public const string TokenRateLimit = "rh-token";

    private static async Task<IResult> IssueTokenAsync(HttpContext context, PontualDb db, TimeProvider time, CancellationToken ct)
    {
        if (context.Items[RhKeys.ItemKey] is not RhApiKey key)
        {
            throw ApiError.BadRequest("O token é pedido pela Central de RH com a chave de API (Authorization: Bearer rhk_…).");
        }

        var (row, token) = await RhVault.IssueAsync(db, key, RhVault.Ip(context), time.GetUtcNow().UtcDateTime, ct);
        return Results.Ok(new { token, expiresAt = row.ExpiresAt, expiresIn = (int)RhVault.Lifetime.TotalSeconds, uses = 1 });
    }

    private static async Task<IResult> VaultAsync(HttpContext context, PontualDb db, TimeProvider time, CancellationToken ct)
    {
        Demand(context);
        var config = await RhVault.ConfigAsync(db, ct);
        var now = time.GetUtcNow().UtcDateTime;
        var keys = await db.RhApiKeys.AsNoTracking().OrderByDescending(k => k.CreatedAt).ToListAsync(ct);
        var tokens = await db.RhTokens.AsNoTracking().OrderByDescending(t => t.IssuedAt).Take(100).ToListAsync(ct);
        var since = now.AddDays(-1);
        return Results.Ok(new
        {
            requireToken = config.RequireToken, allowedIps = config.AllowedIps, lifetimeSeconds = (int)RhVault.Lifetime.TotalSeconds,
            keys = keys.Select(KeyView),
            issuedToday = await db.RhTokens.CountAsync(t => t.IssuedAt >= since, ct),
            tokens = tokens.Select(t => new
            {
                id = t.Id, key = t.KeyName, issuedAt = t.IssuedAt, expiresAt = t.ExpiresAt, issuedIp = t.IssuedIp,
                usedAt = t.UsedAt, route = t.UsedRoute, usedIp = t.UsedIp,
                state = t.UsedAt is not null ? "used" : t.ExpiresAt <= now ? "expired" : "waiting",
            }),
        });
    }

    private static async Task<IResult> SaveVaultAsync(HttpContext context, PontualDb db, AuditWriter audit, CancellationToken ct)
    {
        var admin = Demand(context);
        var body = await context.ReadBodyAsync<VaultBody>();
        var changes = new List<string>();
        if (body.RequireToken is { } require)
        {
            await SetTextAsync(db, TextSetting.RhRequireToken, require ? "1" : "0", ct);
            changes.Add(require ? "passou a exigir token por requisição" : "deixou de exigir token por requisição");
        }

        if (body.AllowedIps is not null)
        {
            var ips = RhVault.ParseIps(body.AllowedIps);
            if (ips.Length > 20 || ips.Any(ip => !System.Net.IPAddress.TryParse(ip, out _)))
            {
                throw ApiError.BadRequest("IP inválido. Escreva os IPs separados por vírgula, por exemplo 192.168.0.249.");
            }

            await SetTextAsync(db, TextSetting.RhAllowedIps, string.Join(",", ips), ct);
            changes.Add(ips.Length == 0 ? "liberou qualquer IP" : $"liberou os IPs {string.Join(", ", ips)}");
        }

        if (changes.Count > 0)
        {
            await audit.SaveAsync(db, AuditInfo.By(admin, "rh.vault", $"{admin.Name} mudou o cofre da Central de RH: {string.Join("; ", changes)}"), cancellationToken: ct);
        }

        return Results.NoContent();
    }

    private static async Task SetTextAsync(PontualDb db, string key, string value, CancellationToken ct)
    {
        var row = await db.TextSettings.FirstOrDefaultAsync(s => s.Key == key, ct);
        if (row is null)
        {
            db.TextSettings.Add(new TextSetting { Key = key, Value = value });
        }
        else
        {
            row.Value = value;
        }
    }
}
