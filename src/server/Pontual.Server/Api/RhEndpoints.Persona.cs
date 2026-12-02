using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Pontual.Server.Data;
using Pontual.Server.Rh;

namespace Pontual.Server.Api;

/// <summary>
/// A persona "atendente ideal" por competências e o que mede a candidata (P6 a P12): motor de persona, versões,
/// avaliadores das três fases, geração das personas de cliente e recalibração com as decisões do RH. Tudo atrás da
/// chave da Central de RH ou do superadministrador. O que chama a IA tem o mesmo teto por minuto das outras rotas.
/// </summary>
public static partial class RhEndpoints
{
    private static void MapPersona(RouteGroupBuilder api)
    {
        api.MapPost("/rh/persona/build", BuildPersonaAsync).Rh().RequireRateLimiting(AiRateLimit);
        api.MapGet("/rh/persona/jobs", JobsAsync).Rh();
        api.MapGet("/rh/persona", CurrentPersonaAsync).Rh();
        api.MapGet("/rh/persona/versions", PersonaVersionsAsync).Rh();
        api.MapGet("/rh/persona/versions/{number:int}", PersonaVersionAsync).Rh();
        api.MapGet("/rh/persona/compare", ComparePersonaAsync).Rh();
        api.MapPost("/rh/persona/versions/{number:int}/activate", ActivatePersonaAsync).Rh();
        api.MapPost("/rh/persona/recalibrate", RecalibrateAsync).Rh();

        api.MapPost("/rh/evaluations/interview", InterviewAsync).Rh();
        api.MapPost("/rh/evaluations/test", TestAsync).Rh().RequireRateLimiting(AiRateLimit);
        api.MapPost("/rh/evaluations/simulation", SimulationAsync).Rh().RequireRateLimiting(AiRateLimit);

        api.MapPost("/rh/personas/seed", SeedPersonasAsync).Rh().RequireRateLimiting(AiRateLimit);
    }

    private static JsonElement Raw(string json, string fallback) =>
        JsonSerializer.Deserialize<JsonElement>(string.IsNullOrWhiteSpace(json) ? fallback : json);

    private static object VersionHead(RhPersonaVersion v) => new
    {
        number = v.Number, status = v.Status, origin = v.Origin, previous = v.PreviousNumber, createdAt = v.CreatedAt, createdBy = v.CreatedBy,
        finishedAt = v.FinishedAt, from = v.PeriodFrom, to = v.PeriodTo, manualVersion = v.ManualVersion, active = v.Active,
        activatedAt = v.ActivatedAt, activatedBy = v.ActivatedBy, competences = RhPersonaJson.Competences(v).Count, error = v.Error,
    };

    private static object VersionView(RhPersonaVersion v) => new
    {
        contract = RhCentral.Contract,
        number = v.Number, status = v.Status, origin = v.Origin, previous = v.PreviousNumber, createdAt = v.CreatedAt, createdBy = v.CreatedBy,
        finishedAt = v.FinishedAt, from = v.PeriodFrom, to = v.PeriodTo, manualVersion = v.ManualVersion, active = v.Active,
        activatedAt = v.ActivatedAt, activatedBy = v.ActivatedBy, error = v.Error,
        competences = Raw(v.CompetencesJson, "[]"), divergences = Raw(v.DivergencesJson, "[]"), newCandidates = Raw(v.NewCandidatesJson, "[]"),
        diff = Raw(v.DiffJson, "{}"), basis = Raw(v.BaseJson, "{}"), report = Raw(v.ReportJson, "{}"),
    };

    private sealed record RulesBody(double? CompetenceRate, double? NewRate, int? MinPerGroup, int? PerGroup);

    private sealed record BuildBody(string? From, string? To, RulesBody? Rules);

    /// <summary>Recalcula a persona (P6). Responde 202 com o número da versão nova; o trabalho segue em segundo plano.</summary>
    private static async Task<IResult> BuildPersonaAsync(
        HttpContext context, PontualDb db, RhPersonaEngine engine, RhJobs jobs, AuditWriter audit, TimeProvider time, CancellationToken ct)
    {
        var caller = Caller(context);
        var body = await context.ReadBodyAsync<BuildBody>();
        var (from, to) = Period(body.From, body.To, time);
        var r = body.Rules;
        var rules = new RhPersonaRules(
            Math.Clamp(r?.CompetenceRate ?? 50, 0, 100), Math.Clamp(r?.NewRate ?? 30, 0, 100),
            Math.Clamp(r?.MinPerGroup ?? 30, 1, 100), Math.Clamp(r?.PerGroup ?? 30, 1, 100));

        await RhPersonaEngine.CloseStaleAsync(db, jobs, ct);
        if (jobs.Status(RhJobs.PersonaBuild).Running)
        {
            throw ApiError.Conflict("Já há um recálculo da persona em andamento. Acompanhe em GET /api/v1/rh/persona/jobs.");
        }

        var version = await engine.OpenAsync(from, to, caller.Name, ct);
        var number = version.Number;
        if (!jobs.TryStart(RhJobs.PersonaBuild, caller.Name, (services, progress, stop) =>
                services.GetRequiredService<RhPersonaEngine>().BuildAsync(number, rules, progress, stop)))
        {
            version.Status = RhPersonaStatus.Failed;
            version.Error = "Outro recálculo começou ao mesmo tempo.";
            await db.SaveChangesAsync(ct);
            throw ApiError.Conflict("Já há um recálculo da persona em andamento.");
        }

        await audit.SaveAsync(db, caller.Audit("rh.persona.build", $"{caller.Name} pediu o recálculo da persona (versão {number}, de {from:yyyy-MM-dd} a {to:yyyy-MM-dd})"), cancellationToken: ct);
        return Results.Accepted($"/api/v1/rh/persona/versions/{number}", new { contract = RhCentral.Contract, number, status = RhPersonaStatus.Building });
    }

    private static object JobView(RhJobs.State s) => new
    {
        running = s.Running, startedAt = s.StartedAt, finishedAt = s.FinishedAt, progress = s.Progress, error = s.Error, startedBy = s.StartedBy,
    };

    /// <summary>Como estão os trabalhos em segundo plano: o recálculo da persona e a geração das personas de cliente.</summary>
    private static async Task<IResult> JobsAsync(HttpContext context, PontualDb db, RhJobs jobs, CancellationToken ct)
    {
        Caller(context);
        await RhPersonaEngine.CloseStaleAsync(db, jobs, ct);
        var missing = await RhPersonaSeed.MissingAsync(db, RhPersonaSeed.Default, ct);
        return Results.Ok(new
        {
            contract = RhCentral.Contract,
            build = JobView(jobs.Status(RhJobs.PersonaBuild)),
            seed = JobView(jobs.Status(RhJobs.PersonaSeed)),
            personasMissing = new { easy = missing[1], medium = missing[2], hard = missing[3] },
        });
    }

    private static async Task<IResult> CurrentPersonaAsync(HttpContext context, PontualDb db, CancellationToken ct)
    {
        Caller(context);
        var active = await db.RhPersonaVersions.AsNoTracking().FirstOrDefaultAsync(v => v.Active, ct)
            ?? throw ApiError.NotFound("Nenhuma versão da persona está vigente.");
        return Results.Ok(VersionView(active));
    }

    private static async Task<IResult> PersonaVersionsAsync(HttpContext context, PontualDb db, RhJobs jobs, CancellationToken ct)
    {
        Caller(context);
        await RhPersonaEngine.CloseStaleAsync(db, jobs, ct);
        var versions = await db.RhPersonaVersions.AsNoTracking().OrderByDescending(v => v.Number).ToListAsync(ct);
        return Results.Ok(new { contract = RhCentral.Contract, versions = versions.Select(VersionHead) });
    }

    private static async Task<IResult> PersonaVersionAsync(int number, HttpContext context, PontualDb db, CancellationToken ct)
    {
        Caller(context);
        var version = await db.RhPersonaVersions.AsNoTracking().FirstOrDefaultAsync(v => v.Number == number, ct)
            ?? throw ApiError.NotFound($"A versão {number} da persona não existe.");
        return Results.Ok(VersionView(version));
    }

    /// <summary>Duas versões lado a lado (P7): cada competência com o antes e o depois, e o que mudou.</summary>
    private static async Task<IResult> ComparePersonaAsync(int? from, int? to, HttpContext context, PontualDb db, CancellationToken ct)
    {
        Caller(context);
        if (from is null || to is null)
        {
            throw ApiError.BadRequest("Informe as duas versões: from e to.");
        }

        var a = await db.RhPersonaVersions.AsNoTracking().FirstOrDefaultAsync(v => v.Number == from, ct) ?? throw ApiError.NotFound($"A versão {from} da persona não existe.");
        var b = await db.RhPersonaVersions.AsNoTracking().FirstOrDefaultAsync(v => v.Number == to, ct) ?? throw ApiError.NotFound($"A versão {to} da persona não existe.");
        var before = RhPersonaJson.Competences(a);
        var after = RhPersonaJson.Competences(b);
        var codes = after.Select(c => c.Code).Concat(before.Select(c => c.Code)).Distinct(StringComparer.Ordinal).ToList();
        object? Side(RhCompetence? c) => c is null ? null : new { name = c.Name, description = c.Description, weight = c.Weight, anchors = c.Anchors };
        return Results.Ok(new
        {
            contract = RhCentral.Contract, from = VersionHead(a), to = VersionHead(b), diff = RhPersonaJson.Diff(a.Number, before, after),
            rows = codes.Select(code =>
            {
                var x = before.FirstOrDefault(c => c.Code == code);
                var y = after.FirstOrDefault(c => c.Code == code);
                var change = x is null ? "entered" : y is null ? "left"
                    : Math.Abs(x.Weight - y.Weight) >= 0.01 || x.Description != y.Description || x.Name != y.Name || !x.Anchors.OrderBy(p => p.Key).SequenceEqual(y.Anchors.OrderBy(p => p.Key)) ? "changed"
                    : "same";
                return new { code, change, from = Side(x), to = Side(y) };
            }),
        });
    }

    private sealed record ActivateBody(string? By);

    /// <summary>Torna a versão vigente: é a que vale quando a Central de RH não diz qual usar. Decisão de uma pessoa.</summary>
    private static async Task<IResult> ActivatePersonaAsync(int number, HttpContext context, PontualDb db, AuditWriter audit, TimeProvider time, CancellationToken ct)
    {
        var caller = Caller(context);
        var body = context.Request.ContentLength is > 0 ? await context.ReadBodyAsync<ActivateBody>() : new ActivateBody(null);
        var version = await db.RhPersonaVersions.FirstOrDefaultAsync(v => v.Number == number, ct) ?? throw ApiError.NotFound($"A versão {number} da persona não existe.");
        if (version.Status != RhPersonaStatus.Ready || RhPersonaJson.Competences(version).Count == 0)
        {
            throw ApiError.Conflict($"A versão {number} não pode valer: {(version.Status != RhPersonaStatus.Ready ? $"ela está {version.Status}" : "não tem competências")}.");
        }

        if (!version.Active)
        {
            await db.RhPersonaVersions.Where(v => v.Active).ExecuteUpdateAsync(s => s.SetProperty(v => v.Active, false), ct);
            version.Active = true;
            version.ActivatedAt = time.GetUtcNow().UtcDateTime;
            version.ActivatedBy = Input.Truncated(body.By, 120) is { Length: > 0 } who ? who : caller.Name;
            await audit.SaveAsync(db, caller.Audit("rh.persona.activate", $"{caller.Name} tornou vigente a versão {number} da persona ({version.ActivatedBy})"), cancellationToken: ct);
        }

        return Results.Ok(VersionView(version));
    }

    private sealed record DecisionInputBody(
        int? PersonaVersion, double? FinalScore, string? Decision, bool? AgainstSuggestion, string? ReasonCode, string? ReasonCompetence,
        string? Reason, Dictionary<string, double>? Competences);

    private sealed record RecalibrateBody(int? BaseVersion, List<DecisionInputBody>? Decisions);

    /// <summary>
    /// Recalibração (P12): recebe as decisões do RH e, se a nota erra sempre no mesmo ponto, devolve uma versão nova da
    /// persona com os pesos corrigidos (não vigente). Motivo em texto livre é recusado de propósito: só a lista.
    /// </summary>
    private static async Task<IResult> RecalibrateAsync(HttpContext context, PontualDb db, AuditWriter audit, TimeProvider time, CancellationToken ct)
    {
        var caller = Caller(context);
        var body = await context.ReadBodyAsync<RecalibrateBody>();
        var list = body.Decisions ?? [];
        if (list.Count is 0 or > 2000)
        {
            throw ApiError.BadRequest("Mande de 1 a 2000 decisões em decisions.");
        }

        if (list.Any(d => !string.IsNullOrWhiteSpace(d.Reason)))
        {
            throw ApiError.BadRequest("O motivo em texto livre não entra na recalibração (é por ali que atributo pessoal contaminaria a persona). Mande só reasonCode e reasonCompetence.");
        }

        var decisions = list.Select(d => new RhDecisionInput(
            d.PersonaVersion ?? throw ApiError.BadRequest("Cada decisão precisa de personaVersion."),
            d.FinalScore is { } s ? Math.Clamp(s, 0, 100) : null,
            d.Decision switch
            {
                "contratar" or "hire" => true,
                "nao_contratar" or "no_hire" => false,
                _ => throw ApiError.BadRequest("decision aceita contratar ou nao_contratar."),
            },
            d.AgainstSuggestion ?? throw ApiError.BadRequest("Cada decisão precisa de againstSuggestion."),
            d.ReasonCode is null or "" ? "" : RhRecalibration.Reasons.Contains(d.ReasonCode) ? d.ReasonCode
                : throw ApiError.BadRequest($"reasonCode aceita: {string.Join(", ", RhRecalibration.Reasons)}."),
            Input.Truncated(d.ReasonCompetence, 40),
            (d.Competences ?? []).ToDictionary(p => p.Key, p => Math.Clamp(p.Value, 0, 100), StringComparer.Ordinal))).ToList();

        var baseVersion = body.BaseVersion is { } n
            ? await db.RhPersonaVersions.AsNoTracking().FirstOrDefaultAsync(v => v.Number == n, ct) ?? throw ApiError.NotFound($"A versão {n} da persona não existe.")
            : await db.RhPersonaVersions.AsNoTracking().FirstOrDefaultAsync(v => v.Active, ct) ?? throw ApiError.Conflict("Nenhuma versão vigente para recalibrar. Informe baseVersion.");
        var competences = RhPersonaJson.Competences(baseVersion);
        if (baseVersion.Status != RhPersonaStatus.Ready || competences.Count == 0)
        {
            throw ApiError.Conflict($"A versão {baseVersion.Number} não está pronta ou não tem competências.");
        }

        var (result, report) = RhRecalibration.Run(baseVersion.Number, competences, decisions, new RhPersonaRules().MinWeight);
        RhPersonaVersion? created = null;
        if (report.Adjustments.Count > 0)
        {
            var now = time.GetUtcNow().UtcDateTime;
            created = new RhPersonaVersion
            {
                Number = (await db.RhPersonaVersions.MaxAsync(v => (int?)v.Number, ct) ?? 0) + 1,
                Status = RhPersonaStatus.Ready, Origin = RhPersonaOrigin.Recalibration, PreviousNumber = baseVersion.Number,
                CreatedAt = now, CreatedBy = caller.Name, FinishedAt = now, PeriodFrom = baseVersion.PeriodFrom, PeriodTo = baseVersion.PeriodTo,
                ManualVersion = baseVersion.ManualVersion, CompetencesJson = RhPersonaJson.Write(result),
                DivergencesJson = baseVersion.DivergencesJson, NewCandidatesJson = baseVersion.NewCandidatesJson,
                DiffJson = RhPersonaJson.Write(RhPersonaJson.Diff(baseVersion.Number, competences, result)),
                BaseJson = RhPersonaJson.Write(new
                {
                    recalibratedFrom = baseVersion.Number, decisions = report.Decisions, against = report.Against,
                    description = $"Versão {baseVersion.Number} recalibrada com {report.Used} decisões do RH ({report.Against} contra a sugestão).",
                }),
                ReportJson = RhPersonaJson.Write(report),
            };
            db.RhPersonaVersions.Add(created);
        }

        await audit.SaveAsync(db, caller.Audit("rh.persona.recalibrate", created is null
            ? $"{caller.Name} pediu a recalibração da versão {baseVersion.Number} da persona: nada mudou"
            : $"{caller.Name} recalibrou a versão {baseVersion.Number} da persona: nasceu a versão {created.Number} (não vigente)"), cancellationToken: ct);
        return Results.Ok(new { contract = RhCentral.Contract, created = created is not null, version = created is null ? null : VersionView(created), report });
    }

    private static object EvaluationView(RhEvaluation e, int? difficulty = null) => new
    {
        contract = RhCentral.Contract, phase = e.Phase, difficulty, score = e.Score, personaVersion = e.PersonaVersion, evaluator = e.Evaluator,
        detail = e.Detail.Select(d => new { competence = d.Competence, name = d.Name, weight = d.Weight, score = d.Score, justification = d.Justification, excerpts = d.Excerpts }),
        notMeasured = e.NotMeasured, ignored = e.Ignored, productErrors = e.ProductErrors,
    };

    private sealed record InterviewItemBody(string? Competence, int? Score, string? Evidence);

    private sealed record InterviewBody(int? PersonaVersion, List<InterviewItemBody>? Answers);

    /// <summary>Fase 1 (P8): a ficha da entrevista vira nota, sem IA.</summary>
    private static async Task<IResult> InterviewAsync(HttpContext context, RhEvaluators evaluators, PontualDb db, AuditWriter audit, CancellationToken ct)
    {
        var caller = Caller(context);
        var body = await context.ReadBodyAsync<InterviewBody>();
        var answers = (body.Answers ?? []).Select(a => new RhInterviewAnswer(
            Required(a.Competence, 40, "competence"),
            a.Score is >= 1 and <= 5 ? a.Score.Value : throw ApiError.BadRequest("A nota de cada competência vai de 1 a 5."),
            Required(a.Evidence, 2000, "evidence"))).ToList();
        if (answers.Count == 0)
        {
            throw ApiError.BadRequest("Mande as notas da ficha em answers.");
        }

        var result = await evaluators.InterviewAsync(body.PersonaVersion, answers, ct);
        await audit.SaveAsync(db, caller.Audit("rh.evaluation.interview", $"{caller.Name} pediu a nota da fase 1 (entrevista) com a versão {result.PersonaVersion} da persona"), cancellationToken: ct);
        return Results.Ok(EvaluationView(result));
    }

    private sealed record TestItemBody(
        Guid? QuestionId, string? Competence, string? Type, string? Statement, List<AlternativeBody>? Alternatives, string? Answer, double? Weight, string? Response);

    private sealed record TestBody(int? PersonaVersion, List<TestItemBody>? Answers);

    /// <summary>
    /// Fase 2 (P9). Cada resposta vem com <c>questionId</c> (a questão que a Central de RH já mandou para
    /// <c>/rh/questions</c>) ou com a questão inteira (competence, type, statement, alternatives, answer, weight).
    /// </summary>
    private static async Task<IResult> TestAsync(HttpContext context, RhEvaluators evaluators, PontualDb db, AuditWriter audit, CancellationToken ct)
    {
        var caller = Caller(context);
        var body = await context.ReadBodyAsync<TestBody>();
        var items = body.Answers ?? [];
        if (items.Count is 0 or > 100)
        {
            throw ApiError.BadRequest("Mande de 1 a 100 respostas em answers.");
        }

        var ids = items.Where(i => i.QuestionId is not null).Select(i => i.QuestionId!.Value).ToList();
        var stored = await db.RhQuestions.AsNoTracking().Where(q => ids.Contains(q.Id)).ToDictionaryAsync(q => q.Id, ct);
        var answers = new List<RhTestAnswer>();
        foreach (var i in items)
        {
            var response = Input.Truncated(i.Response, MaxAnswer);
            if (i.QuestionId is { } id)
            {
                var q = stored.GetValueOrDefault(id) ?? throw ApiError.NotFound($"A questão {id} não está na Central Neural. Mande a questão inteira ou envie-a antes em /rh/questions.");
                var alternatives = JsonSerializer.Deserialize<List<AlternativeBody>>(q.AlternativesJson is { Length: > 0 } a ? a : "[]", JsonSerializerOptions.Web) ?? [];
                answers.Add(new RhTestAnswer(q.Competence, q.Kind == RhQuestionKind.MultipleChoice ? RhEvaluators.MultipleChoice : RhEvaluators.Written,
                    q.Statement, [.. alternatives.Select(x => new RhAlternative(x.Id ?? "", x.Text ?? ""))], q.Answer, q.Weight, response));
                continue;
            }

            var kind = i.Type switch
            {
                "multipla_escolha" or "multiple_choice" => RhEvaluators.MultipleChoice,
                "escrita" or "written" => RhEvaluators.Written,
                _ => throw ApiError.BadRequest("Sem questionId, cada resposta precisa de type: multipla_escolha ou escrita."),
            };
            var key = kind == RhEvaluators.MultipleChoice ? Required(i.Answer, 40, "answer (o gabarito)") : "";
            answers.Add(new RhTestAnswer(Required(i.Competence, 40, "competence"), kind, Required(i.Statement, MaxStatement, "statement"),
                [.. (i.Alternatives ?? []).Select(x => new RhAlternative(Input.Truncated(x.Id, 40), Input.Truncated(x.Text, MaxAlternative)))],
                key, i.Weight is > 0 and <= 100 ? i.Weight.Value : 1, response));
        }

        var result = await evaluators.TestAsync(body.PersonaVersion, answers, ct);
        await audit.SaveAsync(db, caller.Audit("rh.evaluation.test", $"{caller.Name} pediu a nota da fase 2 (teste situacional) com a versão {result.PersonaVersion} da persona"), cancellationToken: ct);
        return Results.Ok(EvaluationView(result));
    }

    private sealed record TranscriptTurnBody(string? Author, string? Text);

    private sealed record SimulationBody(int? PersonaVersion, Guid? ClientPersonaId, JsonElement? ClientPersona, int? Difficulty, List<TranscriptTurnBody>? Transcript);

    /// <summary>Fase 3 (P10): o simulador do Erick entrega a transcrição; a nota é daqui.</summary>
    private static async Task<IResult> SimulationAsync(HttpContext context, RhEvaluators evaluators, PontualDb db, AuditWriter audit, CancellationToken ct)
    {
        var caller = Caller(context);
        var body = await context.ReadBodyAsync<SimulationBody>();
        string personaJson;
        int? difficulty = body.Difficulty;
        if (body.ClientPersonaId is { } id)
        {
            var p = await db.RhPersonas.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw ApiError.NotFound("Persona de cliente não encontrada na Central Neural.");
            personaJson = JsonSerializer.Serialize(new { codigo = p.Code, perfil = JsonSerializer.Deserialize<JsonElement>(p.ProfileJson), temperamento = p.Temperament, objecao_tipica = p.TypicalObjection, texto = p.Text });
            difficulty ??= p.Difficulty;
        }
        else if (body.ClientPersona is { ValueKind: JsonValueKind.Object } persona)
        {
            personaJson = persona.GetRawText();
        }
        else
        {
            throw ApiError.BadRequest("Informe clientPersonaId ou clientPersona (o perfil do cliente, como objeto).");
        }

        if (personaJson.Length > MaxPersona)
        {
            throw ApiError.BadRequest($"O perfil do cliente aceita no máximo {MaxPersona} caracteres.");
        }

        if (difficulty is not (>= 1 and <= 3))
        {
            throw ApiError.BadRequest("Informe difficulty: a faixa de dificuldade (1 a 3).");
        }

        var turns = body.Transcript ?? [];
        if (turns.Count is 0 or > 120)
        {
            throw ApiError.BadRequest("A transcrição precisa de 1 a 120 falas.");
        }

        var transcript = turns.Select(t => new RhTranscriptTurn(
            t.Author switch
            {
                "cliente" or "client" => RhEvaluators.Client,
                "candidata" or "candidate" or "attendant" => RhEvaluators.Candidate,
                _ => throw ApiError.BadRequest("Cada fala precisa de author: cliente ou candidata."),
            },
            Required(t.Text, MaxTurn, "text"))).ToList();

        var result = await evaluators.SimulationAsync(body.PersonaVersion, personaJson, difficulty.Value, transcript, ct);
        await audit.SaveAsync(db, caller.Audit("rh.evaluation.simulation", $"{caller.Name} pediu a nota da fase 3 (simulação, faixa {difficulty}) com a versão {result.PersonaVersion} da persona"), cancellationToken: ct);
        return Results.Ok(EvaluationView(result, difficulty));
    }

    private sealed record SeedBody(int? Easy, int? Medium, int? Hard);

    /// <summary>Gera as personas de cliente que faltam para a distribuição (P11). Responde 202; segue em segundo plano.</summary>
    private static async Task<IResult> SeedPersonasAsync(HttpContext context, PontualDb db, RhJobs jobs, AuditWriter audit, CancellationToken ct)
    {
        var caller = Caller(context);
        var body = context.Request.ContentLength is > 0 ? await context.ReadBodyAsync<SeedBody>() : new SeedBody(null, null, null);
        var target = RhPersonaSeed.Distribution(body.Easy, body.Medium, body.Hard);
        var missing = await RhPersonaSeed.MissingAsync(db, target, ct);
        if (missing.Values.Sum() == 0)
        {
            throw ApiError.Conflict("As personas dessa distribuição já existem (as rejeitadas não contam). Nada a gerar.");
        }

        var by = caller.Name;
        if (!jobs.TryStart(RhJobs.PersonaSeed, by, (services, progress, stop) => RhPersonaSeed.RunAsync(
                services.GetRequiredService<PontualDb>(), services.GetRequiredService<IRhAi>(), target, by, services.GetRequiredService<TimeProvider>(), progress, stop)))
        {
            throw ApiError.Conflict("Já há uma geração de personas em andamento. Acompanhe em GET /api/v1/rh/persona/jobs.");
        }

        await audit.SaveAsync(db, caller.Audit("rh.personas.seed", $"{caller.Name} pediu à IA {missing.Values.Sum()} personas sintéticas de cliente"), cancellationToken: ct);
        return Results.Accepted("/api/v1/rh/persona/jobs", new { contract = RhCentral.Contract, toGenerate = new { easy = missing[1], medium = missing[2], hard = missing[3] } });
    }
}
