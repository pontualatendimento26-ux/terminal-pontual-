using Microsoft.EntityFrameworkCore;
using Pontual.Domain.Authorization;
using Pontual.Server.Data;
using Pontual.Server.Rh;

namespace Pontual.Server.Api;

/// <summary>
/// As rotas do Agente RH (<c>/api/v1/rh/...</c>): a porta por onde ele lê a Central Neural (ver <see cref="IRhCentral"/>).
/// Só o superadministrador entra (decisão do dono). Tudo aqui é leitura; os casos de atendimento saem sempre anônimos.
/// </summary>
public static partial class RhEndpoints
{
    private static readonly Permission Access = Permission.ConfigEdit;

    public static void Map(RouteGroupBuilder api)
    {
        api.MapGet("/rh", StatusAsync).Rh();
        api.MapGet("/rh/strengths", StrengthsAsync).Rh();
        api.MapGet("/rh/knowledge", SearchAsync).Rh();
        api.MapGet("/rh/knowledge/{id:guid}", KnowledgeAsync).Rh();
        api.MapGet("/rh/cases", CasesAsync).Rh();
        api.MapGet("/rh/cases/{id}", CaseAsync).Rh();
        api.MapGet("/rh/attendants", AttendantsAsync).Rh();
        api.MapGet("/rh/attendants/{id}/behavior", BehaviorAsync).Rh();
        api.MapGet("/rh/attendants/{id}/services", ServicesAsync).Rh();
        api.MapGet("/rh/outcomes", OutcomesAsync).Rh();
        api.MapGet("/rh/manual", ManualAsync).Rh();
        api.MapGet("/rh/manual/versions", ManualVersionsAsync).Rh();
        api.MapGet("/rh/manual/diff", ManualDiffAsync).Rh();

        // As três capacidades que chamam a IA (gastam saldo): teto de chamadas por minuto.
        api.MapPost("/rh/knowledge/check", CheckAsync).Rh().RequireRateLimiting(AiRateLimit);
        api.MapPost("/rh/client/reaction", ReactionAsync).Rh().RequireRateLimiting(AiRateLimit);
        api.MapPost("/rh/personas/generate", PersonasAsync).Rh().RequireRateLimiting(AiRateLimit);
        api.MapPost("/rh/questions/distractors", DistractorsAsync).Rh().RequireRateLimiting(AiRateLimit);

        // O banco de questões do Agente RH: a única coisa que a Central de RH escreve na Central Neural.
        api.MapGet("/rh/questions", QuestionsAsync).Rh();
        api.MapPut("/rh/questions/{id:guid}", SaveQuestionAsync).Rh();
        api.MapPatch("/rh/questions/{id:guid}", ToggleQuestionAsync).Rh();

        // As personas de cliente aprovadas ou rejeitadas na Central de RH (à parte da base, como as questões).
        api.MapGet("/rh/personas", PersonasListAsync).Rh();
        api.MapPut("/rh/personas/{id:guid}", SavePersonaAsync).Rh();
        api.MapPatch("/rh/personas/{id:guid}", DecidePersonaAsync).Rh();

        // Login de TI na Central de RH: confere e-mail e senha de um superadministrador, com o mesmo teto de tentativas do painel.
        api.MapPost("/rh/auth/verify", VerifyLoginAsync).Rh().RequireRateLimiting(AccountEndpoints.LoginRateLimit);

        // A chave de API da Central de RH: só o superadministrador, no painel.
        api.MapGet("/rh/keys", KeysAsync).Panel(Access);
        api.MapPost("/rh/keys", CreateKeyAsync).Panel(Access);
        api.MapDelete("/rh/keys/{id:guid}", RevokeKeyAsync).Panel(Access);

        // O cofre: token de uso único por requisição.
        MapVault(api);

        // Persona por competências, avaliadores, personas de cliente e recalibração (P6 a P12).
        MapPersona(api);

        // Leitura de currículo pela IA: devolve os dados, não grava (quem grava é a Central de RH).
        MapResume(api);
    }

    public const string AiRateLimit = "rh-ai";

    private static RouteHandlerBuilder Rh(this RouteHandlerBuilder builder) => builder.Panel(Access).WithMetadata(new RhKeyRoute());

    /// <summary>Quem chama: a Central de RH com a chave de API, ou o superadministrador logado no painel.</summary>
    public static RhCaller Caller(HttpContext context)
    {
        if (context.Items[RhKeys.ItemKey] is RhApiKey key)
        {
            return new RhCaller($"Central de RH (chave {key.Name})", null, key);
        }

        var admin = Demand(context);
        return new RhCaller(admin.Name, admin, null);
    }

    private static object ManualHead(ManualVersion v) =>
        new { version = v.Id, at = v.At, approvedBy = v.ApprovedBy, note = v.Note, chars = v.Text.Length };

    /// <summary>Todas as versões do manual de comportamento, da mais nova para a mais antiga, sem o texto.</summary>
    private static async Task<IResult> ManualVersionsAsync(HttpContext context, PontualDb db, CancellationToken ct)
    {
        Caller(context);
        var versions = await db.ManualVersions.AsNoTracking().OrderByDescending(v => v.Id).ToListAsync(ct);
        return Results.Ok(new { contract = RhCentral.Contract, versions = versions.Select(ManualHead) });
    }

    /// <summary>
    /// O manual numa versão (<c>version</c>) ou como valia no fim de um dia de Brasília (<c>at</c>, aaaa-mm-dd).
    /// Sem nenhum dos dois: a versão de agora.
    /// </summary>
    private static async Task<IResult> ManualAsync(int? version, string? at, HttpContext context, PontualDb db, TimeProvider time, CancellationToken ct)
    {
        Caller(context);
        ManualVersion? found;
        if (version is { } number)
        {
            found = await db.ManualVersions.AsNoTracking().FirstOrDefaultAsync(v => v.Id == number, ct);
        }
        else if (!string.IsNullOrWhiteSpace(at))
        {
            var day = DateOnly.TryParseExact(at.Trim(), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var parsed)
                ? parsed : throw ApiError.BadRequest("Data inválida em at. Use aaaa-mm-dd.");
            var until = TimeZoneInfo.ConvertTimeToUtc(day.AddDays(1).ToDateTime(TimeOnly.MinValue), Pontual.Server.Assistant.AssistantPrompt.BrazilTime);
            found = await ManualHistory.AtAsync(db, until, ct);
        }
        else
        {
            found = await db.ManualVersions.AsNoTracking().OrderByDescending(v => v.Id).FirstOrDefaultAsync(ct);
        }

        if (found is null)
        {
            throw ApiError.NotFound("Não há versão do manual para esse pedido. O histórico só guarda o que foi salvo depois que ele começou.");
        }

        return Results.Ok(new { contract = RhCentral.Contract, version = found.Id, at = found.At, approvedBy = found.ApprovedBy, note = found.Note, text = found.Text });
    }

    /// <summary>A diferença, linha a linha, entre duas versões do manual.</summary>
    private static async Task<IResult> ManualDiffAsync(int? from, int? to, HttpContext context, PontualDb db, CancellationToken ct)
    {
        Caller(context);
        if (from is null || to is null)
        {
            throw ApiError.BadRequest("Informe as duas versões: from e to.");
        }

        var before = await db.ManualVersions.AsNoTracking().FirstOrDefaultAsync(v => v.Id == from, ct) ?? throw ApiError.NotFound($"Versão {from} do manual não encontrada.");
        var after = await db.ManualVersions.AsNoTracking().FirstOrDefaultAsync(v => v.Id == to, ct) ?? throw ApiError.NotFound($"Versão {to} do manual não encontrada.");
        var lines = ManualHistory.Diff(before.Text, after.Text);
        return Results.Ok(new
        {
            contract = RhCentral.Contract, from = ManualHead(before), to = ManualHead(after),
            added = lines.Count(l => l.Op == "+"), removed = lines.Count(l => l.Op == "-"),
            lines = lines.Select(l => new { op = l.Op, text = l.Text }),
        });
    }

    /// <summary>O Agente RH (e a atendente ideal, que é dele) é só do superadministrador.</summary>
    public static Admin Demand(HttpContext context)
    {
        var admin = context.Admin();
        return admin.Role == Role.SuperAdmin ? admin : throw ApiError.Forbidden("O Agente RH é só para o superadministrador.");
    }

    private static async Task<IResult> StatusAsync(HttpContext context, IRhCentral central, CancellationToken ct)
    {
        Caller(context);
        var status = await central.StatusAsync(ct);
        return Results.Ok(new { contract = RhCentral.Contract, attendants = status.Attendants, strengths = status.Strengths, knowledge = status.Knowledge, cases = status.Cases });
    }

    private static async Task<IResult> StrengthsAsync(HttpContext context, IRhCentral central, PontualDb db, AuditWriter audit, CancellationToken ct)
    {
        var admin = Caller(context);
        var strengths = await central.StrengthsAsync(ct);
        if (strengths.Count > 0)
        {
            await audit.SaveAsync(db, admin.Audit("rh.strengths.read", $"{admin.Name} leu os pontos fortes das atendentes pelo Agente RH"), cancellationToken: ct);
        }

        return Results.Ok(strengths.Select(s => new { name = s.Name, strengths = s.Strengths, profile = s.Profile, updatedAt = s.UpdatedAt }));
    }

    private static async Task<IResult> SearchAsync(string? q, int? max, HttpContext context, IRhCentral central, CancellationToken ct)
    {
        Caller(context);
        var hits = await central.SearchKnowledgeAsync(Input.Truncated(q, 200), max ?? 20, ct);
        return Results.Ok(hits.Select(h => new { id = h.Id, kind = h.Kind, title = h.Title, bank = h.Bank, part = h.Part, parts = h.Parts, snippet = h.Snippet }));
    }

    private static async Task<IResult> KnowledgeAsync(Guid id, HttpContext context, IRhCentral central, CancellationToken ct)
    {
        Caller(context);
        var item = await central.KnowledgeAsync(id, ct) ?? throw ApiError.NotFound("Conhecimento não encontrado, desativado ou reservado às atendentes.");
        return Results.Ok(new { id = item.Id, kind = item.Kind, title = item.Title, bank = item.Bank, content = item.Content });
    }

    private static async Task<IResult> CasesAsync(int? limit, HttpContext context, IRhCentral central, CancellationToken ct)
    {
        Caller(context);
        var cases = await central.CasesAsync(limit ?? 30, ct);
        return Results.Ok(cases.Select(c => new { id = c.Id, lines = c.Lines, clientLines = c.ClientLines, attendantLines = c.AttendantLines, days = c.Days }));
    }

    private static async Task<IResult> AttendantsAsync(HttpContext context, IRhCentral central, CancellationToken ct)
    {
        Caller(context);
        var attendants = await central.AttendantsAsync(ct);
        return Results.Ok(attendants.Select(a => new { id = a.Id, name = a.Name, profileUpdatedAt = a.ProfileUpdatedAt, profileVersions = a.ProfileVersions }));
    }

    /// <summary>Período em dias de Brasília (aaaa-mm-dd), os dois inclusive. Sem datas: os últimos 30 dias.</summary>
    private static (DateOnly From, DateOnly To) Period(string? from, string? to, TimeProvider time)
    {
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(time.GetUtcNow().UtcDateTime, Pontual.Server.Assistant.AssistantPrompt.BrazilTime));
        DateOnly Parse(string? text, DateOnly fallback, string name) =>
            string.IsNullOrWhiteSpace(text) ? fallback
            : DateOnly.TryParseExact(text.Trim(), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var day) ? day
            : throw ApiError.BadRequest($"Data inválida em {name}. Use aaaa-mm-dd.");
        var last = Parse(to, today, "to");
        var first = Parse(from, last.AddDays(-29), "from");
        if (first > last)
        {
            throw ApiError.BadRequest("O período está invertido: from é depois de to.");
        }

        return (first, last);
    }

    private static async Task<IResult> BehaviorAsync(
        string id, string? from, string? to, HttpContext context, IRhCentral central, PontualDb db, AuditWriter audit, TimeProvider time, CancellationToken ct)
    {
        var admin = Caller(context);
        var (first, last) = Period(from, to, time);
        var readings = await central.BehaviorAsync(Input.Truncated(id, 40), first, last, ct) ?? throw ApiError.NotFound("Atendente não encontrada.");
        if (readings.Count > 0)
        {
            await audit.SaveAsync(db, admin.Audit("rh.behavior.read", $"{admin.Name} leu a leitura de comportamento de uma atendente ({id}) pelo Agente RH"), cancellationToken: ct);
        }

        return Results.Ok(new
        {
            contract = RhCentral.Contract, from = first.ToString("yyyy-MM-dd"), to = last.ToString("yyyy-MM-dd"),
            readings = readings.Select(r => new
            {
                at = r.At, model = r.Model, summary = r.Summary, service = r.Service, style = r.Style, experience = r.Experience,
                strengths = r.Strengths, difficulties = r.Difficulties, recommendations = r.Recommendations, topics = r.Topics,
                messagesAnalyzed = r.MessagesAnalyzed, whatsAppAnalyzed = r.WhatsAppAnalyzed, crmAnalyzed = r.CrmAnalyzed,
            }),
        });
    }

    private static async Task<IResult> ServicesAsync(
        string id, string? from, string? to, int? limit, HttpContext context, IRhCentral central, TimeProvider time, CancellationToken ct)
    {
        Caller(context);
        var (first, last) = Period(from, to, time);
        var services = await central.ServicesAsync(Input.Truncated(id, 40), first, last, limit ?? 100, ct) ?? throw ApiError.NotFound("Atendente não encontrada.");
        return Results.Ok(new
        {
            contract = RhCentral.Contract, from = first.ToString("yyyy-MM-dd"), to = last.ToString("yyyy-MM-dd"), total = services.Total,
            efficacyAvailable = services.EfficacyAvailable, efficacyNote = services.EfficacyNote,
            items = services.Items.Select(s => new
            {
                caseId = s.CaseId, day = s.Day.ToString("yyyy-MM-dd"), lines = s.Lines, clientLines = s.ClientLines,
                attendantLines = s.AttendantLines, effective = s.Effective, stage = s.Stage,
            }),
        });
    }

    /// <summary>
    /// Desfecho e produção: para um período, quais atendimentos fecharam e quem os conduziu.
    /// <c>result</c> = won (padrão), lost, open ou all. O período vale pela última mensagem do atendimento.
    /// </summary>
    private static async Task<IResult> OutcomesAsync(
        string? from, string? to, string? result, int? limit, HttpContext context, IRhCentral central, PontualDb db, AuditWriter audit, TimeProvider time, CancellationToken ct)
    {
        var caller = Caller(context);
        var (first, last) = Period(from, to, time);
        var which = (result ?? "won").Trim().ToLowerInvariant();
        if (which is not ("won" or "lost" or "open" or "all"))
        {
            throw ApiError.BadRequest("O parâmetro result aceita won, lost, open ou all.");
        }

        var outcomes = await central.OutcomesAsync(first, last, which, limit ?? 200, ct);
        if (outcomes.Production.Count > 0)
        {
            await audit.SaveAsync(db, caller.Audit("rh.outcomes.read", $"{caller.Name} leu o desfecho e a produção dos atendimentos por atendente pelo Agente RH"), cancellationToken: ct);
        }

        return Results.Ok(new
        {
            contract = RhCentral.Contract, from = first.ToString("yyyy-MM-dd"), to = last.ToString("yyyy-MM-dd"), result = which,
            total = outcomes.Total, checkedThrough = outcomes.CheckedThrough, note = RhCentral.EfficacyNote,
            items = outcomes.Items.Select(o => new
            {
                caseId = o.CaseId, attendantId = o.AttendantId, attendantName = o.AttendantName, day = o.Day.ToString("yyyy-MM-dd"),
                stage = o.Stage, effective = o.Effective, stageSeenAt = o.StageSeenAt,
            }),
            production = outcomes.Production.Select(p => new
            {
                attendantId = p.AttendantId, attendantName = p.AttendantName, services = p.Services, won = p.Won, lost = p.Lost, open = p.Open,
            }),
        });
    }

    private static async Task<IResult> CaseAsync(string id, HttpContext context, IRhCentral central, PontualDb db, AuditWriter audit, CancellationToken ct)
    {
        var admin = Caller(context);
        var found = await central.CaseAsync(Input.Truncated(id, 40), ct) ?? throw ApiError.NotFound("Caso não encontrado. As conversas do CRM ficam 30 dias na Central.");
        await audit.SaveAsync(db, admin.Audit("rh.case.read", $"{admin.Name} leu um caso de atendimento anônimo ({found.Id}) pelo Agente RH"), cancellationToken: ct);
        return Results.Ok(new { id = found.Id, lines = found.Lines, text = found.Text });
    }
}
