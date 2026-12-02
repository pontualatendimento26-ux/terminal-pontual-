using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pontual.Server.Assistant;
using Pontual.Server.Data;

namespace Pontual.Server.Tests.Api;

/// <summary>
/// Tarefa N4: o desfecho do atendimento (a etapa do cartão do cliente no CRM) ligado ao atendimento e a quem conduziu.
/// Nomes, telefones e conversas são FICTÍCIOS.
/// </summary>
public sealed class RhOutcomeTests
{
    /// <summary>CRM de mentira: aceita o login e responde a etapa do cartão de cada telefone.</summary>
    private sealed class FakeCrm : HttpMessageHandler
    {
        public Dictionary<string, string> Stages { get; } = [];
        public int StageCalls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            const string stage = "/api/chat/cliente-funil/";
            object answer;
            if (path.StartsWith(stage, StringComparison.Ordinal))
            {
                StageCalls++;
                answer = Stages.TryGetValue(path[stage.Length..], out var etapa)
                    ? new { success = true, data = new { nome_canal = "Atendimento Portabilidade", nome_coluna = etapa } }
                    : new { success = false };
            }
            else
            {
                answer = new { success = true, token = "token-do-agente" };
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(answer), Encoding.UTF8, "application/json") });
        }
    }

    private static async Task<int> RefreshAsync(TestApp app, DateTime now)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await CrmOutcomes.RefreshAsync(
            scope.ServiceProvider.GetRequiredService<PontualDb>(), scope.ServiceProvider.GetRequiredService<CrmClient>(), now, 100, CancellationToken.None);
    }

    [Fact]
    public async Task Desfecho_do_CRM_fica_ligado_ao_atendimento_e_a_quem_conduziu()
    {
        var crm = new FakeCrm();
        using var app = new TestApp { ExtraServices = services => services.AddSingleton(new CrmClient(TimeProvider.System, crm)) };
        var owner = await app.OwnerAsync();
        await owner.PutAsJsonAsync("/api/v1/neural/crm/settings", new { url = "http://crm.test/", user = "IA_Pontual", password = "segredo", enabled = false }).Json();
        await app.ApprovedDeviceAsync(owner, "PC-01", "Maria Souza");
        await app.ApprovedDeviceAsync(owner, "PC-02", "Joana Lima");

        var now = DateTime.UtcNow;
        var at = now.Date.AddDays(-2).AddHours(15);
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PontualDb>();
            void Talk(string conversation, string phone, string sender, int each = 2)
            {
                for (var i = 0; i < each * 2; i++)
                {
                    db.CrmEvents.Add(new CrmEvent
                    {
                        At = at.AddMinutes(i), ConversationId = conversation, Contact = "Antonio Pereira Gomes", Phone = phone,
                        Author = i % 2 == 0 ? CrmAuthor.Client : CrmAuthor.Team, Sender = i % 2 == 0 ? "" : sender, Text = $"mensagem {i}",
                    });
                }
            }

            Talk("9001", "5561900000001", "Maria Souza Ribeiro");
            Talk("9002", "5561900000002", "Maria Souza Ribeiro");
            Talk("9003", "5561900000003", "Joana Lima");
            Talk("9004", "5561900000004", "Joana Lima");
            Talk("9005", "5561900000005", "Joana Lima", each: 1); // curta demais: não é atendimento
            db.SaveChanges();
        }

        crm.Stages["5561900000001"] = "Ganho";
        crm.Stages["5561900000002"] = "Perdido";
        crm.Stages["5561900000003"] = "Atendimento Inicial"; // em andamento (Digitação já contaria como fechou)

        // Antes da conferência: a resposta diz que ainda não há desfecho, em vez de inventar.
        var maria = (await owner.GetAsync("/api/v1/rh/attendants").Json()).EnumerateArray().Single(a => a.GetProperty("name").GetString() == "Maria Souza").GetProperty("id").GetString()!;
        Assert.False((await owner.GetAsync($"/api/v1/rh/attendants/{maria}/services").Json()).GetProperty("efficacyAvailable").GetBoolean());

        Assert.Equal(4, await RefreshAsync(app, now));
        Assert.Equal(4, crm.StageCalls);
        // Conferido há pouco não é conferido de novo.
        Assert.Equal(0, await RefreshAsync(app, now.AddHours(1)));

        // Quais atendimentos fecharam e quem os conduziu.
        var won = await owner.GetAsync("/api/v1/rh/outcomes").Json();
        Assert.Equal("rh-analise/1", won.GetProperty("contract").GetString());
        Assert.Equal(1, won.GetProperty("total").GetInt32());
        var item = Assert.Single(won.GetProperty("items").EnumerateArray());
        Assert.Equal("Maria Souza", item.GetProperty("attendantName").GetString());
        Assert.Equal(maria, item.GetProperty("attendantId").GetString());
        Assert.Equal("Ganho", item.GetProperty("stage").GetString());
        Assert.True(item.GetProperty("effective").GetBoolean());
        Assert.StartsWith("caso-", item.GetProperty("caseId").GetString());

        // A produção por atendente no período.
        var production = won.GetProperty("production").EnumerateArray().ToDictionary(p => p.GetProperty("attendantName").GetString()!);
        Assert.Equal((2, 1, 1, 0), (production["Maria Souza"].GetProperty("services").GetInt32(), production["Maria Souza"].GetProperty("won").GetInt32(), production["Maria Souza"].GetProperty("lost").GetInt32(), production["Maria Souza"].GetProperty("open").GetInt32()));
        Assert.Equal((2, 0, 0, 2), (production["Joana Lima"].GetProperty("services").GetInt32(), production["Joana Lima"].GetProperty("won").GetInt32(), production["Joana Lima"].GetProperty("lost").GetInt32(), production["Joana Lima"].GetProperty("open").GetInt32()));

        var all = await owner.GetAsync("/api/v1/rh/outcomes?result=all").Json();
        Assert.Equal(4, all.GetProperty("total").GetInt32());
        Assert.Equal(1, (await owner.GetAsync("/api/v1/rh/outcomes?result=lost").Json()).GetProperty("total").GetInt32());
        Assert.Equal(2, (await owner.GetAsync("/api/v1/rh/outcomes?result=open").Json()).GetProperty("total").GetInt32());
        Assert.Equal(0, (await owner.GetAsync("/api/v1/rh/outcomes?from=2020-01-01&to=2020-01-31&result=all").Json()).GetProperty("total").GetInt32());
        // Nada do cliente sai: nem nome, nem telefone, nem o número da conversa.
        foreach (var leaked in (string[])["Antonio", "Pereira", "55619", "9001", "9003"])
        {
            Assert.DoesNotContain(leaked, all.GetRawText());
        }

        // A lista de atendimentos da atendente passa a trazer a marcação.
        var services = await owner.GetAsync($"/api/v1/rh/attendants/{maria}/services").Json();
        Assert.True(services.GetProperty("efficacyAvailable").GetBoolean());
        var byStage = services.GetProperty("items").EnumerateArray().ToDictionary(s => s.GetProperty("stage").GetString()!, s => s.GetProperty("effective"));
        Assert.Equal(JsonValueKind.True, byStage["Ganho"].ValueKind);
        Assert.Equal(JsonValueKind.False, byStage["Perdido"].ValueKind);

        // A etapa mudou no CRM: na próxima conferência o atendimento passa a contar como fechado.
        crm.Stages["5561900000003"] = "Ganho";
        // E o CRM deixou de informar a etapa de quem já tinha fechado: a etapa vista não é apagada.
        crm.Stages.Remove("5561900000001");
        Assert.Equal(4, await RefreshAsync(app, now.AddDays(4)));
        Assert.Equal(2, (await owner.GetAsync("/api/v1/rh/outcomes").Json()).GetProperty("total").GetInt32());

        // As mensagens do CRM saem em 30 dias; o desfecho e quem conduziu continuam consultáveis.
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PontualDb>();
            db.CrmEvents.RemoveRange(db.CrmEvents);
            db.SaveChanges();
        }

        var later = await owner.GetAsync("/api/v1/rh/outcomes").Json();
        Assert.Equal(2, later.GetProperty("total").GetInt32());
        Assert.Contains("Joana Lima", later.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("attendantName").GetString()));

        // Erros e acesso.
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync("/api/v1/rh/outcomes?result=talvez")).StatusCode);
        var admin = await app.AdminAsync(owner, "Paula", "admin");
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync("/api/v1/rh/outcomes")).StatusCode);
    }
}
