using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Pontual.Domain.Authorization;
using Pontual.Server.Data;
using Pontual.Server.Rh;

namespace Pontual.Server.Api;

/// <summary>
/// Conferência do login de TI para a Central de RH. O usuário "TI" de lá é um superadministrador ativo daqui: a
/// Central de RH manda o e-mail e a senha, e a Central só diz se conferem. Não abre sessão no painel, não devolve
/// nada além do nome e do e-mail, e a senha não fica guardada do lado de lá.
/// </summary>
public static partial class RhEndpoints
{
    private sealed record VerifyBody(string? Email, string? Password);

    private static async Task<IResult> VerifyLoginAsync(HttpContext context, PontualDb db, AuditWriter audit, IPasswordHasher<Admin> hasher, CancellationToken ct)
    {
        var caller = Caller(context);
        var body = await context.ReadBodyAsync<VerifyBody>();
        var email = Input.Clean(body.Email).ToLowerInvariant();
        var password = body.Password is { Length: <= 128 } ? body.Password : "";

        var admin = email.Length is > 0 and <= 254 ? await db.Admins.AsNoTracking().FirstOrDefaultAsync(a => a.Email == email, ct) : null;
        // A senha é conferida mesmo sem conta, para a resposta levar o mesmo tempo e não revelar quem existe.
        var result = hasher.VerifyHashedPassword(admin!, admin?.PasswordHash ?? AccountEndpoints.DummyHash.Value, password);
        if (admin is null || !admin.Active || admin.Role != Role.SuperAdmin || result == PasswordVerificationResult.Failed)
        {
            // Uma resposta só para e-mail desconhecido, senha errada, conta desativada e conta que não é superadministrador.
            throw new ApiError(StatusCodes.Status401Unauthorized, "E-mail ou senha incorretos.");
        }

        await audit.SaveAsync(db, caller.Audit("rh.auth.verify", $"{admin.Name} teve o login conferido para entrar na Central de RH"), cancellationToken: ct);
        return Results.Ok(new { contract = RhCentral.Contract, name = admin.Name, email = admin.Email });
    }
}
