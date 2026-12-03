using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pontual.Server.Assistant;
using Pontual.Server.Data;

namespace Pontual.Server.Tests.Api;

/// <summary>Funil de atendimento: saudação na hora para o cliente de tráfego que acabou de escrever. Clientes FICTÍCIOS.</summary>
public sealed class FunnelTests
{
    private const string Key = "sk-ant-chave-de-teste-0123456789";

    private sealed class FakeModel : IAssistantModel
    {
        public Queue<object> Answers { get; } = new();
        public List<AssistantJsonRequest> Requests { get; } = [];

        public Task<string?> AskAsync(AssistantRequest request, Func<string, Task> onText, CancellationToken ct) => throw new NotSupportedException();

        public Task<string> AskJsonAsync(AssistantJsonRequest request, CancellationToken ct)
        {
            Requests.Add(request);
            return Task.FromResult(JsonSerializer.Serialize(Answers.Count > 0 ? Answers.Dequeue() : new { tipo = "nenhum", certeza = "baixa", motivo = "sem assunto" }));
        }
    }

    /// <summary>CRM de mentira: a conversa do cliente (com ou sem a etiqueta), o histórico e o envio.</summary>
    private sealed class FakeCrm : HttpMessageHandler
    {
        public List<(string Method, string Path, string Body)> Calls { get; } = [];
        public object[] Tags { get; set; } = [new { id = 5, name = "TRÁFEGO" }];
        public object[] History { get; set; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
            var path = request.RequestUri!.AbsolutePath;
            Calls.Add((request.Method.Method, path, body));
            object answer = path switch
            {
                "/login" => new { success = true, token = "token" },
                "/api/sessions" => new object[] { new { id = "Kamila_4", canal_id = 4 } },
                "/api/chat/contacts" => new
                {
                    success = true, temMais = false,
                    chats = new object[] { new { chat_id = "5561999990000@c.us", tags = Tags, canais = new object[] { new { bot_id = "Kamila_4", responsavel_id = "8" } } } },
                },
                "/api/chat/messages" => new { success = true, messages = History },
                "/api/tags" when request.Method == HttpMethod.Get => new object[] { new { id = 7, name = "Atendida pela IA" } },
                "/api/tags" or "/api/chat/tags/toggle" => new { success = true },
                "/api/agente-externo/v1/usuarios" => new object[] { new { id = "8", nome = "Kamila Oliveira Borges" }, new { id = "12", nome = "Sarah Lima" } },
                _ when path.EndsWith("/mensagens", StringComparison.Ordinal) => new { success = true, id = "3EB0" },
                _ => new { success = false, message = "rota desconhecida" },
            };
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(answer), Encoding.UTF8, "application/json") };
        }

        public List<string> Sent => [.. Calls.Where(c => c.Path.EndsWith("/mensagens", StringComparison.Ordinal)).Select(c => JsonDocument.Parse(c.Body).RootElement.GetProperty("texto").GetString()!)];
    }

    private static object Aviso(string conversa, string texto, bool fromMe = false, string remetente = "") => new
    {
        funil = new { id = "4", nome = "Atendimento Portabilidade" },
        contato = new { nome = "MARIA SOUZA", telefone = "5561999990000" },
        conversa = new { id = conversa, linha = new { id = "Kamila_4", nome = "Kamilinha | 22", numero = "556182378969" } },
        mensagem = new { texto, direcao = fromMe ? "enviada" : "recebida", enviadaEm = DateTime.UtcNow.ToString("O") },
        remetente = new { nome = fromMe ? remetente : "Maria Souza", papel = fromMe ? "atendente" : "cliente" },
    };

    private static async Task<(TestApp App, FakeModel Model, FakeCrm Crm, HttpClient Owner, string Webhook, Guid TypeId)> SetupAsync()
    {
        var model = new FakeModel();
        var crm = new FakeCrm();
        var app = new TestApp { AssistantModel = model, ExtraServices = services => services.AddSingleton(new CrmClient(TimeProvider.System, crm)) };
        var owner = await app.OwnerAsync();
        await owner.PutAsJsonAsync("/api/v1/assistant/settings", new { apiKey = Key });
        var saved = await owner.PutAsJsonAsync("/api/v1/neural/crm/settings", new { url = "http://crm.test/", user = "IA_Pontual", password = "segredo", enabled = true }).Json();
        var webhook = new Uri(saved.GetProperty("webhookUrl").GetString()!).AbsolutePath;

        var created = await owner.PostAsJsonAsync("/api/v1/neural/funnel/types", new
        {
            name = "Portabilidade INSS", description = "Aposentado do INSS que quer baixar a parcela",
            examples = "Olá! Quero saber da portabilidade do meu empréstimo do INSS\nVi o anúncio da redução de parcela",
            steps = "1. Confirmar se é aposentado\n2. Pedir o extrato do Meu INSS", greeting = "Olá, {nome}! Vi que você quer baixar a parcela. Você é aposentado?",
        }).Json();
        var typeId = created.GetProperty("types")[0].GetProperty("id").GetGuid();
        await owner.PostAsJsonAsync("/api/v1/neural/funnel/types", new { name = "SIAPE", examples = "Sou servidor federal e quero saber da margem" });
        var greeting = await owner.PutAsJsonAsync($"/api/v1/neural/funnel/types/{typeId}/greetings", new { attendant = "Kamila Oliveira Borges", text = "Oii {nome} 😊 aqui é a Kamila! Você recebe pelo INSS?" });
        Assert.Equal(HttpStatusCode.OK, greeting.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.PutAsJsonAsync("/api/v1/neural/funnel/settings", new { enabled = true })).StatusCode);
        return (app, model, crm, owner, webhook, typeId);
    }

    private static async Task<FunnelRun.Outcome> RunAsync(TestApp app, string conversa, bool lastCheck = true)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await FunnelRun.HandleAsync(scope.ServiceProvider, conversa, lastCheck, CancellationToken.None);
    }

    private static async Task<List<FunnelLead>> LeadsAsync(TestApp app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<PontualDb>().FunnelLeads.AsNoTracking().ToListAsync();
    }

    [Fact]
    public void Nome_e_saudacao()
    {
        Assert.Equal("Roseni", FunnelAgent.FirstName("ROSENI FERREIRA VAPOR"));
        Assert.Equal("", FunnelAgent.FirstName("Deus é fiel 🙏"));
        Assert.Equal("", FunnelAgent.FirstName("5561999"));
        Assert.Equal("Olá, Roseni! Tudo bem?", FunnelAgent.Fill("Olá, {nome}! Tudo bem?", "roseni"));
        Assert.Equal("Olá! Tudo bem?", FunnelAgent.Fill("Olá, {nome}! Tudo bem?", ""));
        Assert.Equal("Oi, tudo bem?", FunnelAgent.Fill("Oi {nome}, tudo bem?", "~"));
        Assert.True(FunnelAgent.SamePerson("Kamila", "Kamila Oliveira Borges"));
        Assert.False(FunnelAgent.SamePerson("Ana", "Anabela Souza"));
    }

    [Fact]
    public void Reconhece_o_tipo_pela_frase_e_nao_chuta_cumprimento()
    {
        var inss = new FunnelType { Id = Guid.NewGuid(), Name = "INSS", Enabled = true, Examples = "Olá! Quero saber da portabilidade do meu empréstimo do INSS" };
        var siape = new FunnelType { Id = Guid.NewGuid(), Name = "SIAPE", Enabled = true, Examples = "Sou servidor federal e quero saber da margem" };
        Assert.Equal("INSS", FunnelAgent.ByPhrase([inss, siape], "Olá!! Quero saber da PORTABILIDADE do meu empréstimo do INSS, por favor")?.Type.Name);
        Assert.Equal("SIAPE", FunnelAgent.ByPhrase([inss, siape], "sou servidor federal quero saber da margem")?.Type.Name);
        Assert.Null(FunnelAgent.ByPhrase([inss, siape], "Olá, tudo bem?"));
        Assert.Null(FunnelAgent.ByPhrase([inss, siape], "oi"));
    }

    [Fact]
    public void Etapa_do_crm_so_anda_para_frente()
    {
        Assert.Equal("digitacao", FunnelAgent.StageFromCrm("Aguardando Digitação"));
        Assert.Equal("perdido", FunnelAgent.StageFromCrm("Perdido"));
        Assert.Equal("ganho", FunnelAgent.StageFromCrm("Ganho"));
        Assert.Equal("", FunnelAgent.StageFromCrm("Coluna esquisita"));
        Assert.Equal("proposta", FunnelAgent.Advance("qualificacao", "proposta"));
        Assert.Null(FunnelAgent.Advance("documentos", "proposta"));
        Assert.Equal("perdido", FunnelAgent.Advance("documentos", "perdido"));
    }

    [Fact]
    public void Historico_mostra_quem_nao_e_contato_novo()
    {
        var now = DateTime.UtcNow;
        Assert.Null(FunnelAgent.NotNew([new CrmLost.Message(now, false, "", "Olá", "1")], now));
        Assert.NotNull(FunnelAgent.NotNew([new CrmLost.Message(now, true, "Externo", "Oi", "1")], now));
        Assert.NotNull(FunnelAgent.NotNew([new CrmLost.Message(now, true, "FLUXO: WhatsApp | Chegada do cliente", "Olá, me chamo Ana", "1")], now));
        Assert.NotNull(FunnelAgent.NotNew([new CrmLost.Message(now.AddDays(-3), false, "", "oi", "1")], now));
        Assert.True(FunnelAgent.IsHuman("Kamila Oliveira Borges"));
        Assert.False(FunnelAgent.IsHuman("FLUXO: WhatsApp | Aviso de feriado"));
        Assert.False(FunnelAgent.IsHuman("IA_Pontual"));
    }

    [Fact]
    public async Task Cliente_de_trafego_recebe_na_hora_a_saudacao_da_atendente_dele()
    {
        var (app, _, crm, owner, webhook, _) = await SetupAsync();
        await using var _app = app;
        await owner.PostAsJsonAsync(webhook, Aviso("900", "Olá! Quero saber da portabilidade do meu empréstimo do INSS"));

        Assert.Equal(FunnelRun.Outcome.Done, await RunAsync(app, "900"));
        var lead = Assert.Single(await LeadsAsync(app));
        Assert.Equal((FunnelLeadStatus.Sent, "saudacao", "Portabilidade INSS", "frase", "Kamila Oliveira Borges"), (lead.Status, lead.Stage, lead.TypeName, lead.TypeHow, lead.Attendant));
        Assert.Equal("Oii Maria 😊 aqui é a Kamila! Você recebe pelo INSS?", Assert.Single(crm.Sent));
        Assert.Contains(crm.Calls, c => c.Path == "/api/chat/tags/toggle");

        // A resposta do cliente leva à Qualificação, sem outra saudação.
        await owner.PostAsJsonAsync(webhook, Aviso("900", "Sou aposentada sim"));
        Assert.Equal(FunnelRun.Outcome.Done, await RunAsync(app, "900"));
        Assert.Equal("qualificacao", Assert.Single(await LeadsAsync(app)).Stage);
        Assert.Single(crm.Sent);
    }

    [Fact]
    public async Task Sem_a_etiqueta_atendente_ja_respondeu_ou_funil_desligado_nada_sai()
    {
        var (app, _, crm, owner, webhook, _) = await SetupAsync();
        await using var _app = app;

        crm.Tags = [new { id = 3, name = "Quente" }];
        await owner.PostAsJsonAsync(webhook, Aviso("901", "Olá! Quero saber da portabilidade do meu empréstimo do INSS"));
        Assert.Equal(FunnelRun.Outcome.CheckTagAgain, await RunAsync(app, "901", lastCheck: false));
        Assert.Equal(FunnelRun.Outcome.Ignore, await RunAsync(app, "901"));

        crm.Tags = [new { id = 5, name = "tráfego" }];
        await owner.PostAsJsonAsync(webhook, Aviso("902", "Olá! Quero saber da portabilidade do meu empréstimo do INSS"));
        await owner.PostAsJsonAsync(webhook, Aviso("902", "Bom dia! Já te mando a simulação", fromMe: true, remetente: "Sarah Lima"));
        Assert.Equal(FunnelRun.Outcome.Ignore, await RunAsync(app, "902"));

        // Cliente antigo: a atendente já falou com ele nesta linha.
        crm.History = [new { type = "chat", body = "Oi Maria", is_from_me = true, sent_by_name = "Externo", timestamp = DateTimeOffset.UtcNow.AddDays(-20).ToUnixTimeMilliseconds() }];
        await owner.PostAsJsonAsync(webhook, Aviso("903", "Olá! Quero saber da portabilidade do meu empréstimo do INSS"));
        Assert.Equal(FunnelRun.Outcome.Done, await RunAsync(app, "903"));
        Assert.Equal(FunnelLeadStatus.Skipped, Assert.Single(await LeadsAsync(app)).Status);

        await owner.PutAsJsonAsync("/api/v1/neural/funnel/settings", new { enabled = false });
        crm.History = [];
        await owner.PostAsJsonAsync(webhook, Aviso("904", "Olá! Quero saber da portabilidade do meu empréstimo do INSS"));
        Assert.Equal(FunnelRun.Outcome.Ignore, await RunAsync(app, "904"));
        Assert.Empty(crm.Sent);
    }

    [Fact]
    public async Task Tipo_nao_reconhecido_espera_e_a_escolha_manda_e_ensina()
    {
        var (app, model, crm, owner, webhook, typeId) = await SetupAsync();
        await using var _app = app;
        model.Answers.Enqueue(new { tipo = "Portabilidade INSS", certeza = "baixa", motivo = "palpite" });
        await owner.PostAsJsonAsync(webhook, Aviso("905", "boa tarde, vi a propaganda de vocês"));

        Assert.Equal(FunnelRun.Outcome.Done, await RunAsync(app, "905"));
        var lead = Assert.Single(await LeadsAsync(app));
        Assert.Equal((FunnelLeadStatus.Waiting, "mensagem"), (lead.Status, lead.Stage));
        Assert.Empty(crm.Sent);
        Assert.Single(model.Requests);

        var sent = await owner.PostAsJsonAsync($"/api/v1/neural/funnel/leads/{lead.Id}/send", new { typeId });
        Assert.Equal(HttpStatusCode.OK, sent.StatusCode);
        var view = await sent.Json();
        Assert.Contains("boa tarde, vi a propaganda de vocês", view.GetProperty("types")[0].GetProperty("examples").GetString());
        Assert.Equal((FunnelLeadStatus.Sent, "pessoa"), (Assert.Single(await LeadsAsync(app)).Status, Assert.Single(await LeadsAsync(app)).TypeHow));
        Assert.Single(crm.Sent);

        // Mandar de novo é recusado: o cliente já recebeu.
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync($"/api/v1/neural/funnel/leads/{lead.Id}/send", new { typeId })).StatusCode);
    }

    [Fact]
    public async Task Nome_de_tipo_repetido_e_recusado()
    {
        var (app, _, _, owner, _, _) = await SetupAsync();
        await using var _app = app;
        var again = await owner.PostAsJsonAsync("/api/v1/neural/funnel/types", new { name = "portabilidade inss" });
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
    }
}
