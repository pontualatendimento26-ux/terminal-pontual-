using Microsoft.EntityFrameworkCore;
using Pontual.Domain.Audit;
using Pontual.Server.Api;
using Pontual.Server.Data;

namespace Pontual.Server.Rh;

/// <summary>Marca uma rota que a Central de RH pode chamar com a chave de API, além do superadministrador logado.</summary>
public sealed record RhKeyRoute;

/// <summary>Quem está chamando uma rota do RH: o superadministrador no painel ou a Central de RH com a chave.</summary>
public sealed record RhCaller(string Name, Admin? Admin, RhApiKey? Key)
{
    public AuditInfo Audit(string code, string text) =>
        Admin is not null ? AuditInfo.By(Admin, code, text) : new AuditInfo(ActorType.System, null, Name, code, text);
}

/// <summary>
/// A chave de API da Central de RH. É criada no painel pelo superadministrador, aparece uma vez só, fica guardada
/// como resumo criptográfico, vale apenas nas rotas <c>/api/v1/rh</c> marcadas com <see cref="RhKeyRoute"/> e pode
/// ser revogada a qualquer momento.
/// </summary>
public static class RhKeys
{
    public const string Prefix = "rhk_";
    public const string ItemKey = "pontual.rhkey";
    private const string Scheme = "Bearer ";
    private static readonly TimeSpan TouchEvery = TimeSpan.FromMinutes(5);

    /// <summary>A chave enviada no cabeçalho <c>Authorization: Bearer rhk_…</c>, ou nulo se não veio uma.</summary>
    public static string? Token(HttpContext context)
    {
        var header = context.Request.Headers.Authorization.ToString();
        if (!header.StartsWith(Scheme, StringComparison.OrdinalIgnoreCase) || header.Length > Scheme.Length + 128)
        {
            return null;
        }

        var token = header[Scheme.Length..].Trim();
        return token.StartsWith(Prefix, StringComparison.Ordinal) || token.StartsWith(RhVault.Prefix, StringComparison.Ordinal) ? token : null;
    }

    public static (RhApiKey Key, string Token) Create(string name, Admin admin, DateTime now)
    {
        var token = Prefix + Secrets.NewToken();
        return (new RhApiKey
        {
            Id = Guid.NewGuid(), Name = name, KeyHash = Secrets.Sha256(token), Prefix = token[..(Prefix.Length + 6)],
            CreatedAt = now, CreatedBy = admin.Name,
        }, token);
    }

    /// <summary>A chave válida (existente e não revogada) deste token; marca o último uso de tempos em tempos.</summary>
    public static async Task<RhApiKey?> FindAsync(PontualDb db, string token, DateTime now, CancellationToken ct)
    {
        var hash = Secrets.Sha256(token);
        var key = await db.RhApiKeys.FirstOrDefaultAsync(k => k.KeyHash == hash && k.RevokedAt == null, ct);
        if (key is not null && (key.LastUsedAt is not { } last || now - last > TouchEvery))
        {
            key.LastUsedAt = now;
            await db.SaveChangesAsync(ct);
        }

        return key;
    }
}
