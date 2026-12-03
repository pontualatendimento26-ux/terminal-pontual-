using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Pontual.Server.Assistant;
using Pontual.Server.Data;

namespace Pontual.Server.Tests.Api;

/// <summary>
/// As personas de cliente do Agente RH dentro da Central Neural: a Central de RH envia, altera, aprova, rejeita e
/// devolve para proposta com a chave de API; o mapa do superadministrador mostra; a assistente e a base nunca leem.
/// Conteúdo FICTÍCIO.
/// </summary>
public sealed class RhPersonaTests
{
    private const string Secret = "PERSONA-FICTICIA-7d41";

    private sealed class Recorder : IAssistantModel
    {
        public List<string> Sent { get; } = [];

        public async Task<string?> AskAsync(AssistantRequest request, Func<string, Task> onText, CancellationToken ct)
        {
            Sent.Add(request.SharedInstructions + request.PersonalInstructions);
            await onText("ok");
            return "end_turn";
        }

        public Task<string> AskJsonAsync(AssistantJsonRequest request, CancellationToken ct)
        {
            Sent.Add(request.Instructions + request.Input);
            return Task.FromResult("""{"veredito":"correta","erros":[],"faltou":[],"explicacao":"ok"}""");
        }
    }

    [Fact]
    public async Task A_Central_de_RH_envia_aprova_e_rejeita_personas_e_o_mapa_mostra()
    {
        var model = new Recorder();
        using var app = new TestApp { AssistantModel = model };
        var owner = await app.OwnerAsync();
        await owner.PutAsJsonAsync("/api/v1/assistant/settings", new { apiKey = "sk-ant-teste-ficticio" });
        var rh = app.Terminal((await owner.PostAsJsonAsync("/api/v1/rh/keys", new { name = "Central de RH" }).Json()).GetProperty("key").GetString()!);

        // Enviar: nasce proposta; o id vem da Central de RH.
        var id = Guid.NewGuid();
        var body = new
        {
            code = "P-001", scenario = "Aposentada quer saber da portabilidade", temperament = "desconfiado", typicalObjection = "Acha que a parcela vai aumentar.",
            text = $"Cliente sintética de 68 anos. {Secret}", difficulty = 2,
            profile = new { ageRange = "60 a 69 anos", benefitType = "aposentadoria do INSS", product = "portabilidade" },
        };
        var created = await rh.PutAsJsonAsync($"/api/v1/rh/personas/{id}", body).Json();
        Assert.Equal(id, created.GetProperty("id").GetGuid());
        Assert.Equal("proposed", created.GetProperty("status").GetString());
        Assert.True(created.GetProperty("synthetic").GetBoolean());
        Assert.Equal("portabilidade", created.GetProperty("profile").GetProperty("product").GetString());

        // Aprovar com o nome de quem aprovou no RH; reenviar o mesmo conteúdo mantém a aprovação.
        var approved = await rh.PatchAsJsonAsync($"/api/v1/rh/personas/{id}", new { status = "approved", decidedBy = "Analista do RH" }).Json();
        Assert.Equal("approved", approved.GetProperty("status").GetString());
        Assert.Equal("Analista do RH", approved.GetProperty("decidedBy").GetString());
        Assert.Equal("approved", (await rh.PutAsJsonAsync($"/api/v1/rh/personas/{id}", body).Json()).GetProperty("status").GetString());
        // Conteúdo novo numa persona aprovada volta para proposta: a aprovação era do texto antigo.
        var edited = await rh.PutAsJsonAsync($"/api/v1/rh/personas/{id}", new { body.code, body.scenario, body.temperament, body.typicalObjection, text = $"Outro texto. {Secret}", body.difficulty, body.profile }).Json();
        Assert.Equal("proposed", edited.GetProperty("status").GetString());
        Assert.Equal("", edited.GetProperty("decidedBy").GetString());

        // Enviar já decidida (rejeitada, com motivo).
        var other = Guid.NewGuid();
        var rejected = await rh.PutAsJsonAsync($"/api/v1/rh/personas/{other}", new { code = "P-002", text = "Pensionista irritada.", status = "rejected", decidedBy = "Analista do RH", reason = "repetida" }).Json();
        Assert.Equal("rejected", rejected.GetProperty("status").GetString());
        Assert.Equal("repetida", rejected.GetProperty("reason").GetString());

        var list = await rh.GetAsync("/api/v1/rh/personas").Json();
        Assert.Equal("rh-analise/1", list.GetProperty("contract").GetString());
        Assert.Equal(2, list.GetProperty("total").GetInt32());
        Assert.Equal(1, (await rh.GetAsync("/api/v1/rh/personas?status=rejected").Json()).GetProperty("total").GetInt32());

        // Dados inválidos.
        async Task<HttpStatusCode> Put(object persona) => (await rh.PutAsJsonAsync($"/api/v1/rh/personas/{Guid.NewGuid()}", persona)).StatusCode;
        Assert.Equal(HttpStatusCode.BadRequest, await Put(new { text = "Sem código" }));
        Assert.Equal(HttpStatusCode.BadRequest, await Put(new { code = "P-003" }));
        Assert.Equal(HttpStatusCode.BadRequest, await Put(new { code = "P-003", text = "x", difficulty = 4 }));
        Assert.Equal(HttpStatusCode.BadRequest, await Put(new { code = "P-003", text = "x", status = "aprovada" }));
        Assert.Equal(HttpStatusCode.BadRequest, await Put(new { code = "P-003", profile = "texto em vez de objeto" }));
        Assert.Equal(HttpStatusCode.Conflict, await Put(new { code = "P-001", text = "Código de outra" }));
        Assert.Equal(HttpStatusCode.NotFound, (await rh.PatchAsJsonAsync($"/api/v1/rh/personas/{Guid.NewGuid()}", new { status = "approved" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await rh.PatchAsJsonAsync($"/api/v1/rh/personas/{id}", new { reason = "sem dizer o estado" })).StatusCode);
        // Como no schema rh: aprovar exige a dificuldade.
        Assert.Equal(HttpStatusCode.BadRequest, (await rh.PatchAsJsonAsync($"/api/v1/rh/personas/{other}", new { status = "approved" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, await Put(new { code = "P-004", text = "x", status = "approved" }));
        Assert.Equal(HttpStatusCode.BadRequest, (await rh.GetAsync("/api/v1/rh/personas?status=qualquer")).StatusCode);

        // O mapa do superadministrador recebe as personas; o de um administrador comum, não.
        var neural = await owner.GetAsync("/api/v1/neural").Json();
        Assert.Equal(2, neural.GetProperty("rhPersonas").GetArrayLength());
        var admin = await app.AdminAsync(owner, "Paula", "admin");
        var adminNeural = await admin.GetAsync("/api/v1/neural");
        if (adminNeural.IsSuccessStatusCode)
        {
            Assert.Equal(0, (await adminNeural.Json()).GetProperty("rhPersonas").GetArrayLength());
        }

        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync("/api/v1/rh/personas")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.CreateClient().GetAsync("/api/v1/rh/personas")).StatusCode);

        // Fora da base e da IA: a busca da base, a conferência e o cliente simulado não enxergam as personas guardadas.
        Assert.DoesNotContain(Secret, (await rh.GetAsync("/api/v1/rh/knowledge?q=PERSONA-FICTICIA").Json()).GetRawText());
        Assert.DoesNotContain(Secret, (await owner.GetAsync("/api/v1/neural/search?q=PERSONA-FICTICIA-7d41").Json()).GetRawText());
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PontualDb>();
            db.AssistantScripts.Add(new AssistantScript { Id = Guid.NewGuid(), Title = "Portabilidade", Content = "Na portabilidade a parcela não pode aumentar.", UpdatedAt = DateTime.UtcNow, CreatedAt = DateTime.UtcNow });
            db.SaveChanges();
            Assert.DoesNotContain(db.AssistantScripts.ToList(), s => (s.Title + s.Content).Contains(Secret));
        }

        await rh.PostAsJsonAsync("/api/v1/rh/knowledge/check", new { question = "Na portabilidade a parcela pode aumentar?", answer = "Não pode." }).Json();
        await rh.PostAsJsonAsync("/api/v1/rh/client/reaction", new { persona = new { product = "portabilidade parcela" } });
        Assert.NotEmpty(model.Sent);
        Assert.All(model.Sent, sent => Assert.DoesNotContain(Secret, sent));

        // Cada escrita fica na auditoria, em nome da chave, sem o texto da persona.
        var audit = (await owner.GetAsync("/api/v1/audit").Json()).GetRawText();
        Assert.Contains("enviou a persona de cliente P-001 do Agente RH", audit);
        Assert.Contains("aprovou a persona de cliente P-001", audit);
        Assert.DoesNotContain(Secret, audit);
    }
}
