using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Pontual.Server.Assistant;
using Pontual.Server.Data;

namespace Pontual.Server.Tests.Api;

/// <summary>
/// O banco de questões do Agente RH dentro da Central Neural: a Central de RH cria, altera, inativa e reativa com a
/// chave de API, e as questões (que têm gabarito) nunca chegam à base de conhecimento nem à IA. Conteúdo FICTÍCIO.
/// </summary>
public sealed class RhQuestionTests
{
    private const string Secret = "GABARITO-FICTICIO-91c2";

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
    public async Task A_Central_de_RH_cria_altera_inativa_e_reativa_questoes_e_so_isso()
    {
        var model = new Recorder();
        using var app = new TestApp { AssistantModel = model };
        var owner = await app.OwnerAsync();
        await owner.PutAsJsonAsync("/api/v1/assistant/settings", new { apiKey = "sk-ant-teste-ficticio" });
        var rh = app.Terminal((await owner.PostAsJsonAsync("/api/v1/rh/keys", new { name = "Central de RH" }).Json()).GetProperty("key").GetString()!);

        // Criar: o id vem da Central de RH.
        var id = Guid.NewGuid();
        var body = new
        {
            competence = "produto", type = "multiple_choice", statement = $"Na portabilidade, o que acontece com a parcela? {Secret}",
            alternatives = new[] { new { id = "a", text = "Pode aumentar" }, new { id = "b", text = "Não pode aumentar" } }, answer = "b", weight = 2,
        };
        var created = await rh.PutAsJsonAsync($"/api/v1/rh/questions/{id}", body).Json();
        Assert.Equal(id, created.GetProperty("id").GetGuid());
        Assert.True(created.GetProperty("active").GetBoolean());
        Assert.Equal("b", created.GetProperty("answer").GetString());
        Assert.Equal(2, created.GetProperty("alternatives").GetArrayLength());

        // Mandar de novo com o mesmo id altera o texto, sem duplicar.
        var changed = await rh.PutAsJsonAsync($"/api/v1/rh/questions/{id}", new
        {
            body.competence, body.type, statement = $"Na portabilidade, a parcela pode aumentar? {Secret}", body.alternatives, body.answer,
        }).Json();
        Assert.StartsWith("Na portabilidade, a parcela pode aumentar?", changed.GetProperty("statement").GetString());
        Assert.Equal(2, changed.GetProperty("weight").GetDouble());
        var written = Guid.NewGuid();
        await rh.PutAsJsonAsync($"/api/v1/rh/questions/{written}", new { competence = "conducao", type = "written", statement = "O cliente diz que vai pensar. O que você responde?" }).Json();
        var list = await rh.GetAsync("/api/v1/rh/questions").Json();
        Assert.Equal("rh-analise/1", list.GetProperty("contract").GetString());
        Assert.Equal(2, list.GetProperty("total").GetInt32());

        // Inativar e reativar; a questão nunca é apagada.
        var off = await rh.PatchAsJsonAsync($"/api/v1/rh/questions/{id}", new { active = false, reason = "enunciado confuso" }).Json();
        Assert.False(off.GetProperty("active").GetBoolean());
        Assert.Equal("enunciado confuso", off.GetProperty("inactiveReason").GetString());
        Assert.Equal(1, (await rh.GetAsync("/api/v1/rh/questions?active=true").Json()).GetProperty("total").GetInt32());
        // Alterar o texto de uma inativa não a religa.
        Assert.False((await rh.PutAsJsonAsync($"/api/v1/rh/questions/{id}", body).Json()).GetProperty("active").GetBoolean());
        var on = await rh.PatchAsJsonAsync($"/api/v1/rh/questions/{id}", new { active = true }).Json();
        Assert.True(on.GetProperty("active").GetBoolean());
        Assert.Equal("", on.GetProperty("inactiveReason").GetString());

        // Dados inválidos.
        async Task<HttpStatusCode> Put(object question) => (await rh.PutAsJsonAsync($"/api/v1/rh/questions/{Guid.NewGuid()}", question)).StatusCode;
        Assert.Equal(HttpStatusCode.BadRequest, await Put(new { competence = "produto", type = "multiple_choice", statement = "Sem gabarito", alternatives = body.alternatives }));
        Assert.Equal(HttpStatusCode.BadRequest, await Put(new { competence = "produto", type = "multiple_choice", statement = "Gabarito fora", alternatives = body.alternatives, answer = "z" }));
        Assert.Equal(HttpStatusCode.BadRequest, await Put(new { competence = "produto", type = "written", statement = "Escrita com gabarito", answer = "a" }));
        Assert.Equal(HttpStatusCode.BadRequest, await Put(new { competence = "produto", type = "verdadeiro_falso", statement = "Tipo que não existe" }));
        Assert.Equal(HttpStatusCode.BadRequest, await Put(new { competence = "produto", type = "written", statement = " " }));
        Assert.Equal(HttpStatusCode.NotFound, (await rh.PatchAsJsonAsync($"/api/v1/rh/questions/{Guid.NewGuid()}", new { active = false })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await rh.PatchAsJsonAsync($"/api/v1/rh/questions/{id}", new { reason = "sem dizer o estado" })).StatusCode);

        // A chave do RH continua sem alcançar nada fora do Agente RH, nem para ler nem para escrever.
        Assert.False((await rh.GetAsync("/api/v1/neural")).IsSuccessStatusCode);
        Assert.False((await rh.PostAsJsonAsync("/api/v1/neural/items", new { title = "Invasão", content = "x", kind = "knowledge" })).IsSuccessStatusCode);
        Assert.False((await rh.PutAsJsonAsync("/api/v1/neural/settings", new { manual = "texto trocado pela chave do RH" })).IsSuccessStatusCode);
        Assert.False((await rh.PutAsJsonAsync("/api/v1/assistant/settings", new { instructions = "x" })).IsSuccessStatusCode);
        Assert.Equal(0, (await owner.GetAsync("/api/v1/rh/manual/versions").Json()).GetProperty("versions").GetArrayLength());
        // Sem chave e sem login, nada.
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.CreateClient().GetAsync("/api/v1/rh/questions")).StatusCode);
        var admin = await app.AdminAsync(owner, "Paula", "admin");
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync("/api/v1/rh/questions")).StatusCode);

        // As questões têm gabarito: não aparecem na busca da base, nem na conferência de resposta, nem em tabela de conhecimento.
        Assert.DoesNotContain(Secret, (await rh.GetAsync("/api/v1/rh/knowledge?q=portabilidade+parcela+GABARITO").Json()).GetRawText());
        Assert.DoesNotContain(Secret, (await owner.GetAsync("/api/v1/neural/search?q=GABARITO-FICTICIO-91c2").Json()).GetRawText());
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PontualDb>();
            db.AssistantScripts.Add(new AssistantScript { Id = Guid.NewGuid(), Title = "Portabilidade", Content = "Na portabilidade a parcela não pode aumentar.", UpdatedAt = DateTime.UtcNow, CreatedAt = DateTime.UtcNow });
            db.SaveChanges();
            Assert.DoesNotContain(db.AssistantScripts.ToList(), s => (s.Title + s.Content).Contains(Secret));
            Assert.DoesNotContain(db.KnowledgeSuggestions.ToList(), s => (s.Title + s.Detail + s.ProposedContent).Contains(Secret));
        }

        await rh.PostAsJsonAsync("/api/v1/rh/knowledge/check", new { question = "Na portabilidade a parcela pode aumentar?", answer = "Não pode." }).Json();
        await rh.PostAsJsonAsync("/api/v1/rh/client/reaction", new { persona = new { product = "portabilidade parcela" } });
        Assert.NotEmpty(model.Sent);
        Assert.All(model.Sent, sent => Assert.DoesNotContain(Secret, sent));

        // Cada escrita fica na auditoria, em nome da chave.
        var audit = (await owner.GetAsync("/api/v1/audit").Json()).GetRawText();
        Assert.Contains("Central de RH (chave Central de RH) criou uma questão do Agente RH", audit);
        Assert.Contains("inativou uma questão do Agente RH", audit);
        Assert.DoesNotContain(Secret, audit);
    }
}
