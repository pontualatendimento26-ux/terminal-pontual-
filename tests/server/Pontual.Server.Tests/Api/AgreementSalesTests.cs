using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pontual.Server.Assistant;
using Pontual.Server.Data;

namespace Pontual.Server.Tests.Api;

/// <summary>
/// Ranking automático dos roteiros (cartão #25): cada venda fechada no CRM é lida uma vez pela IA e o ranking de cada banco
/// sai das vendas dos últimos 90 dias; a posição fixada pela gestão vale por cima. Clientes, conversas e vendas são FICTÍCIOS.
/// </summary>
public sealed partial class AgreementSalesTests
{
    private const string Key = "sk-ant-chave-de-teste-0123456789";

    /// <summary>IA de mentira: responde pelo "caso" escrito na conversa e guarda o que recebeu.</summary>
    private sealed partial class FakeModel : IAssistantModel
    {
        public Dictionary<string, Decision> Decisions { get; } = [];
        public List<AssistantJsonRequest> Requests { get; } = [];

        public Task<string?> AskAsync(AssistantRequest request, Func<string, Task> onText, CancellationToken ct) =>
            throw new NotSupportedException("O ranking não usa o chat.");

        public Task<string> AskJsonAsync(AssistantJsonRequest request, CancellationToken ct)
        {
            Requests.Add(request);
            var caso = Caso().Match(request.Input).Groups[1].Value;
            var decision = Decisions[caso];
            // O roteiro vem pelo título: a IA responde o número dele na lista que recebeu (a base de teste já tem a carga inicial).
            var number = decision.Title.Length == 0 ? 0
                : int.Parse(Regex.Match(request.AllInstructions, @"(?m)^(\d+)\. banco: [^|]+\| " + Regex.Escape(decision.Title) + @"( \||$)").Groups[1].Value);
            return Task.FromResult(JsonSerializer.Serialize(new
            {
                banco = decision.Bank, convenio = decision.Agreement, orgao = "", produto = "Portabilidade", roteiro = number, certeza = decision.Confidence, resumo = "Portabilidade aceita.",
            }));
        }

        [GeneratedRegex(@"caso (c\d+)")]
        private static partial Regex Caso();
    }

    /// <summary>CRM de mentira: aceita o login e devolve o cadastro do cliente (da lista do SIAPE).</summary>
    private sealed class FakeCrm : HttpMessageHandler
    {
        public int ClientCalls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            object answer = request.RequestUri!.AbsolutePath.StartsWith("/api/crm/", StringComparison.Ordinal)
                ? new { success = true, data = new { nome = "Cliente Fictício", banco = "BRB", orgao = "MINISTERIO DA SAUDE", liberado = "1500" } }
                : new { success = true, token = "token-do-agente" };
            if (request.RequestUri!.AbsolutePath.StartsWith("/api/crm/", StringComparison.Ordinal))
            {
                ClientCalls++;
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(answer), Encoding.UTF8, "application/json") });
        }
    }

    private sealed record Decision(string Title, string Bank, string Agreement, string Confidence = "alta");

    private const string DaycovalInss = "Roteiro de teste - Daycoval INSS";
    private const string DaycovalPrefeitura = "Roteiro de teste - Daycoval Prefeitura de Anápolis";
    private const string PanInss = "Roteiro de teste - PAN INSS";

    [Fact]
    public async Task Vendas_fechadas_viram_o_ranking_de_cada_banco_e_a_gestao_fixa_por_cima()
    {
        var model = new FakeModel();
        var crm = new FakeCrm();
        using var app = new TestApp { AssistantModel = model, ExtraServices = services => services.AddSingleton(new CrmClient(TimeProvider.System, crm)) };
        var owner = await app.OwnerAsync();
        await owner.PutAsJsonAsync("/api/v1/assistant/settings", new { apiKey = Key });
        await owner.PutAsJsonAsync("/api/v1/neural/crm/settings", new { url = "http://crm.test/", user = "IA_Pontual", password = "segredo", enabled = false }).Json();

        var now = DateTime.UtcNow;
        Guid daycovalInss, daycovalPrefeitura, panInss;
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PontualDb>();
            AssistantScript Script(string title, string bank, string details = "") => new()
            {
                Id = Guid.NewGuid(), Title = title, Content = $"Regras do roteiro {title}.", Bank = bank, Kind = KnowledgeKind.Script, DetailsJson = details,
                CreatedAt = now, UpdatedAt = now,
            };
            var scripts = new[]
            {
                Script(DaycovalInss, "Daycoval"),
                Script(DaycovalPrefeitura, "Daycoval", """{"orgao":"PREF. ANAPOLIS - GO","tipo":"Prefeitura"}"""),
                Script(PanInss, "PAN"),
                Script("Roteiro de teste - Safra INSS", "Safra"),
            };
            db.AssistantScripts.AddRange(scripts);
            (daycovalInss, daycovalPrefeitura, panInss) = (scripts[0].Id, scripts[1].Id, scripts[2].Id);

            void Sale(string id, string stage, bool messages = true)
            {
                db.CrmOutcomes.Add(new CrmOutcome { ConversationId = id, Stage = stage, StageSince = now.AddDays(-3), CheckedAt = now, Sender = "Maria Souza", FirstAt = now.AddDays(-5), LastAt = now.AddDays(-3) });
                if (!messages)
                {
                    return;
                }

                db.CrmEvents.Add(new CrmEvent { At = now.AddDays(-5), ConversationId = id, Contact = "Cliente Fictício", Phone = "5561900000" + id[1..].PadLeft(3, '0'), Author = CrmAuthor.Client, Text = $"Oi, quero a portabilidade (caso {id})" });
                db.CrmEvents.Add(new CrmEvent { At = now.AddDays(-5).AddMinutes(2), ConversationId = id, Contact = "Cliente Fictício", Phone = "5561900000" + id[1..].PadLeft(3, '0'), Author = CrmAuthor.Team, Sender = "Maria Souza", Text = "Vamos fazer pelo banco, combinado." });
            }

            Sale("c1", "Digitação");
            Sale("c2", "Cip");
            Sale("c3", "Pen. Assinatura");
            Sale("c4", "Aguardando Digitação");
            Sale("c5", "Digitação");
            Sale("c6", "Perdido");
            Sale("c7", "Digitação", messages: false);
            db.SaveChanges();
        }

        model.Decisions["c1"] = new(DaycovalPrefeitura, "Daycoval", "Servidor municipal");
        model.Decisions["c2"] = new(DaycovalPrefeitura, "Daycoval", "Servidor municipal", "media");
        model.Decisions["c3"] = new(DaycovalInss, "Daycoval", "INSS");
        model.Decisions["c4"] = new("", "banco daycoval", "SIAPE (servidor federal)");
        model.Decisions["c5"] = new(PanInss, "PAN", "INSS", "baixa");

        async Task<int> RefreshAsync()
        {
            await using var scope = app.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PontualDb>();
            var asked = await AgreementSales.RefreshAsync(db, model, scope.ServiceProvider.GetRequiredService<CrmClient>(), Key, now, 100, CancellationToken.None);
            await AgreementSales.RankAsync(db, now, CancellationToken.None);
            return asked;
        }

        Dictionary<Guid, AssistantScript> Scripts()
        {
            using var scope = app.Services.CreateScope();
            return scope.ServiceProvider.GetRequiredService<PontualDb>().AssistantScripts.AsNoTracking().ToDictionary(s => s.Id);
        }

        // Só as vendas fechadas com conversa vão para a IA; a perdida fica de fora e a sem mensagens conta sem banco.
        Assert.Equal(5, await RefreshAsync());
        Assert.Equal(5, model.Requests.Count);
        var request = model.Requests[0];
        Assert.Equal(AgreementSales.Model, request.Model);
        Assert.Contains($"banco: Daycoval | {DaycovalPrefeitura} | órgão: PREF. ANAPOLIS - GO | tipo: Prefeitura", request.AllInstructions);
        Assert.Contains("banco do contrato atual: BRB; órgão: MINISTERIO DA SAUDE", request.Input);
        Assert.Contains("(Maria Souza) Vamos fazer pelo banco", request.Input);
        Assert.Equal(5, crm.ClientCalls);

        using (var scope = app.Services.CreateScope())
        {
            var c1 = scope.ServiceProvider.GetRequiredService<PontualDb>().AgreementSales.AsNoTracking().Single(s => s.ConversationId == "c1");
            Assert.Equal((AgreementSaleSource.Ai, "alta", daycovalPrefeitura, "Daycoval"), (c1.Source, c1.Confidence, c1.ScriptId ?? Guid.Empty, c1.Bank));
        }

        var ranked = Scripts();
        Assert.Equal((1, 2, false), (ranked[daycovalPrefeitura].SalesRank, ranked[daycovalPrefeitura].SalesCount, ranked[daycovalPrefeitura].RankPinned));
        Assert.Equal("2 vendas fechadas nos últimos 90 dias (CRM)", ranked[daycovalPrefeitura].SalesNote);
        Assert.Equal((2, 1), (ranked[daycovalInss].SalesRank, ranked[daycovalInss].SalesCount));
        // Certeza baixa não entra no ranking.
        Assert.Equal((0, 0), (ranked[panInss].SalesRank, ranked[panInss].SalesCount));

        using (var scope = app.Services.CreateScope())
        {
            var sales = scope.ServiceProvider.GetRequiredService<PontualDb>().AgreementSales.AsNoTracking().ToDictionary(s => s.ConversationId);
            Assert.Equal(6, sales.Count);
            Assert.Equal("Daycoval", sales["c4"].Bank); // "banco daycoval" vira o nome da base
            Assert.Null(sales["c4"].ScriptId);
            Assert.Equal(AgreementSaleSource.NoConversation, sales["c7"].Source);
            Assert.DoesNotContain("c6", sales.Keys);
        }

        // A aba Roteiros recebe o resumo e as vendas sem roteiro na base.
        var overview = await owner.GetAsync("/api/v1/neural").Json();
        var summary = overview.GetProperty("sales");
        Assert.Equal((6, 3, 2, 1, 0), (summary.GetProperty("total").GetInt32(), summary.GetProperty("matched").GetInt32(), summary.GetProperty("unmatched").GetInt32(),
            summary.GetProperty("noConversation").GetInt32(), summary.GetProperty("waiting").GetInt32()));
        Assert.Contains(summary.GetProperty("withoutScript").EnumerateArray(), g => g.GetProperty("bank").GetString() == "Daycoval" && g.GetProperty("agreement").GetString() == "SIAPE (servidor federal)");
        var item = overview.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("id").GetGuid() == daycovalPrefeitura);
        Assert.Equal(2, item.GetProperty("salesCount").GetInt32());

        // Lida uma vez: a próxima rodada não paga de novo.
        Assert.Equal(0, await RefreshAsync());

        // A gestão fixa o INSS em 1º: a prefeitura desce para 2º. Voltar ao automático devolve a ordem das vendas.
        var pinned = await owner.PutAsJsonAsync($"/api/v1/neural/items/{daycovalInss}", new { salesRank = 1, salesNote = "Campanha de dezembro", rankPinned = true }).Json();
        Assert.True(pinned.GetProperty("rankPinned").GetBoolean());
        Assert.Equal((1, 2), (Scripts()[daycovalInss].SalesRank, Scripts()[daycovalPrefeitura].SalesRank));
        Assert.Equal("Campanha de dezembro", Scripts()[daycovalInss].SalesNote);
        await owner.PutAsJsonAsync($"/api/v1/neural/items/{daycovalInss}", new { rankPinned = false }).Json();
        Assert.Equal((2, 1), (Scripts()[daycovalInss].SalesRank, Scripts()[daycovalPrefeitura].SalesRank));

        // Tirar do ranking: o roteiro some da lista da IA mesmo vendendo.
        await owner.PutAsJsonAsync($"/api/v1/neural/items/{daycovalPrefeitura}", new { salesRank = 0, rankPinned = true }).Json();
        Assert.Equal((1, 0), (Scripts()[daycovalInss].SalesRank, Scripts()[daycovalPrefeitura].SalesRank));
        await owner.PutAsJsonAsync($"/api/v1/neural/items/{daycovalPrefeitura}", new { rankPinned = false }).Json();

        // Venda que caiu para Perdido deixa de contar.
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PontualDb>();
            db.CrmOutcomes.Single(o => o.ConversationId == "c1").Stage = "Perdido";
            db.SaveChanges();
        }

        Assert.Equal(0, await RefreshAsync());
        Assert.Equal((1, 1), (Scripts()[daycovalPrefeitura].SalesCount, Scripts()[daycovalInss].SalesCount));
    }
}
