using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Pontual.Server.Api;
using Pontual.Server.Assistant;
using Pontual.Server.Data;

namespace Pontual.Server.Tests.Api;

public sealed class CrmTests
{
    private const string Key = "sk-ant-chave-de-teste-0123456789";

    /// <summary>IA de mentira: devolve as decisões combinadas, na ordem, e guarda o que recebeu.</summary>
    private sealed class FakeModel : IAssistantModel
    {
        public Queue<object> Decisions { get; } = new();
        public List<AssistantJsonRequest> Requests { get; } = [];

        public Task<string?> AskAsync(AssistantRequest request, Func<string, Task> onText, CancellationToken ct) =>
            throw new NotSupportedException("O CRM não usa o chat.");

        public Task<string> AskJsonAsync(AssistantJsonRequest request, CancellationToken ct)
        {
            Requests.Add(request);
            return Task.FromResult(JsonSerializer.Serialize(Decisions.Dequeue()));
        }
    }

    /// <summary>CRM de mentira: aceita o login e guarda o que a Central mandou.</summary>
    private sealed class FakeCrm : HttpMessageHandler
    {
        public List<(string Method, string Path, string Body)> Calls { get; } = [];
        public bool TagCreated { get; set; }
        /// <summary>Conversas da tela do CRM (rota /api/chat/contacts), em JSON.</summary>
        public object[] Chats { get; set; } = [];
        /// <summary>Etapa do cartão de cada telefone (rota /api/chat/cliente-funil).</summary>
        public Dictionary<string, string> Stages { get; } = [];
        /// <summary>Histórico de cada chat|linha (rota /api/chat/messages).</summary>
        public Dictionary<string, object[]> History { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
            var path = request.RequestUri!.AbsolutePath;
            Calls.Add((request.Method.Method, path, body));
            if (path == "/api/tags" && request.Method == HttpMethod.Post)
            {
                TagCreated = true;
            }

            var query = System.Web.HttpUtility.ParseQueryString(request.RequestUri.Query);
            object answer = path switch
            {
                "/login" => new { success = true, token = "token-do-agente" },
                "/api/sessions" => new object[] { new { id = "Kamila_4", canal_id = 4 }, new { id = "Sarah_4", canal_id = 4 }, new { id = "Pedro_7", canal_id = 7 } },
                "/api/chat/contacts" => new { success = true, chats = query["page"] == "1" ? Chats : [], temMais = false },
                "/api/chat/messages" => new { success = true, messages = History.GetValueOrDefault($"{query["chatId"]}|{query["botId"]}", []) },
                "/api/chat/send" => new { success = true },
                _ when path.StartsWith("/api/chat/cliente-funil/") => Stages.TryGetValue(path["/api/chat/cliente-funil/".Length..], out var etapa)
                    ? new { success = true, data = new { nome_canal = "Atendimento Portabilidade", nome_coluna = etapa } }
                    : new { success = false },
                "/api/tags" when request.Method == HttpMethod.Get => TagCreated
                    ? new object[] { new { id = 3, name = "Quente" }, new { id = 7, name = "Atendida pela IA" } }
                    : new object[] { new { id = 3, name = "Quente" } },
                "/api/tags" or "/api/chat/tags/toggle" => new { success = true },
                "/api/agente-externo/v1/usuarios" => new object[] { new { id = "8", nome = "Kamila Oliveira Borges" }, new { id = "12", nome = "Sarah Lima" } },
                _ when path.EndsWith("/mensagens", StringComparison.Ordinal) => new { success = true, id = "3EB0" },
                _ when path.EndsWith("/atendimento", StringComparison.Ordinal) => new { success = true, responsavel = new { id = "8", nome = "Kamila Ribeiro" } },
                _ => new { success = false, message = "rota desconhecida" },
            };
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(answer), Encoding.UTF8, "application/json") };
        }
    }

    private static object Decide(string acao, string mensagem, string motivo = "teste") => new { acao, mensagem, motivo };

    private static object Aviso(string conversa, string texto, bool fromMe = false, string funil = CrmAgent.TestFunnel, string linha = "556182378969") => new
    {
        evento = "mensagem_recebida",
        conversa = new { id = conversa, contato = new { nome = "Maria Souza", telefone = "5561999990000" }, linha = new { id = "Sarah", nome = "Sarah | 58", numero = linha } },
        mensagem = new { texto, from_me = fromMe },
        funil = new { id = funil, nome = "Funil" },
    };

    private static async Task<(TestApp App, FakeModel Model, FakeCrm Crm, HttpClient Owner, string Webhook)> SetupAsync()
    {
        var model = new FakeModel();
        var crm = new FakeCrm();
        var app = new TestApp
        {
            AssistantModel = model,
            ExtraServices = services => services.AddSingleton(new CrmClient(TimeProvider.System, crm)),
        };
        var owner = await app.OwnerAsync();
        await owner.PutAsJsonAsync("/api/v1/assistant/settings", new { apiKey = Key });
        var saved = await owner.PutAsJsonAsync("/api/v1/neural/crm/settings", new { url = "http://crm.test/", user = "IA_Pontual", password = "segredo", enabled = true }).Json();
        var webhook = new Uri(saved.GetProperty("webhookUrl").GetString()!).AbsolutePath;
        Assert.StartsWith("/api/v1/crm/webhook/", webhook);
        return (app, model, crm, owner, webhook);
    }

    private static async Task WriteAsync(TestApp app, string conversa)
    {
        await using var scope = app.Services.CreateAsyncScope();
        await CrmEndpoints.WriteReplyAsync(scope.ServiceProvider, conversa, CancellationToken.None);
    }

    [Fact]
    public void Le_o_aviso_do_crm_nos_formatos_mais_provaveis()
    {
        var a = CrmAgent.Parse(JsonSerializer.Serialize(Aviso("284841", "Oi, quero portabilidade")));
        Assert.Equal(("284841", "Maria Souza", "5561999990000", CrmAuthor.Client, "Oi, quero portabilidade"), (a.ConversationId, a.Contact, a.Phone, a.Author, a.Text));

        var b = CrmAgent.Parse("""{"data":{"conversation":{"id":77},"message":{"body":"enviado por nós","fromMe":true},"contact":{"name":"João","phone":"556199@c.us"}}}""");
        Assert.Equal(("77", "João", "556199", CrmAuthor.Team, "enviado por nós"), (b.ConversationId, b.Contact, b.Phone, b.Author, b.Text));

        var c = CrmAgent.Parse("""{"conversa_id":"9","mensagem":{"tipo":"audio","transcricao":"quero saber da margem","direcao":"entrada"}}""");
        Assert.Equal(("9", CrmAuthor.Client, "[áudio] quero saber da margem"), (c.ConversationId, c.Author, c.Text));

        Assert.Equal(("556182378969", "Sarah | 58", CrmAgent.TestFunnel), (a.Line, a.LineName, a.Funnel));

        Assert.Equal("", CrmAgent.Parse("não é json").ConversationId);
    }

    [Fact]
    public void Linhas_aceitam_numero_formatado_e_sem_o_nono_digito()
    {
        var lines = CrmAgent.NormalizeLines("55 61 98237-8969, 556182378969; 123");
        Assert.Equal("5561982378969,556182378969", lines);
        Assert.True(CrmAgent.HasLine(lines, "556182378969"));
        Assert.True(CrmAgent.HasLine("5561982378969", "556182378969"));
        Assert.False(CrmAgent.HasLine(lines, "556199990000"));
    }

    [Fact]
    public async Task Fora_do_funil_de_teste_so_atende_cliente_de_quem_faltou()
    {
        var (app, model, _, owner, webhook) = await SetupAsync();
        using var _app = app;
        var anonymous = app.CreateClient();
        var (deviceId, _) = await app.ApprovedDeviceAsync(owner, "PC-09", "Sarah");
        var allDay = Enumerable.Range(0, 7).Select(d => new { day = d, on = true, from = "00:00", to = "23:59" }).ToArray();
        await owner.PutAsJsonAsync($"/api/v1/neural/attendants/{deviceId}/coverage/schedule", new { days = allDay });
        await owner.PutAsJsonAsync($"/api/v1/neural/attendants/{deviceId}/crm-lines", new { lines = "55 61 8237-8969" });

        // Sarah veio trabalhar: a IA não escreve.
        await anonymous.PostAsJsonAsync(webhook, Aviso("500", "Oi", funil: "3"));
        await WriteAsync(app, "500");
        Assert.Empty((await owner.GetAsync("/api/v1/neural/crm").Json()).GetProperty("pending").EnumerateArray());

        // Faltou: a resposta fica esperando aprovação, com o nome dela.
        await owner.PutAsJsonAsync($"/api/v1/neural/attendants/{deviceId}/absence", new { absent = true });
        await anonymous.PostAsJsonAsync(webhook, Aviso("500", "Tem alguém aí?", funil: "3"));
        model.Decisions.Enqueue(Decide("responder", "Oi! Estou aqui, como posso ajudar?"));
        await WriteAsync(app, "500");
        var pending = Assert.Single((await owner.GetAsync("/api/v1/neural/crm").Json()).GetProperty("pending").EnumerateArray());
        Assert.Equal("Sarah", pending.GetProperty("attendant").GetString());
        Assert.Equal("pending", pending.GetProperty("status").GetString());

        // Cliente de outra linha continua sem resposta.
        await anonymous.PostAsJsonAsync(webhook, Aviso("501", "Oi", funil: "3", linha: "556199990000"));
        await WriteAsync(app, "501");
        Assert.Single((await owner.GetAsync("/api/v1/neural/crm").Json()).GetProperty("pending").EnumerateArray());
    }

    [Fact]
    public async Task Webhook_recusa_endereco_errado_e_guarda_o_aviso_certo()
    {
        var (app, _, _, owner, webhook) = await SetupAsync();
        using var _app = app;
        var anonymous = app.CreateClient();

        var wrong = await anonymous.PostAsJsonAsync("/api/v1/crm/webhook/errado", Aviso("1", "oi"));
        Assert.Equal(HttpStatusCode.NotFound, wrong.StatusCode);

        var ok = await anonymous.PostAsJsonAsync(webhook + "/mensagem", Aviso("1", "oi"));
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);

        var overview = await owner.GetAsync("/api/v1/neural/crm").Json();
        var evento = Assert.Single(overview.GetProperty("events").EnumerateArray());
        Assert.Equal("oi", evento.GetProperty("text").GetString());
        Assert.Contains("Maria Souza", evento.GetProperty("body").GetString());
    }

    [Fact]
    public async Task Resposta_so_vai_ao_cliente_depois_de_aprovada()
    {
        var (app, model, crm, owner, webhook) = await SetupAsync();
        using var _app = app;
        var anonymous = app.CreateClient();

        await anonymous.PostAsJsonAsync(webhook, Aviso("284841", "Boa tarde"));
        await anonymous.PostAsJsonAsync(webhook, Aviso("284841", "Quero fazer portabilidade do SIAPE"));
        model.Decisions.Enqueue(Decide("responder", "Boa tarde! Me passa seu CPF, por favor?"));
        await WriteAsync(app, "284841");

        // A IA leu as duas mensagens picadas juntas, e nada foi enviado ainda.
        Assert.Contains("Quero fazer portabilidade do SIAPE", Assert.Single(model.Requests).Input);
        Assert.Contains(model.Requests[0].CachedInstructions!, i => i.Contains("MODO CLIENTES DO CRM"));
        Assert.DoesNotContain(crm.Calls, c => c.Path.EndsWith("/mensagens", StringComparison.Ordinal));

        var pending = Assert.Single((await owner.GetAsync("/api/v1/neural/crm").Json()).GetProperty("pending").EnumerateArray());
        Assert.Equal("Boa tarde\nQuero fazer portabilidade do SIAPE", pending.GetProperty("incoming").GetString());
        var id = pending.GetProperty("id").GetString();

        // Mesma mensagem não é respondida duas vezes.
        await WriteAsync(app, "284841");
        Assert.Single(model.Requests);

        var approved = await owner.PostAsJsonAsync($"/api/v1/neural/crm/replies/{id}/approve", new { message = "Boa tarde! Me envia o seu CPF?" });
        Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
        var sent = Assert.Single(crm.Calls, c => c.Path.EndsWith("/mensagens", StringComparison.Ordinal));
        Assert.Equal("/api/agente-externo/v1/conversas/284841/mensagens", sent.Path);
        Assert.Contains("Me envia o seu CPF", JsonDocument.Parse(sent.Body).RootElement.GetProperty("texto").GetString());
        var approvedJson = await approved.Json();
        Assert.Equal("sent", approvedJson.GetProperty("status").GetString());
        Assert.Equal("", approvedJson.GetProperty("error").GetString());

        // O cliente ganhou a etiqueta, criada no CRM porque ainda não existia.
        Assert.Contains(crm.Calls, c => c.Method == "POST" && c.Path == "/api/tags" && c.Body.Contains("Atendida pela IA"));
        var tagged = JsonDocument.Parse(Assert.Single(crm.Calls, c => c.Path == "/api/chat/tags/toggle").Body).RootElement;
        Assert.Equal(("5561999990000@c.us", "Sarah", 7, "add"),
            (tagged.GetProperty("chatId").GetString(), tagged.GetProperty("botId").GetString(), tagged.GetProperty("tagId").GetInt32(), tagged.GetProperty("action").GetString()));

        // Aprovar de novo não manda outra vez.
        var again = await owner.PostAsJsonAsync($"/api/v1/neural/crm/replies/{id}/approve", new { message = "x" });
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task Cliente_que_so_mandou_ok_nao_ganha_resposta()
    {
        var (app, model, _, owner, webhook) = await SetupAsync();
        using var _app = app;
        var anonymous = app.CreateClient();

        // Só confirmou: nada para aprovar, e a IA nem é chamada.
        await anonymous.PostAsJsonAsync(webhook, Aviso("90", "Ok"));
        await anonymous.PostAsJsonAsync(webhook, Aviso("90", "obrigado 👍"));
        await WriteAsync(app, "90");
        Assert.Empty(model.Requests);
        Assert.Empty((await owner.GetAsync("/api/v1/neural/crm").Json()).GetProperty("pending").EnumerateArray());

        // Com pergunta, a IA lê.
        await anonymous.PostAsJsonAsync(webhook, Aviso("90", "Ok, e quanto fica a parcela?"));
        model.Decisions.Enqueue(Decide("humano", "Vou verificar e te retorno por aqui."));
        await WriteAsync(app, "90");
        Assert.Single(model.Requests);

        Assert.Equal("", CrmLost.OnlyAcknowledged(["Ok"], "Posso simular para o senhor?"));
        Assert.Equal("", CrmLost.OnlyAcknowledged(["[audio]"], "Vou verificar"));
        Assert.StartsWith(CrmLost.AckReason, CrmLost.OnlyAcknowledged(["Ok", "Obrigada!"], "Vou verificar e te retorno"));
    }

    [Fact]
    public async Task Resposta_fica_na_atendente_do_cliente_e_a_aprovada_vira_exemplo()
    {
        var (app, model, _, owner, webhook) = await SetupAsync();
        using var _app = app;
        var anonymous = app.CreateClient();

        // A Kamila já falou com este cliente pelo CRM: a resposta é dela.
        await anonymous.PostAsJsonAsync(webhook, new
        {
            conversa = new { id = "70", linha = new { id = "Sarah", numero = "556182378969" } },
            contato = new { nome = "Lucinea", telefone = "5521983574865" },
            mensagem = new { texto = "Oi Lucinea, tudo bem?", direcao = "enviada" },
            remetente = new { nome = "Kamila Oliveira Borges", papel = "atendente" },
            funil = new { id = CrmAgent.TestFunnel },
        });
        await anonymous.PostAsJsonAsync(webhook, Aviso("70", "Como faço para simular o crédito consignado?"));
        model.Decisions.Enqueue(Decide("responder", "Prezada cliente, segue a informação."));
        await WriteAsync(app, "70");
        Assert.DoesNotContain("respostas_aprovadas", model.Requests[0].Input);

        var pending = Assert.Single((await owner.GetAsync("/api/v1/neural/crm").Json()).GetProperty("pending").EnumerateArray());
        Assert.Equal("Kamila Oliveira Borges", pending.GetProperty("attendant").GetString());
        var id = pending.GetProperty("id").GetString();
        await owner.PostAsJsonAsync($"/api/v1/neural/crm/replies/{id}/approve", new { message = "Oi Lucinea! Me manda seu CPF que eu simulo pra você 😊" });

        var overview = await owner.GetAsync("/api/v1/neural/crm").Json();
        var learned = Assert.Single(overview.GetProperty("learned").EnumerateArray());
        Assert.Equal(("Kamila Oliveira Borges", 1, 1), (learned.GetProperty("attendant").GetString(), learned.GetProperty("approved").GetInt32(), learned.GetProperty("edited").GetInt32()));

        // Na próxima, a IA recebe a aprovada como exemplo, com o que ela tinha escrito antes da correção.
        await anonymous.PostAsJsonAsync(webhook, Aviso("70", "Mandei o CPF, e agora?"));
        model.Decisions.Enqueue(Decide("responder", "Já estou vendo aqui!"));
        await WriteAsync(app, "70");
        var input = model.Requests[1].Input;
        Assert.Contains("<respostas_aprovadas>", input);
        Assert.Contains("[Kamila Oliveira Borges]", input);
        Assert.Contains("A IA tinha escrito: Prezada cliente", input);
        Assert.Contains("Me manda seu CPF que eu simulo", input);
    }

    [Theory]
    [InlineData("Vou chamar a Kamila para verificar a sua situação.", false)]
    [InlineData("Vou pedir para a especialista verificar o motivo.", false)]
    [InlineData("Vou verificar com a equipe e já te retorno.", false)]
    [InlineData("A Kamila vai te reenviar o link agora.", false)]
    [InlineData("Vou verificar a sua situação e te dou o retorno por aqui.", true)]
    [InlineData("Oi, aqui é a Kamila! Me manda seu CPF?", true)]
    public async Task Resposta_que_passa_para_outra_pessoa_nao_vira_exemplo(string approved, bool becomesExample)
    {
        var (app, model, _, owner, webhook) = await SetupAsync();
        using var _app = app;
        var anonymous = app.CreateClient();
        await anonymous.PostAsJsonAsync(webhook, new
        {
            conversa = new { id = "71", linha = new { id = "Sarah", numero = "556182378969" } },
            contato = new { nome = "Rita", telefone = "5521983574865" },
            mensagem = new { texto = "Oi Rita, tudo bem?", direcao = "enviada" },
            remetente = new { nome = "Kamila Oliveira Borges", papel = "atendente" },
            funil = new { id = CrmAgent.TestFunnel },
        });
        await anonymous.PostAsJsonAsync(webhook, Aviso("71", "Vai dar pra fazer mesmo?"));
        // Se a IA insiste em passar para alguém, a Central pede para reescrever (segunda decisão) e, insistindo, troca o texto.
        model.Decisions.Enqueue(Decide("responder", approved));
        model.Decisions.Enqueue(Decide("responder", approved));
        await WriteAsync(app, "71");
        var pending = Assert.Single((await owner.GetAsync("/api/v1/neural/crm").Json()).GetProperty("pending").EnumerateArray());
        await owner.PostAsJsonAsync($"/api/v1/neural/crm/replies/{pending.GetProperty("id").GetString()}/approve", new { message = approved });

        await anonymous.PostAsJsonAsync(webhook, Aviso("71", "E agora?"));
        model.Decisions.Enqueue(Decide("responder", "Já estou vendo aqui!"));
        await WriteAsync(app, "71");
        Assert.Equal(becomesExample, model.Requests[^1].Input.Contains("<respostas_aprovadas>"));
    }

    [Fact]
    public async Task Resposta_que_passa_para_alguem_volta_para_a_ia_reescrever()
    {
        var (app, model, _, owner, webhook) = await SetupAsync();
        using var _app = app;
        var anonymous = app.CreateClient();
        await anonymous.PostAsJsonAsync(webhook, Aviso("71", "Dá pra mandar um áudio pra mim que eu não sei ler não."));
        model.Decisions.Enqueue(Decide("responder", "Claro! Vou pedir para a atendente gravar um áudio e te enviar por aqui."));
        model.Decisions.Enqueue(Decide("humano", "Claro! Vou verificar e te retorno por aqui, tudo bem?", "O cliente pediu áudio."));
        await WriteAsync(app, "71");

        Assert.Equal(2, model.Requests.Count);
        Assert.Contains("<resposta_recusada>", model.Requests[1].Input);
        var pending = Assert.Single((await owner.GetAsync("/api/v1/neural/crm").Json()).GetProperty("pending").EnumerateArray());
        Assert.Equal("Claro! Vou verificar e te retorno por aqui, tudo bem?", pending.GetProperty("reply").GetString());
        Assert.Equal(CrmAgent.Human, pending.GetProperty("decision").GetString());
    }

    [Fact]
    public async Task Resposta_que_insiste_em_passar_para_alguem_vira_o_texto_padrao()
    {
        var (app, model, _, owner, webhook) = await SetupAsync();
        using var _app = app;
        var anonymous = app.CreateClient();
        await anonymous.PostAsJsonAsync(webhook, Aviso("71", "Dá pra mandar um áudio?"));
        model.Decisions.Enqueue(Decide("responder", "Vou pedir para a atendente gravar um áudio.", "Pediu áudio."));
        model.Decisions.Enqueue(Decide("responder", "Vou chamar a equipe para gravar o áudio."));
        await WriteAsync(app, "71");

        var pending = Assert.Single((await owner.GetAsync("/api/v1/neural/crm").Json()).GetProperty("pending").EnumerateArray());
        Assert.Equal(CrmAgent.AssumeReturn, pending.GetProperty("reply").GetString());
        Assert.Equal(CrmAgent.Human, pending.GetProperty("decision").GetString());
        Assert.StartsWith("Pediu áudio.", pending.GetProperty("reason").GetString());
    }

    [Fact]
    public async Task Ia_continua_a_conversa_do_cliente_perdido_que_ela_retomou()
    {
        var (app, model, _, owner, webhook) = await SetupAsync();
        using var _app = app;
        var anonymous = app.CreateClient();

        // Fora do funil de teste e sem atendente ausente: a IA não escreveria...
        await anonymous.PostAsJsonAsync(webhook, Aviso("90", "Oi, e aí?", funil: "4"));
        await WriteAsync(app, "90");
        Assert.Empty(model.Requests);

        // ...mas este cliente ela já retomou pela busca de perdidos (mesmo telefone), então segue a conversa como a dona dele.
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PontualDb>();
            db.CrmReplies.Add(new CrmReply
            {
                Id = Guid.NewGuid(), ConversationId = "5561999990000@c.us|Sarah_4", Kind = CrmLost.Kind, Phone = "5561999990000", Attendant = "Sarah Nathalie",
                Reply = "Desculpa a demora! Me manda seu CPF?", Draft = "Desculpa a demora! Me manda seu CPF?", Decision = CrmAgent.Answer,
                Status = CrmReplyStatus.Sent, SentAt = DateTime.UtcNow.AddMinutes(-30), ReviewedByName = "Paulo", Incoming = "Quero simular",
                CreatedAt = DateTime.UtcNow.AddMinutes(-31), UpdatedAt = DateTime.UtcNow.AddMinutes(-30),
            });
            await db.SaveChangesAsync();
        }

        await anonymous.PostAsJsonAsync(webhook, Aviso("90", "Meu CPF é 123", funil: "4"));
        model.Decisions.Enqueue(Decide("responder", "Recebi, já vou simular!"));
        await WriteAsync(app, "90");

        var pending = Assert.Single((await owner.GetAsync("/api/v1/neural/crm").Json()).GetProperty("pending").EnumerateArray());
        Assert.Equal("Recebi, já vou simular!", pending.GetProperty("reply").GetString());
        Assert.Equal("Sarah Nathalie", pending.GetProperty("attendant").GetString());
    }

    [Fact]
    public async Task Resposta_antiga_na_fila_que_passa_para_alguem_e_trocada_ao_abrir_a_tela()
    {
        var (app, _, _, owner, _) = await SetupAsync();
        using var _app = app;
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PontualDb>();
            db.CrmReplies.Add(new CrmReply
            {
                Id = Guid.NewGuid(), ConversationId = "x|Sarah_4", Kind = CrmLost.Kind, Phone = "5561999990000", Attendant = "Sarah Nathalie",
                Reply = "Claro! Vou pedir para a Sarah gravar um áudio e te enviar por aqui.", Draft = "Claro! Vou pedir para a Sarah gravar um áudio e te enviar por aqui.",
                Decision = CrmAgent.Answer, Reason = "Pediu áudio.", Status = CrmReplyStatus.Pending, Incoming = "Manda áudio",
                CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow,
            });
            await db.SaveChangesAsync();
        }

        var pending = Assert.Single((await owner.GetAsync("/api/v1/neural/crm").Json()).GetProperty("pending").EnumerateArray());
        Assert.Equal(CrmAgent.AssumeReturn, pending.GetProperty("reply").GetString());
        Assert.Equal(CrmAgent.Human, pending.GetProperty("decision").GetString());
    }

    private static readonly TimeZoneInfo Brasilia = TimeZoneInfo.FindSystemTimeZoneById(OperatingSystem.IsWindows() ? "E. South America Standard Time" : "America/Sao_Paulo");

    private static object Canal(string bot, DateTime brasilia, bool fromMe, string wpp, int responsavel = 8) =>
        new { bot_id = bot, from_me = fromMe, ts = brasilia.ToString("yyyy-MM-ddTHH:mm:ss.ffffff"), responsavel_id = responsavel, ultima = new { wpp } };

    private static object Msg(string wpp, DateTime utc, bool fromMe, string body, string who = "", string type = "chat") =>
        new { wpp_id = wpp, timestamp = new DateTimeOffset(utc).ToUnixTimeMilliseconds(), is_from_me = fromMe, body, sent_by_name = who, type };

    [Fact]
    public async Task Acha_os_clientes_perdidos_e_responde_no_jeito_da_dona()
    {
        var (app, model, crm, owner, _) = await SetupAsync();
        using var _app = app;
        var now = DateTime.UtcNow;
        DateTime Br(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(utc, Brasilia);
        var tresDias = now.AddDays(-3);
        crm.Chats =
        [
            new { chat_id = "5521983574865@c.us", name = "LUCINEA", last_message_at = tresDias.ToString("O"), canais = new[] { Canal("Kamila_4", Br(tresDias), false, "W1") } },
            new { chat_id = "5561000000001@c.us", name = "SÓ OK", last_message_at = tresDias.ToString("O"), canais = new[] { Canal("Kamila_4", Br(tresDias), false, "W2") } },
            new { chat_id = "5561000000002@c.us", name = "HOJE", last_message_at = now.AddHours(-2).ToString("O"), canais = new[] { Canal("Kamila_4", Br(now.AddHours(-2)), false, "W3") } },
            new { chat_id = "5561000000003@c.us", name = "OUTRO FUNIL", last_message_at = tresDias.ToString("O"), canais = new[] { Canal("Pedro_7", Br(tresDias), false, "W4") } },
        ];
        crm.History["5521983574865@c.us|Kamila_4"] =
        [
            Msg("A0", tresDias.AddDays(-1), true, "Oii Lucinea, tudo bem? 😊", "Kamila Oliveira Borges"),
            .. Enumerable.Range(1, 60).Select(i => Msg($"F{i}", tresDias.AddDays(-1).AddMinutes(i), i % 2 == 0, $"fala {i}", i % 2 == 0 ? "Kamila Oliveira Borges" : "")),
            Msg("S1", tresDias.AddMinutes(-1), true, "A automação adicionou a etiqueta", "Sistema", "notification_template"),
            Msg("W1", tresDias, false, "Como faço para simular o crédito consignado?"),
        ];
        crm.History["5561000000001@c.us|Kamila_4"] = [Msg("W2", tresDias, false, "ok")];

        model.Decisions.Enqueue(Decide("responder", "Oii Lucinea! Desculpa a demora 😊 Me manda seu CPF que eu simulo pra você?"));
        model.Decisions.Enqueue(Decide("nada", "", "só agradeceu"));
        var scan = await (await owner.PostAsync("/api/v1/neural/crm/lost/scan", null)).Json();
        Assert.Equal(1, scan.GetProperty("created").GetInt32());

        // A IA leu só os dois de 3 dias, no funil 4 (o "ok" também: ela decide pela conversa inteira); soube que a dona é a Kamila
        // e viu a conversa toda, desde a primeira fala, mesmo com mais de 40 mensagens.
        Assert.Equal(2, model.Requests.Count);
        Assert.Contains("<atendente>Kamila Oliveira Borges</atendente>", model.Requests[0].Input);
        Assert.Contains("(Kamila Oliveira Borges) Oii Lucinea", model.Requests[0].Input);
        Assert.DoesNotContain("automação", model.Requests[0].Input);
        Assert.Contains(model.Requests[0].CachedInstructions!, i => i.Contains("MODO CLIENTE SEM RESPOSTA"));

        var pending = Assert.Single((await owner.GetAsync("/api/v1/neural/crm").Json()).GetProperty("pending").EnumerateArray());
        Assert.Equal(("perdido", "Kamila Oliveira Borges"), (pending.GetProperty("kind").GetString(), pending.GetProperty("attendant").GetString()));

        // Buscar de novo não lê as mesmas conversas outra vez.
        await owner.PostAsync("/api/v1/neural/crm/lost/scan", null);
        Assert.Equal(2, model.Requests.Count);

        // Aprovado: sai pela tela de conversa do CRM, na linha do cliente, e ele ganha a etiqueta.
        var id = pending.GetProperty("id").GetString();
        var ok = await owner.PostAsJsonAsync($"/api/v1/neural/crm/replies/{id}/approve", new { message = "Oii Lucinea! Desculpa a demora 😊 Me manda seu CPF?" });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var sent = Assert.Single(crm.Calls, c => c.Path == "/api/chat/send");
        Assert.Contains("5521983574865@c.us", sent.Body);
        Assert.Contains("Kamila_4", sent.Body);
        var tag = JsonDocument.Parse(Assert.Single(crm.Calls, c => c.Path == "/api/chat/tags/toggle").Body).RootElement;
        Assert.Equal(("5521983574865@c.us", "Kamila_4"), (tag.GetProperty("chatId").GetString(), tag.GetProperty("botId").GetString()));
    }

    [Fact]
    public async Task Cliente_ja_finalizado_fica_fora_dos_perdidos()
    {
        var (app, model, crm, owner, _) = await SetupAsync();
        using var _app = app;
        var quando = DateTime.UtcNow.AddDays(-3);
        var br = TimeZoneInfo.ConvertTimeFromUtc(quando, Brasilia);
        object Chat(string phone, string wpp) => new { chat_id = $"{phone}@c.us", name = phone, last_message_at = quando.ToString("O"), canais = new[] { Canal("Kamila_4", br, false, wpp) } };
        void Conversa(string phone, string equipe, string cliente, string wpp) => crm.History[$"{phone}@c.us|Kamila_4"] =
            [Msg("E" + wpp, quando.AddHours(-1), true, equipe, "Kamila Oliveira Borges"), Msg(wpp, quando, false, cliente)];

        crm.Chats = [Chat("551", "W1"), Chat("552", "W2"), Chat("553", "W3"), Chat("554", "W4"), Chat("555", "W5"), Chat("557", "W7")];
        Conversa("551", "sem possibilidade no momento", "Tá certo. Obrigado 🙏", "W1"); // a atendente encerrou
        Conversa("552", "Assinou?", "Ok", "W2"); // Ganho no CRM
        crm.Stages["552"] = "Ganho";
        Conversa("553", "sem possibilidade no momento", "Mas por quê?", "W3"); // perguntou: ainda espera resposta
        Conversa("554", "Seu contrato foi pago", "Bom dia, quero fazer outro", "W4"); // Perdido, mas voltou com pedido novo
        crm.Stages["554"] = "Perdido";
        Conversa("555", "Qual banco?", "Ok", "W5"); // a Pontual perguntou: o "Ok" é um sim, a IA lê
        Conversa("557", "Temos que aguardar aumentar a quantidade de parcelas pagas", "Ok", "W7"); // não dá por agora: finalizado

        model.Decisions.Enqueue(Decide("responder", "Oii! Desculpa a demora."));
        model.Decisions.Enqueue(Decide("responder", "Oii! Claro."));
        model.Decisions.Enqueue(Decide("nada", "", "só confirmou"));
        var scan = await (await owner.PostAsync("/api/v1/neural/crm/lost/scan", null)).Json();

        // A IA só leu os três que não estavam finalizados, e soube a etapa de quem voltou.
        Assert.Equal(2, scan.GetProperty("created").GetInt32());
        Assert.Equal(3, model.Requests.Count);
        Assert.Contains("3 já finalizado(s)", scan.GetProperty("message").GetString());
        Assert.DoesNotContain(model.Requests, r => r.Input.Contains("parcelas pagas"));
        Assert.Contains(model.Requests[0].CachedInstructions!, i => i.Contains("leia a CONVERSA INTEIRA"));
        Assert.Contains(model.Requests, r => r.Input.Contains("<situacao_no_crm>Perdido</situacao_no_crm>"));

        // "Já foi finalizado" não envia nada, sai da fila e vira exemplo na próxima leitura.
        var pending = (await owner.GetAsync("/api/v1/neural/crm").Json()).GetProperty("pending").EnumerateArray().ToList();
        var marcado = pending.Single(p => p.GetProperty("phone").GetString() == "553").GetProperty("id").GetString();
        Assert.Equal(HttpStatusCode.OK, (await owner.PostAsync($"/api/v1/neural/crm/replies/{marcado}/finished", null)).StatusCode);
        crm.Chats = [Chat("556", "W6")];
        Conversa("556", "Oi", "Quero simular", "W6");
        // E quem já esperava aprovação sai sozinho quando a conversa termina no CRM sem nova fala do cliente.
        crm.Stages["554"] = "Ganho";
        Conversa("554", "Seu contrato foi pago", "Obrigada", "W4");
        model.Decisions.Enqueue(Decide("responder", "Oi!"));
        await owner.PostAsync("/api/v1/neural/crm/lost/scan", null);
        Assert.Contains("<ja_finalizados>", model.Requests[^1].Input);
        Assert.Contains("Mas por quê?", model.Requests[^1].Input);
        var resta = Assert.Single((await owner.GetAsync("/api/v1/neural/crm").Json()).GetProperty("pending").EnumerateArray());
        Assert.Equal("556", resta.GetProperty("phone").GetString());
        Assert.DoesNotContain(crm.Calls, c => c.Path == "/api/chat/send");
    }

    [Fact]
    public async Task Busca_dos_perdidos_respeita_o_periodo_escolhido()
    {
        var (app, model, crm, owner, _) = await SetupAsync();
        using var _app = app;
        var now = DateTime.UtcNow;
        DateTime Br(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(utc, Brasilia);
        var hoje = Br(now).Date;
        var duasHoras = now.AddHours(-2);
        var dezDias = now.AddDays(-10);
        crm.Chats =
        [
            new { chat_id = "1@c.us", name = "DUAS HORAS", last_message_at = duasHoras.ToString("O"), canais = new[] { Canal("Kamila_4", Br(duasHoras), false, "W1") } },
            new { chat_id = "2@c.us", name = "DEZ DIAS", last_message_at = dezDias.ToString("O"), canais = new[] { Canal("Kamila_4", Br(dezDias), false, "W2") } },
        ];
        crm.History["1@c.us|Kamila_4"] = [Msg("W1", duasHoras, false, "Oi, alguém aí?")];
        crm.History["2@c.us|Kamila_4"] = [Msg("W2", dezDias, false, "Quero portabilidade")];

        // Datas erradas: nada é lido.
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync("/api/v1/neural/crm/lost/scan", new { from = hoje.ToString("yyyy-MM-dd"), to = hoje.AddDays(-1).ToString("yyyy-MM-dd") })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync("/api/v1/neural/crm/lost/scan", new { from = hoje.AddDays(-90).ToString("yyyy-MM-dd"), to = hoje.ToString("yyyy-MM-dd") })).StatusCode);
        Assert.Empty(model.Requests);

        // Só hoje: entra quem escreveu há 2 horas (a busca automática esperaria um dia), e o de 10 dias fica de fora.
        model.Decisions.Enqueue(Decide("responder", "Oi! Desculpa a demora, estou aqui."));
        var scan = await (await owner.PostAsJsonAsync("/api/v1/neural/crm/lost/scan", new { from = hoje.ToString("yyyy-MM-dd"), to = hoje.ToString("yyyy-MM-dd") })).Json();
        Assert.Equal(1, scan.GetProperty("created").GetInt32());
        Assert.Contains("Oi, alguém aí?", Assert.Single(model.Requests).Input);
        Assert.StartsWith($"De {hoje:dd/MM} a {hoje:dd/MM}", scan.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Cliente_com_varias_linhas_aparece_uma_vez_e_o_ja_respondido_nao_volta()
    {
        var (app, model, crm, owner, _) = await SetupAsync();
        using var _app = app;
        var now = DateTime.UtcNow;
        DateTime Br(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(utc, Brasilia);
        var dez = now.AddDays(-10);
        var tres = now.AddDays(-3);
        object Chat(string id, params object[] canais) => new { chat_id = $"{id}@c.us", name = id, last_message_at = tres.ToString("O"), canais };
        async Task<List<string?>> Lista() => (await owner.GetAsync("/api/v1/neural/crm").Json()).GetProperty("pending").EnumerateArray().Select(p => p.GetProperty("phone").GetString()).ToList();

        crm.Chats =
        [
            // Duas linhas do funil, as duas sem resposta: um cartão só, da conversa mais recente.
            Chat("1", Canal("Kamila_4", Br(dez), false, "A1"), Canal("Sarah_4", Br(tres), false, "A2"), Canal("rcs_pontual", Br(now.AddDays(-2)), false, "R")),
            // Sem resposta há 10 dias numa linha, mas a Pontual respondeu por outra há 3: não é perdido.
            Chat("2", Canal("Kamila_4", Br(dez), false, "B1"), Canal("Sarah_4", Br(tres), true, "B2")),
            // Seguiu por uma linha de outro funil: não é deste funil.
            Chat("3", Canal("Kamila_4", Br(dez), false, "C1"), Canal("Pedro_7", Br(tres), false, "C2")),
        ];
        crm.History["1@c.us|Kamila_4"] = [Msg("A1", dez, false, "Oi?")];
        crm.History["1@c.us|Sarah_4"] = [Msg("A2", tres, false, "Consegue simular?")];
        crm.History["2@c.us|Kamila_4"] = [Msg("B1", dez, false, "Oi?")];
        crm.History["3@c.us|Kamila_4"] = [Msg("C1", dez, false, "Oi?")];
        model.Decisions.Enqueue(Decide("responder", "Oi!"));
        await owner.PostAsync("/api/v1/neural/crm/lost/scan", null);
        Assert.Equal(["1"], await Lista());
        Assert.Contains("Consegue simular?", Assert.Single(model.Requests).Input);

        // Fila antiga com repetidos: o 1 outra vez, por uma conversa velha, e o 9, que já recebeu resposta por uma conversa mais nova.
        CrmReply Velha(string id, string wpp, DateTime espera, string status, DateTime? enviada = null) => new()
        {
            Id = Guid.NewGuid(), Kind = CrmLost.Kind, ConversationId = $"{id}@c.us|Kamila_4", ChatId = $"{id}@c.us", BotId = "Kamila_4", LastWppId = wpp, Phone = id, Contact = id,
            Incoming = "x", Transcript = "x", Reply = "x", WaitingSince = espera, Status = status, SentAt = enviada, CreatedAt = now, UpdatedAt = now,
        };
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PontualDb>();
            db.CrmReplies.AddRange(Velha("1", "A1", dez, CrmReplyStatus.Pending), Velha("9", "Z1", dez, CrmReplyStatus.Pending),
                Velha("9", "Z2", tres, CrmReplyStatus.Sent, now), Velha("8", "Y1", tres, CrmReplyStatus.Pending));
            await db.SaveChangesAsync();
        }

        // O 8 já foi respondido pela atendente no CRM.
        crm.History["8@c.us|Kamila_4"] = [Msg("Y1", tres, false, "Oi?"), Msg("Y2", now, true, "Oi!", "Kamila Oliveira Borges")];
        crm.History["9@c.us|Kamila_4"] = [Msg("Z1", dez, false, "Oi?")];
        Assert.Equal(4, (await Lista()).Count);
        await owner.PostAsync("/api/v1/neural/crm/lost/scan", null);
        Assert.Equal(["1"], await Lista());
        Assert.Single(model.Requests);
    }

    [Fact]
    public async Task Trocar_as_datas_ja_filtra_a_lista_sem_usar_a_ia()
    {
        var (app, model, _, owner, _) = await SetupAsync();
        using var _app = app;
        var hoje = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Brasilia).Date;
        var saved = await (await owner.PutAsJsonAsync("/api/v1/neural/crm/lost/period", new { from = hoje.AddDays(-5).ToString("yyyy-MM-dd"), to = hoje.AddDays(-2).ToString("yyyy-MM-dd") })).Json();
        Assert.Equal(hoje.AddDays(-5).ToString("yyyy-MM-dd"), saved.GetProperty("lostPeriod").GetProperty("from").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync("/api/v1/neural/crm/lost/period", new { from = hoje.ToString("yyyy-MM-dd") })).StatusCode);
        Assert.Empty(model.Requests);
    }

    [Fact]
    public async Task Com_periodo_escolhido_so_entram_e_so_aparecem_clientes_daquelas_datas()
    {
        var (app, model, crm, owner, _) = await SetupAsync();
        using var _app = app;
        var now = DateTime.UtcNow;
        DateTime Br(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(utc, Brasilia);
        var tres = now.AddDays(-3);
        var dez = now.AddDays(-10);
        object Chat(string id, DateTime ultima, DateTime canal, string wpp) =>
            new { chat_id = $"{id}@c.us", name = id, last_message_at = ultima.ToString("O"), canais = new[] { Canal("Kamila_4", Br(canal), false, wpp) } };
        async Task<List<string?>> Lista() => (await owner.GetAsync("/api/v1/neural/crm").Json()).GetProperty("pending").EnumerateArray().Select(p => p.GetProperty("phone").GetString()).ToList();

        // Sem período: o de 3 dias entra.
        crm.Chats = [Chat("1", tres, tres, "W1")];
        crm.History["1@c.us|Kamila_4"] = [Msg("W1", tres, false, "Oi?")];
        model.Decisions.Enqueue(Decide("responder", "Oi!"));
        await owner.PostAsync("/api/v1/neural/crm/lost/scan", null);
        Assert.Equal(["1"], await Lista());

        // Período de 10 dias atrás: só entra o daquele dia. O 3 falou hoje em outra linha; no 4, a fala do cliente é de 3 dias (a lista do CRM dizia 10).
        crm.Chats = [Chat("3", now.AddHours(-3), dez, "W3"), Chat("1", tres, tres, "W1"), Chat("4", dez, dez, "W4"), Chat("2", dez, dez, "W2")];
        crm.History["2@c.us|Kamila_4"] = [Msg("W2", dez, false, "Quero portabilidade")];
        crm.History["3@c.us|Kamila_4"] = [Msg("W3", dez, false, "Quero refin")];
        crm.History["4@c.us|Kamila_4"] = [Msg("W4", tres, false, "Quero cartão")];
        var dia = Br(dez).ToString("yyyy-MM-dd");
        model.Decisions.Enqueue(Decide("responder", "Oi!"));
        await owner.PostAsJsonAsync("/api/v1/neural/crm/lost/scan", new { from = dia, to = dia });
        Assert.Equal(["2"], await Lista());
        Assert.Equal(2, model.Requests.Count);
        var overview = await owner.GetAsync("/api/v1/neural/crm").Json();
        Assert.Equal(dia, overview.GetProperty("lostPeriod").GetProperty("from").GetString());
        Assert.Equal(1, overview.GetProperty("lostHidden").GetInt32());

        // A busca automática obedece ao mesmo período: não traz o novo cliente de 3 dias.
        await owner.PutAsJsonAsync("/api/v1/neural/crm/lost", new { enabled = true });
        crm.Chats = [Chat("5", tres, tres, "W5")];
        crm.History["5@c.us|Kamila_4"] = [Msg("W5", tres, false, "Olá")];
        await CrmLost.ScanAsync(app.Services.CreateScope().ServiceProvider, force: false, CancellationToken.None);
        Assert.Equal(2, model.Requests.Count);

        // Mostrar todas as datas: a lista e a busca automática voltam ao normal.
        await owner.DeleteAsync("/api/v1/neural/crm/lost/period");
        Assert.Equal(["1", "2"], (await Lista()).Order());
        model.Decisions.Enqueue(Decide("responder", "Oi!"));
        await CrmLost.ScanAsync(app.Services.CreateScope().ServiceProvider, force: false, CancellationToken.None);
        Assert.Equal(3, model.Requests.Count);
    }

    [Fact]
    public async Task Perdido_que_a_atendente_ja_respondeu_nao_recebe_a_resposta_da_ia()
    {
        var (app, model, crm, owner, _) = await SetupAsync();
        using var _app = app;
        var tresDias = DateTime.UtcNow.AddDays(-3);
        var br = TimeZoneInfo.ConvertTimeFromUtc(tresDias, Brasilia);
        crm.Chats = [new { chat_id = "55@c.us", name = "ANA", last_message_at = tresDias.ToString("O"), canais = new[] { Canal("Kamila_4", br, false, "W1") } }];
        crm.History["55@c.us|Kamila_4"] = [Msg("W1", tresDias, false, "Oi, e a minha portabilidade?")];
        model.Decisions.Enqueue(Decide("responder", "Oi Ana! Desculpa a demora."));
        await owner.PostAsync("/api/v1/neural/crm/lost/scan", null);
        var id = (await owner.GetAsync("/api/v1/neural/crm").Json()).GetProperty("pending")[0].GetProperty("id").GetString();

        // Enquanto a resposta esperava, a Kamila respondeu pelo CRM.
        crm.History["55@c.us|Kamila_4"] = [Msg("W1", tresDias, false, "Oi, e a minha portabilidade?"), Msg("K1", DateTime.UtcNow, true, "Oi Ana!", "Kamila Oliveira Borges")];
        var refused = await owner.PostAsJsonAsync($"/api/v1/neural/crm/replies/{id}/approve", new { message = "Oi Ana!" });
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Contains("Kamila Oliveira Borges já respondeu", await refused.Content.ReadAsStringAsync());
        Assert.DoesNotContain(crm.Calls, c => c.Path == "/api/chat/send");
        Assert.Empty((await owner.GetAsync("/api/v1/neural/crm").Json()).GetProperty("pending").EnumerateArray());
    }

    [Fact]
    public async Task Resposta_velha_nao_sai_quando_o_cliente_escreveu_de_novo()
    {
        var (app, model, crm, owner, webhook) = await SetupAsync();
        using var _app = app;
        var anonymous = app.CreateClient();

        await anonymous.PostAsJsonAsync(webhook, Aviso("5", "Qual o valor que libera?"));
        model.Decisions.Enqueue(Decide("humano", "Vou verificar o valor e te retorno por aqui.", "valor depende de consulta"));
        await WriteAsync(app, "5");
        var id = (await owner.GetAsync("/api/v1/neural/crm").Json()).GetProperty("pending")[0].GetProperty("id").GetString();

        await anonymous.PostAsJsonAsync(webhook, Aviso("5", "Esquece, já resolvi"));
        var refused = await owner.PostAsJsonAsync($"/api/v1/neural/crm/replies/{id}/approve", new { message = "Vou chamar uma especialista." });
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.DoesNotContain(crm.Calls, c => c.Path.EndsWith("/mensagens", StringComparison.Ordinal));

        model.Decisions.Enqueue(Decide("nada", "", "cliente encerrou"));
        await WriteAsync(app, "5");
        var overview = await owner.GetAsync("/api/v1/neural/crm").Json();
        Assert.Empty(overview.GetProperty("pending").EnumerateArray());
        Assert.Contains(overview.GetProperty("recent").EnumerateArray(), r => r.GetProperty("status").GetString() == "outdated");
        Assert.Contains(overview.GetProperty("recent").EnumerateArray(), r => r.GetProperty("status").GetString() == "skipped");
    }

    [Fact]
    public void Acha_a_atendente_pelo_nome_do_crm()
    {
        CrmClient.User[] users = [new("8", "Kamila Oliveira Borges"), new("12", "Sarah Lima"), new("13", "Sarah Souza"), new("14", "Sarah")];
        Assert.Equal("8", CrmAgent.MatchUser(users, "kamila oliveira borges"));
        Assert.Equal("8", CrmAgent.MatchUser(users, "Kamila"));
        Assert.Equal("14", CrmAgent.MatchUser(users, "Sarah"));
        Assert.Null(CrmAgent.MatchUser(users, "Externo"));
        Assert.Null(CrmAgent.MatchUser(users, ""));
    }

    [Fact]
    public async Task Passar_para_atendente_chama_o_crm()
    {
        var (app, model, crm, owner, webhook) = await SetupAsync();
        using var _app = app;
        await app.CreateClient().PostAsJsonAsync(webhook, Aviso("8", "Quero falar com uma pessoa"));
        model.Decisions.Enqueue(Decide("humano", "Claro, já te passo para uma especialista."));
        await WriteAsync(app, "8");
        var id = (await owner.GetAsync("/api/v1/neural/crm").Json()).GetProperty("pending")[0].GetProperty("id").GetString();

        // Sem saber de quem é o cliente, não passa (o CRM sortearia) e nada vai ao cliente.
        var refused = await owner.PostAsJsonAsync($"/api/v1/neural/crm/replies/{id}/human", new { message = "Claro, já te passo para uma especialista." });
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.DoesNotContain(crm.Calls, c => c.Path.EndsWith("/mensagens", StringComparison.Ordinal) || c.Path.EndsWith("/atendimento", StringComparison.Ordinal));

        // Escolhida a atendente, a conversa vai para ela, com o ID dela.
        var users = await owner.GetAsync("/api/v1/neural/crm/users").Json();
        Assert.Equal("Kamila Oliveira Borges", users[0].GetProperty("name").GetString());
        var human = await owner.PostAsJsonAsync($"/api/v1/neural/crm/replies/{id}/human", new { message = "Claro, já te passo para uma especialista.", userId = "8" });
        Assert.Equal(HttpStatusCode.OK, human.StatusCode);
        var handOver = Assert.Single(crm.Calls, c => c.Method == "PUT" && c.Path == "/api/agente-externo/v1/conversas/8/atendimento");
        Assert.Contains("\"humano\"", handOver.Body);
        Assert.Equal("8", JsonDocument.Parse(handOver.Body).RootElement.GetProperty("usuario_id").GetString());
        Assert.Contains("Kamila Ribeiro", (await human.Json()).GetProperty("error").GetString());
    }

    [Fact]
    public async Task Desligada_a_ia_nao_escreve()
    {
        var (app, model, _, owner, webhook) = await SetupAsync();
        using var _app = app;
        await owner.PutAsJsonAsync("/api/v1/neural/crm/settings", new { url = "http://crm.test", user = "IA_Pontual", enabled = false });
        await app.CreateClient().PostAsJsonAsync(webhook, Aviso("3", "oi"));
        await WriteAsync(app, "3");
        Assert.Empty(model.Requests);
    }
}
