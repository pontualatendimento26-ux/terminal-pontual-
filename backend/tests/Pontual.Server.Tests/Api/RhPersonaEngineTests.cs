using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Pontual.Server.Assistant;
using Pontual.Server.Data;
using Pontual.Server.Rh;

namespace Pontual.Server.Tests.Api;

/// <summary>
/// P6 a P12 do Agente RH: motor de persona, versões, avaliadores das três fases, geração das personas de cliente e
/// recalibração. A IA é de mentira e responde pelo tipo de pedido. Nomes, telefones e conversas são FICTÍCIOS.
/// </summary>
public sealed partial class RhPersonaEngineTests
{
    private const string Manual = "Manual de comunicação FICTÍCIO: conduza o cliente até a simulação, seja clara nas condições, acolha o cliente e mostre empatia.";

    private sealed class FakeAi : IAssistantModel
    {
        public List<AssistantJsonRequest> Requests { get; } = [];
        public string ConducaoAnchor5 { get; set; } = "Conduz sempre até a simulação.";
        public Func<string, string>? Written { get; set; }
        public Func<string, string>? Simulation { get; set; }

        public async Task<string?> AskAsync(AssistantRequest request, Func<string, Task> onText, CancellationToken ct)
        {
            await onText("ok");
            return "end_turn";
        }

        private static object Anchors(string five) => new Dictionary<string, string> { ["1"] = "Não faz.", ["2"] = "Raramente.", ["3"] = "Às vezes.", ["4"] = "Quase sempre.", ["5"] = five };

        public Task<string> AskJsonAsync(AssistantJsonRequest request, CancellationToken ct)
        {
            Requests.Add(request);
            object answer;
            if (request.Instructions.Contains("transforma o manual", StringComparison.Ordinal))
            {
                answer = new
                {
                    competencias = new object[]
                    {
                        new { codigo = "conducao", nome = "Condução", descricao = "Leva o cliente até a simulação.", ancoras = Anchors(ConducaoAnchor5) },
                        new { codigo = "empatia", nome = "Empatia", descricao = "Mostra que entendeu a situação do cliente.", ancoras = Anchors("Sempre.") },
                        new { codigo = "clareza", nome = "Clareza", descricao = "Explica as condições sem jargão.", ancoras = Anchors("Sempre.") },
                        new { codigo = "acolhimento", nome = "Acolhimento", descricao = "Recebe o cliente que chega irritado.", ancoras = Anchors("Sempre.") },
                    },
                };
            }
            else if (request.Instructions.Contains("marca o que a ATENDENTE fez", StringComparison.Ordinal))
            {
                var cases = CaseBlock().Matches(request.Input).Select(m =>
                {
                    var text = m.Groups[2].Value;
                    var won = text.Contains("PARCELA-SIMULADA", StringComparison.Ordinal);
                    return new
                    {
                        caso = m.Groups[1].Value,
                        marcas = new object[]
                        {
                            new { codigo = "conducao", situacao = won ? "observada" : "nao_observada", trecho = won ? "Vou simular a sua parcela agora." : "" },
                            new { codigo = "empatia", situacao = won || text.Contains("EMPATIA-EXTRA", StringComparison.Ordinal) ? "observada" : "nao_observada", trecho = "Entendo a sua preocupação." },
                            new { codigo = "clareza", situacao = "observada", trecho = "A taxa é fixa." },
                            new { codigo = "acolhimento", situacao = "nao_se_aplica", trecho = "" },
                        },
                        extras = won ? new object[] { new { comportamento = "Manda um áudio curto explicando", trecho = "Te mandei um áudio rapidinho." } } : [],
                    };
                }).ToList();
                answer = new { casos = cases };
            }
            else if (request.Instructions.Contains("agrupa comportamentos", StringComparison.Ordinal))
            {
                var count = request.Input.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length;
                answer = new { grupos = new[] { new { codigo = "audio_curto", nome = "Áudio curto", descricao = "Explica por áudio curto.", itens = Enumerable.Range(0, count).ToArray() } } };
            }
            else if (request.Instructions.Contains("respostas ESCRITAS", StringComparison.Ordinal))
            {
                return Task.FromResult(Written!(request.Input));
            }
            else if (request.Instructions.Contains("CANDIDATA a atendente numa simulação", StringComparison.Ordinal))
            {
                return Task.FromResult(Simulation!(request.Input));
            }
            else if (request.Instructions.Contains("perfis FICTÍCIOS", StringComparison.Ordinal))
            {
                var n = int.Parse(Quantity().Match(request.Input).Groups[1].Value);
                answer = new
                {
                    personas = Enumerable.Range(0, n).Select(i => new
                    {
                        faixa_etaria = "60 a 69 anos", tipo_beneficio = "aposentadoria do INSS", situacao_margem = "quase toda tomada",
                        produto = "portabilidade", temperamento = $"desconfiado {Requests.Count}-{i}", objecao_tipica = "Acha que a parcela vai subir.", dificuldade = 2,
                    }),
                };
            }
            else
            {
                answer = new { };
            }

            return Task.FromResult(JsonSerializer.Serialize(answer));
        }
    }

    [GeneratedRegex("<caso id=\"([^\"]+)\">\\n(.*?)\\n</caso>", RegexOptions.Singleline)]
    private static partial Regex CaseBlock();

    [GeneratedRegex("<quantidade>(\\d+)</quantidade>")]
    private static partial Regex Quantity();

    private static async Task<(HttpClient Owner, HttpClient Rh)> StartAsync(TestApp app)
    {
        var owner = await app.OwnerAsync();
        await owner.PutAsJsonAsync("/api/v1/assistant/settings", new { apiKey = "sk-ant-teste-ficticio" });
        var key = (await owner.PostAsJsonAsync("/api/v1/rh/keys", new { name = "Central de RH" }).Json()).GetProperty("key").GetString()!;
        return (owner, app.Terminal(key));
    }

    /// <summary>Três atendimentos que fecharam (etapa Digitação), três perdidos e um com proposta enviada (fica de fora).</summary>
    private static void SeedCases(TestApp app)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PontualDb>();
        db.ManualVersions.Add(new ManualVersion { At = DateTime.UtcNow.AddDays(-5), Text = Manual, Note = "teste" });
        var at = DateTime.UtcNow.AddDays(-2);
        void Talk(string id, string stage, string attendantLine)
        {
            string[] lines = ["Oi, sou o Antonio Pereira Gomes, quero ver a portabilidade.", attendantLine, "Mas a parcela vai subir?", "Não sobe, fique tranquilo."];
            for (var i = 0; i < lines.Length; i++)
            {
                db.CrmEvents.Add(new CrmEvent
                {
                    At = at.AddMinutes(i), ConversationId = id, Contact = "Antonio Pereira Gomes", Phone = "556190000" + id,
                    Author = i % 2 == 0 ? CrmAuthor.Client : CrmAuthor.Team, Sender = i % 2 == 0 ? "" : "Maria Souza", Text = lines[i],
                });
            }

            db.CrmOutcomes.Add(new CrmOutcome { ConversationId = id, Stage = stage, CheckedAt = at, FirstAt = at, LastAt = at.AddMinutes(3), Sender = "Maria Souza", ClientLines = 2, TeamLines = 2 });
        }

        Talk("7001", "Digitação", "PARCELA-SIMULADA: vou simular a sua parcela agora.");
        Talk("7002", "Aguardando Digitação", "PARCELA-SIMULADA: já simulei, olha só.");
        Talk("7003", "Cip", "PARCELA-SIMULADA: simulação feita.");
        Talk("7004", "Perdido", "EMPATIA-EXTRA: entendo, é muita coisa.");
        Talk("7005", "Perdido", "Ok.");
        Talk("7006", "Perdido", "Certo.");
        Talk("7007", "Proposta Enviada", "PARCELA-SIMULADA: mandei a proposta.");
        db.SaveChanges();
    }

    private static async Task<JsonElement> BuildAsync(TestApp app, HttpClient rh)
    {
        var started = await rh.PostAsJsonAsync("/api/v1/rh/persona/build", new { rules = new { minPerGroup = 3, perGroup = 10 } });
        Assert.Equal(HttpStatusCode.Accepted, started.StatusCode);
        var number = (await started.Json()).GetProperty("number").GetInt32();
        await app.Services.GetRequiredService<RhJobs>().WaitAsync(RhJobs.PersonaBuild);
        return await rh.GetAsync($"/api/v1/rh/persona/versions/{number}").Json();
    }

    [Fact]
    public async Task Motor_monta_a_persona_com_as_tres_listas_e_versoes_comparaveis()
    {
        var ai = new FakeAi();
        using var app = new TestApp { AssistantModel = ai };
        var (owner, rh) = await StartAsync(app);
        SeedCases(app);

        var v1 = await BuildAsync(app, rh);
        Assert.Equal("ready", v1.GetProperty("status").GetString());
        Assert.Equal(1, v1.GetProperty("number").GetInt32());
        Assert.False(v1.GetProperty("active").GetBoolean());
        Assert.Equal(1, v1.GetProperty("manualVersion").GetInt32());

        // Lista 1, competências: aparecem mais nos que fecharam. Peso proporcional à diferença, soma 100.
        var competences = v1.GetProperty("competences").EnumerateArray().ToDictionary(c => c.GetProperty("code").GetString()!);
        Assert.Equal(["conducao", "empatia"], competences.Keys.Order());
        Assert.Equal(59, competences["conducao"].GetProperty("weight").GetDouble());
        Assert.Equal(41, competences["empatia"].GetProperty("weight").GetDouble());
        Assert.Equal(100, competences["conducao"].GetProperty("stats").GetProperty("difference").GetDouble());
        Assert.Equal("Conduz sempre até a simulação.", competences["conducao"].GetProperty("anchors").GetProperty("5").GetString());
        var evidence = competences["conducao"].GetProperty("evidence").EnumerateArray().First();
        Assert.Equal("won", evidence.GetProperty("outcome").GetString());
        Assert.StartsWith("caso-", evidence.GetProperty("case").GetString());

        // Lista 2, divergência: o manual pede clareza, mas ela aparece igual nos que fecharam e nos perdidos.
        Assert.Equal("clareza", Assert.Single(v1.GetProperty("divergences").EnumerateArray()).GetProperty("code").GetString());
        // Lista 3, candidata nova: o áudio curto só aparece nos que fecharam e o manual não cita.
        Assert.Equal("audio_curto", Assert.Single(v1.GetProperty("newCandidates").EnumerateArray()).GetProperty("code").GetString());
        // Acolhimento não teve situação para aparecer: não foi medido.
        Assert.Equal("acolhimento", Assert.Single(v1.GetProperty("report").GetProperty("notMeasured").EnumerateArray()).GetProperty("code").GetString());

        // A base: Digitação, Aguardando Digitação e Cip contam como fechou; Proposta Enviada não entra.
        var basis = v1.GetProperty("basis");
        Assert.Equal(3, basis.GetProperty("wonRead").GetInt32());
        Assert.Equal(3, basis.GetProperty("lostRead").GetInt32());
        Assert.True(basis.GetProperty("byOutcome").GetBoolean());

        // A IA nunca recebe o desfecho nem o nome do cliente.
        foreach (var sent in ai.Requests.Select(r => r.Input))
        {
            foreach (var leaked in (string[])["Antonio", "Pereira", "Digitação", "Perdido", "Cip", "fechou", "556190000"])
            {
                Assert.DoesNotContain(leaked, sent);
            }
        }

        // Versão 2: a âncora da condução mudou. A diferença aparece na versão e lado a lado.
        ai.ConducaoAnchor5 = "Conduz até a simulação e confirma o próximo passo.";
        var v2 = await BuildAsync(app, rh);
        Assert.Equal(2, v2.GetProperty("number").GetInt32());
        Assert.Equal(1, v2.GetProperty("previous").GetInt32());
        Assert.Equal("conducao", Assert.Single(v2.GetProperty("diff").GetProperty("anchorsChanged").EnumerateArray()).GetString());
        var compare = await rh.GetAsync("/api/v1/rh/persona/compare?from=1&to=2").Json();
        var rows = compare.GetProperty("rows").EnumerateArray().ToDictionary(r => r.GetProperty("code").GetString()!, r => r.GetProperty("change").GetString());
        Assert.Equal("changed", rows["conducao"]);
        Assert.Equal("same", rows["empatia"]);
        Assert.Equal(2, (await rh.GetAsync("/api/v1/rh/persona/versions").Json()).GetProperty("versions").GetArrayLength());

        // Nenhuma vigente até uma pessoa decidir.
        Assert.Equal(HttpStatusCode.NotFound, (await rh.GetAsync("/api/v1/rh/persona")).StatusCode);
        var active = await rh.PostAsJsonAsync("/api/v1/rh/persona/versions/1/activate", new { by = "Analista do RH" }).Json();
        Assert.True(active.GetProperty("active").GetBoolean());
        Assert.Equal("Analista do RH", active.GetProperty("activatedBy").GetString());
        Assert.Equal(1, (await rh.GetAsync("/api/v1/rh/persona").Json()).GetProperty("number").GetInt32());
        await rh.PostAsync("/api/v1/rh/persona/versions/2/activate", null);
        Assert.Equal(2, (await rh.GetAsync("/api/v1/rh/persona").Json()).GetProperty("number").GetInt32());

        // Administrador comum não entra.
        var admin = await app.AdminAsync(owner, "Paula", "admin");
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync("/api/v1/rh/persona/versions")).StatusCode);
    }

    private static async Task<HttpClient> ActivePersonaAsync(TestApp app, FakeAi ai)
    {
        var (_, rh) = await StartAsync(app);
        SeedCases(app);
        await BuildAsync(app, rh);
        await rh.PostAsync("/api/v1/rh/persona/versions/1/activate", null);
        ai.Requests.Clear();
        return rh;
    }

    [Fact]
    public async Task Os_tres_avaliadores_dao_nota_pela_persona()
    {
        var ai = new FakeAi();
        using var app = new TestApp { AssistantModel = ai };
        var rh = await ActivePersonaAsync(app, ai);

        // Fase 1, sem IA: condução 5 (100), empatia 3 (50); pesos 59 e 41.
        var interview = await rh.PostAsJsonAsync("/api/v1/rh/evaluations/interview", new
        {
            answers = new object[]
            {
                new { competence = "conducao", score = 5, evidence = "Contou como levou um cliente até a simulação." },
                new { competence = "empatia", score = 3, evidence = "Falou pouco sobre o cliente." },
            },
        }).Json();
        Assert.Equal(1, interview.GetProperty("phase").GetInt32());
        Assert.Equal(79.5, interview.GetProperty("score").GetDouble());
        Assert.Equal(1, interview.GetProperty("personaVersion").GetInt32());
        Assert.Equal("fase1/1", interview.GetProperty("evaluator").GetString());
        Assert.Contains("Às vezes.", interview.GetProperty("detail")[1].GetProperty("justification").GetString());
        Assert.Empty(ai.Requests);
        // Ficha sem todas as competências não vale.
        Assert.Equal(HttpStatusCode.BadRequest, (await rh.PostAsJsonAsync("/api/v1/rh/evaluations/interview", new
        {
            answers = new[] { new { competence = "conducao", score = 5, evidence = "x" } },
        })).StatusCode);

        // Fase 2: múltipla escolha pelo gabarito; escrita pela IA, com erro de produto limitando a nota a 2.
        ai.Written = input => """{"respostas":[{"indice":0,"nota":5,"produto":"incorreto","justificativa":"Disse que a parcela sobe.","erros_de_produto":["Na portabilidade a parcela não pode aumentar."]}]}""";
        var test = await rh.PostAsJsonAsync("/api/v1/rh/evaluations/test", new
        {
            answers = new object[]
            {
                new { competence = "conducao", type = "multipla_escolha", statement = "O cliente hesitou. O que fazer?", alternatives = new[] { new { id = "a", text = "Simular" }, new { id = "b", text = "Encerrar" } }, answer = "a", response = "a" },
                new { competence = "empatia", type = "escrita", statement = "O cliente diz que tem medo da parcela subir.", response = "Calma, a parcela sobe só um pouquinho." },
                new { competence = "lideranca", type = "escrita", statement = "Fora da persona.", response = "x" },
            },
        }).Json();
        Assert.Equal(2, test.GetProperty("phase").GetInt32());
        // Condução 100 (peso 59) e empatia nota 2 = 25 (peso 41).
        Assert.Equal(69.3, test.GetProperty("score").GetDouble());
        Assert.Equal("lideranca", Assert.Single(test.GetProperty("ignored").EnumerateArray()).GetString());
        Assert.Single(test.GetProperty("productErrors").EnumerateArray());
        Assert.Single(ai.Requests);
        Assert.DoesNotContain("Fora da persona", ai.Requests[0].Input);

        // Fase 3: a empatia não teve oportunidade e fica fora da média; a faixa não muda a régua.
        ai.Simulation = input => """{"competencias":[{"codigo":"conducao","avaliavel":true,"nota":3,"justificativa":"Simulou, mas não confirmou o próximo passo.","trechos":["Vou simular."]},{"codigo":"empatia","avaliavel":false,"nota":1,"justificativa":"","trechos":[]}],"erros_de_produto":[]}""";
        var simulation = await rh.PostAsJsonAsync("/api/v1/rh/evaluations/simulation", new
        {
            clientPersona = new { temperamento = "desconfiado", produto = "portabilidade" }, difficulty = 3,
            transcript = new[] { new { author = "cliente", text = "Oi, quero ver a portabilidade." }, new { author = "candidata", text = "Vou simular." } },
        }).Json();
        Assert.Equal(3, simulation.GetProperty("phase").GetInt32());
        Assert.Equal(50, simulation.GetProperty("score").GetDouble());
        Assert.Equal(3, simulation.GetProperty("difficulty").GetInt32());
        Assert.Equal("empatia", Assert.Single(simulation.GetProperty("notMeasured").EnumerateArray()).GetString());
        Assert.Equal("fase3/1", simulation.GetProperty("evaluator").GetString());
        Assert.Contains("Vou simular.", ai.Requests.Last().Input);

        // Versão que não existe.
        Assert.Equal(HttpStatusCode.NotFound, (await rh.PostAsJsonAsync("/api/v1/rh/evaluations/interview", new
        {
            personaVersion = 9, answers = new[] { new { competence = "conducao", score = 5, evidence = "x" } },
        })).StatusCode);
    }

    [Fact]
    public async Task Recalibracao_corrige_o_peso_que_erra_sempre_no_mesmo_ponto()
    {
        var ai = new FakeAi();
        using var app = new TestApp { AssistantModel = ai };
        var rh = await ActivePersonaAsync(app, ai);

        // O RH contratou cinco candidatas com nota baixa: a condução puxou a nota para baixo em todas.
        object Decision(bool against) => new
        {
            personaVersion = 1, finalScore = 50, decision = "contratar", againstSuggestion = against,
            reasonCode = "peso_alto", reasonCompetence = "conducao", competences = new Dictionary<string, double> { ["conducao"] = 20, ["empatia"] = 90 },
        };

        // Quatro contra a sugestão ainda não bastam.
        var few = await rh.PostAsJsonAsync("/api/v1/rh/persona/recalibrate", new { decisions = Enumerable.Range(0, 4).Select(_ => Decision(true)) }).Json();
        Assert.False(few.GetProperty("created").GetBoolean());

        var result = await rh.PostAsJsonAsync("/api/v1/rh/persona/recalibrate", new { decisions = Enumerable.Range(0, 5).Select(_ => Decision(true)).Append(Decision(false)) }).Json();
        Assert.True(result.GetProperty("created").GetBoolean());
        var version = result.GetProperty("version");
        Assert.Equal("recalibration", version.GetProperty("origin").GetString());
        Assert.Equal(1, version.GetProperty("previous").GetInt32());
        Assert.False(version.GetProperty("active").GetBoolean());
        var weights = version.GetProperty("competences").EnumerateArray().ToDictionary(c => c.GetProperty("code").GetString()!, c => c.GetProperty("weight").GetDouble());
        Assert.True(weights["conducao"] < 59);
        Assert.True(weights["empatia"] > 41);
        Assert.Equal(100, weights.Values.Sum());
        Assert.Equal(5, result.GetProperty("report").GetProperty("against").GetInt32());
        Assert.Empty(ai.Requests); // sem IA

        // Motivo em texto livre é recusado.
        Assert.Equal(HttpStatusCode.BadRequest, (await rh.PostAsJsonAsync("/api/v1/rh/persona/recalibrate", new
        {
            decisions = new[] { new { personaVersion = 1, decision = "contratar", againstSuggestion = true, reason = "Ela é jovem e dinâmica." } },
        })).StatusCode);
    }

    [Fact]
    public async Task Gera_as_50_personas_propostas_na_distribuicao_combinada()
    {
        var ai = new FakeAi();
        using var app = new TestApp { AssistantModel = ai };
        var (_, rh) = await StartAsync(app);

        Assert.Equal(HttpStatusCode.Accepted, (await rh.PostAsync("/api/v1/rh/personas/seed", null)).StatusCode);
        await app.Services.GetRequiredService<RhJobs>().WaitAsync(RhJobs.PersonaSeed);
        var list = await rh.GetAsync("/api/v1/rh/personas").Json();
        var personas = list.GetProperty("personas").EnumerateArray().ToList();
        Assert.Equal(50, personas.Count);
        Assert.All(personas, p => Assert.Equal("proposed", p.GetProperty("status").GetString()));
        Assert.Equal("PC-01", personas[0].GetProperty("code").GetString());
        Assert.Equal("PC-50", personas[^1].GetProperty("code").GetString());
        var byDifficulty = personas.GroupBy(p => p.GetProperty("difficulty").GetInt32()).ToDictionary(g => g.Key, g => g.Count());
        Assert.Equal((15, 20, 15), (byDifficulty[1], byDifficulty[2], byDifficulty[3]));
        Assert.Equal("portabilidade", personas[0].GetProperty("profile").GetProperty("produto").GetString());
        Assert.Contains("Objeção típica", personas[0].GetProperty("text").GetString());
        Assert.Equal(6, ai.Requests.Count); // 10 + 5, 10 + 10, 10 + 5

        var jobs = await rh.GetAsync("/api/v1/rh/persona/jobs").Json();
        Assert.Equal(0, jobs.GetProperty("personasMissing").GetProperty("medium").GetInt32());
        Assert.Equal(HttpStatusCode.Conflict, (await rh.PostAsync("/api/v1/rh/personas/seed", null)).StatusCode);
    }
}
