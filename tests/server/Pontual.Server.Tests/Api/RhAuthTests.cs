using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Pontual.Server.Data;

namespace Pontual.Server.Tests.Api;

/// <summary>
/// Login de TI na Central de RH: a Central do TI só confere o e-mail e a senha de um superadministrador ativo.
/// Contas FICTÍCIAS.
/// </summary>
public sealed class RhAuthTests
{
    [Fact]
    public async Task Confere_o_login_so_de_superadministrador_ativo_e_nao_abre_sessao()
    {
        using var app = new TestApp();
        var owner = await app.OwnerAsync();
        await app.AdminAsync(owner, "Paula", "admin");
        var rh = app.Terminal((await owner.PostAsJsonAsync("/api/v1/rh/keys", new { name = "Central de RH" }).Json()).GetProperty("key").GetString()!);
        Task<HttpResponseMessage> Verify(string email, string password) => rh.PostAsJsonAsync("/api/v1/rh/auth/verify", new { email, password });

        // Superadministrador com a senha certa: nome e e-mail, e nada mais.
        var ok = await Verify(" PAULO@pontual.test ", TestApp.Password);
        var body = await ok.Json();
        Assert.Equal("Paulo", body.GetProperty("name").GetString());
        Assert.Equal(TestApp.OwnerEmail, body.GetProperty("email").GetString());
        Assert.Equal(["contract", "email", "name"], body.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        // Não abre sessão no painel: nenhum cookie volta.
        Assert.False(ok.Headers.Contains("Set-Cookie"));

        // Todos os outros casos respondem o mesmo 401, com a mesma mensagem.
        var wrong = await Verify(TestApp.OwnerEmail, "senha-errada");
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        var message = await wrong.ErrorAsync();
        foreach (var (email, password) in ((string, string)[])[("paula@pontual.test", TestApp.Password), ("ninguem@pontual.test", TestApp.Password), ("", ""), (TestApp.OwnerEmail, "")])
        {
            var refused = await Verify(email, password);
            Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);
            Assert.Equal(message, await refused.ErrorAsync());
        }

        // Superadministrador desativado deixa de entrar.
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PontualDb>();
            var second = new Admin { Id = Guid.NewGuid(), Name = "Carla", Email = "carla@pontual.test", Role = Pontual.Domain.Authorization.Role.SuperAdmin, Active = false, PasswordHash = db.Admins.Single(a => a.Email == TestApp.OwnerEmail).PasswordHash, CreatedAt = DateTime.UtcNow };
            db.Admins.Add(second);
            db.SaveChanges();
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await Verify("carla@pontual.test", TestApp.Password)).StatusCode);

        // Só com a chave do RH (ou o superadministrador logado): sem chave, nada.
        Assert.False((await app.CreateClient().PostAsJsonAsync("/api/v1/rh/auth/verify", new { email = TestApp.OwnerEmail, password = TestApp.Password })).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.Terminal("rhk_chave-que-nao-existe").PostAsJsonAsync("/api/v1/rh/auth/verify", new { email = TestApp.OwnerEmail, password = TestApp.Password })).StatusCode);

        // A conferência que deu certo fica na auditoria; a senha nunca.
        var audit = (await owner.GetAsync("/api/v1/audit").Json()).GetRawText();
        Assert.Contains("Paulo teve o login conferido para entrar na Central de RH", audit);
        Assert.DoesNotContain(TestApp.Password, audit);
    }
}
