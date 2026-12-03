using System.Net;
using System.Net.Http.Json;

namespace Pontual.Server.Tests.Api;

/// <summary>Tarefa N5: o manual de comportamento é versionado. Textos FICTÍCIOS.</summary>
public sealed class RhManualTests
{
    [Fact]
    public async Task Cada_mudanca_do_manual_vira_versao_com_data_autor_e_diferenca()
    {
        using var app = new TestApp();
        var owner = await app.OwnerAsync();

        // Sem manual ainda não há versão.
        Assert.Equal(0, (await owner.GetAsync("/api/v1/rh/manual/versions").Json()).GetProperty("versions").GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync("/api/v1/rh/manual")).StatusCode);

        var first = "Cumprimente pelo nome.\nPeça o contracheque.\nNunca prometa taxa.";
        var second = "Cumprimente pelo nome.\nPeça o contracheque e o documento.\nNunca prometa taxa.\nDiga o próximo passo.";
        Assert.Equal(HttpStatusCode.NoContent, (await owner.PutAsJsonAsync("/api/v1/neural/settings", new { manual = first, manualNote = "primeira versão" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.PutAsJsonAsync("/api/v1/neural/settings", new { manual = second, manualNote = "pedir documento e dizer o próximo passo" })).StatusCode);
        // Salvar o mesmo texto não cria versão.
        await owner.PutAsJsonAsync("/api/v1/neural/settings", new { manual = second });

        var list = await owner.GetAsync("/api/v1/rh/manual/versions").Json();
        Assert.Equal("rh-analise/1", list.GetProperty("contract").GetString());
        var versions = list.GetProperty("versions").EnumerateArray().ToList();
        Assert.Equal(2, versions.Count);
        var newest = versions[0];
        var oldest = versions[1];
        Assert.Equal("Paulo", newest.GetProperty("approvedBy").GetString());
        Assert.Equal("pedir documento e dizer o próximo passo", newest.GetProperty("note").GetString());
        Assert.True(newest.GetProperty("at").GetDateTime() >= oldest.GetProperty("at").GetDateTime());
        int v1 = oldest.GetProperty("version").GetInt32(), v2 = newest.GetProperty("version").GetInt32();
        Assert.True(v2 > v1);

        // A versão de agora, uma versão pelo número e a que valia numa data.
        var current = await owner.GetAsync("/api/v1/rh/manual").Json();
        Assert.Equal(v2, current.GetProperty("version").GetInt32());
        Assert.Equal(second, current.GetProperty("text").GetString());
        Assert.Equal(first, (await owner.GetAsync($"/api/v1/rh/manual?version={v1}").Json()).GetProperty("text").GetString());
        var today = DateTime.UtcNow.AddHours(-3).ToString("yyyy-MM-dd");
        Assert.Equal(v2, (await owner.GetAsync($"/api/v1/rh/manual?at={today}").Json()).GetProperty("version").GetInt32());
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync("/api/v1/rh/manual?at=2020-01-01")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync("/api/v1/rh/manual?at=01/01/2026")).StatusCode);

        // A diferença entre duas versões, linha a linha.
        var diff = await owner.GetAsync($"/api/v1/rh/manual/diff?from={v1}&to={v2}").Json();
        Assert.Equal(2, diff.GetProperty("added").GetInt32());
        Assert.Equal(1, diff.GetProperty("removed").GetInt32());
        var lines = diff.GetProperty("lines").EnumerateArray().Select(l => l.GetProperty("op").GetString() + l.GetProperty("text").GetString()).ToList();
        Assert.Equal(
            ["=Cumprimente pelo nome.", "-Peça o contracheque.", "+Peça o contracheque e o documento.", "=Nunca prometa taxa.", "+Diga o próximo passo."],
            lines);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync($"/api/v1/rh/manual/diff?from={v1}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"/api/v1/rh/manual/diff?from={v1}&to=9999")).StatusCode);

        // O mesmo texto editado pela outra tela (orientações gerais da assistente) também vira versão.
        await owner.PutAsJsonAsync("/api/v1/assistant/settings", new { instructions = second + "\nAgradeça no fim." });
        Assert.Equal(3, (await owner.GetAsync("/api/v1/rh/manual/versions").Json()).GetProperty("versions").GetArrayLength());

        // Só o superadministrador.
        var admin = await app.AdminAsync(owner, "Paula", "admin");
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync("/api/v1/rh/manual")).StatusCode);
    }
}
