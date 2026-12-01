using System.Net;
using System.Net.Http.Json;

namespace Pontual.Server.Tests.Api;

/// <summary>O cofre da Central de RH: a chave fixa só pede token; cada token vale uma requisição.</summary>
public sealed class RhVaultTests
{
    [Fact]
    public async Task Token_vale_uma_vez_e_a_chave_sozinha_para_de_abrir_as_rotas_quando_exigido()
    {
        using var app = new TestApp();
        var owner = await app.OwnerAsync();
        var key = (await owner.PostAsJsonAsync("/api/v1/rh/keys", new { name = "Central de RH" }).Json()).GetProperty("key").GetString()!;
        var withKey = app.Terminal(key);

        // Antes de exigir: a chave ainda abre as rotas (transição) e também pede token.
        Assert.True((await withKey.GetAsync("/api/v1/rh/manual/versions")).IsSuccessStatusCode);

        // Liga a exigência.
        Assert.True((await owner.PutAsJsonAsync("/api/v1/rh/vault", new { requireToken = true, allowedIps = "" })).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await withKey.GetAsync("/api/v1/rh/manual/versions")).StatusCode);

        var issued = await (await withKey.PostAsync("/api/v1/rh/token", null)).Json();
        var token = issued.GetProperty("token").GetString()!;
        Assert.StartsWith("rht_", token);
        Assert.Equal(120, issued.GetProperty("expiresIn").GetInt32());

        // Uma vez só.
        var withToken = app.Terminal(token);
        Assert.True((await withToken.GetAsync("/api/v1/rh/manual/versions")).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await withToken.GetAsync("/api/v1/rh/manual/versions")).StatusCode);

        // Token não emite token, e token inventado não passa.
        var other = (await (await withKey.PostAsync("/api/v1/rh/token", null)).Json()).GetProperty("token").GetString()!;
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.Terminal(other).PostAsync("/api/v1/rh/token", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.Terminal("rht_inventado").GetAsync("/api/v1/rh/manual/versions")).StatusCode);

        // IP fora da lista: recusado.
        Assert.True((await owner.PutAsJsonAsync("/api/v1/rh/vault", new { allowedIps = "192.168.0.249" })).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await withKey.PostAsync("/api/v1/rh/token", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync("/api/v1/rh/vault", new { allowedIps = "nao-e-ip" })).StatusCode);

        // O painel mostra o registro, sem o token.
        var vault = await owner.GetAsync("/api/v1/rh/vault").Json();
        Assert.True(vault.GetProperty("requireToken").GetBoolean());
        Assert.Contains(vault.GetProperty("tokens").EnumerateArray(), t => t.GetProperty("state").GetString() == "used" && t.GetProperty("route").GetString() == "GET /api/v1/rh/manual/versions");
        Assert.DoesNotContain(token, vault.GetRawText());

        // Chave revogada: os tokens dela também morrem.
        Assert.True((await owner.PutAsJsonAsync("/api/v1/rh/vault", new { allowedIps = "" })).IsSuccessStatusCode);
        var pending = (await (await withKey.PostAsync("/api/v1/rh/token", null)).Json()).GetProperty("token").GetString()!;
        var id = vault.GetProperty("keys")[0].GetProperty("id").GetString();
        await owner.DeleteAsync($"/api/v1/rh/keys/{id}");
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.Terminal(pending).GetAsync("/api/v1/rh/manual/versions")).StatusCode);
    }
}
