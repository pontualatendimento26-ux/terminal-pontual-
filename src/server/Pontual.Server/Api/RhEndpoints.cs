using Pontual.Domain.Authorization;
using Pontual.Server.Data;
using Pontual.Server.Rh;

namespace Pontual.Server.Api;

/// <summary>
/// As rotas do Agente RH (<c>/api/v1/rh/...</c>): a porta por onde ele lê a Central Neural (ver <see cref="IRhCentral"/>).
/// Só o superadministrador entra (decisão do dono). Tudo aqui é leitura; os casos de atendimento saem sempre anônimos.
/// </summary>
public static class RhEndpoints
{
    private static readonly Permission Access = Permission.ConfigEdit;

    public static void Map(RouteGroupBuilder api)
    {
        api.MapGet("/rh", StatusAsync).Panel(Access);
        api.MapGet("/rh/strengths", StrengthsAsync).Panel(Access);
        api.MapGet("/rh/knowledge", SearchAsync).Panel(Access);
        api.MapGet("/rh/knowledge/{id:guid}", KnowledgeAsync).Panel(Access);
        api.MapGet("/rh/cases", CasesAsync).Panel(Access);
        api.MapGet("/rh/cases/{id}", CaseAsync).Panel(Access);
        api.MapGet("/rh/attendants", AttendantsAsync).Panel(Access);
        api.MapGet("/rh/attendants/{id}/behavior", BehaviorAsync).Panel(Access);
        api.MapGet("/rh/attendants/{id}/services", ServicesAsync).Panel(Access);
    }

    /// <summary>O Agente RH (e a atendente ideal, que é dele) é só do superadministrador.</summary>
    public static Admin Demand(HttpContext context)
    {
        var admin = context.Admin();
        return admin.Role == Role.SuperAdmin ? admin : throw ApiError.Forbidden("O Agente RH é só para o superadministrador.");
    }

    private static async Task<IResult> StatusAsync(HttpContext context, IRhCentral central, CancellationToken ct)
    {
        Demand(context);
        var status = await central.StatusAsync(ct);
        return Results.Ok(new { attendants = status.Attendants, strengths = status.Strengths, knowledge = status.Knowledge, cases = status.Cases });
    }

    private static async Task<IResult> StrengthsAsync(HttpContext context, IRhCentral central, PontualDb db, AuditWriter audit, CancellationToken ct)
    {
        var admin = Demand(context);
        var strengths = await central.StrengthsAsync(ct);
        if (strengths.Count > 0)
        {
            await audit.SaveAsync(db, AuditInfo.By(admin, "rh.strengths.read", $"{admin.Name} leu os pontos fortes das atendentes pelo Agente RH"), cancellationToken: ct);
        }

        return Results.Ok(strengths.Select(s => new { name = s.Name, strengths = s.Strengths, profile = s.Profile, updatedAt = s.UpdatedAt }));
    }

    private static async Task<IResult> SearchAsync(string? q, int? max, HttpContext context, IRhCentral central, CancellationToken ct)
    {
        Demand(context);
        var hits = await central.SearchKnowledgeAsync(Input.Truncated(q, 200), max ?? 20, ct);
        return Results.Ok(hits.Select(h => new { id = h.Id, kind = h.Kind, title = h.Title, bank = h.Bank, part = h.Part, parts = h.Parts, snippet = h.Snippet }));
    }

    private static async Task<IResult> KnowledgeAsync(Guid id, HttpContext context, IRhCentral central, CancellationToken ct)
    {
        Demand(context);
        var item = await central.KnowledgeAsync(id, ct) ?? throw ApiError.NotFound("Conhecimento não encontrado, desativado ou reservado às atendentes.");
        return Results.Ok(new { id = item.Id, kind = item.Kind, title = item.Title, bank = item.Bank, content = item.Content });
    }

    private static async Task<IResult> CasesAsync(int? limit, HttpContext context, IRhCentral central, CancellationToken ct)
    {
        Demand(context);
        var cases = await central.CasesAsync(limit ?? 30, ct);
        return Results.Ok(cases.Select(c => new { id = c.Id, lines = c.Lines, clientLines = c.ClientLines, attendantLines = c.AttendantLines, days = c.Days }));
    }

    private static async Task<IResult> AttendantsAsync(HttpContext context, IRhCentral central, CancellationToken ct)
    {
        Demand(context);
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
        var admin = Demand(context);
        var (first, last) = Period(from, to, time);
        var readings = await central.BehaviorAsync(Input.Truncated(id, 40), first, last, ct) ?? throw ApiError.NotFound("Atendente não encontrada.");
        if (readings.Count > 0)
        {
            await audit.SaveAsync(db, AuditInfo.By(admin, "rh.behavior.read", $"{admin.Name} leu a leitura de comportamento de uma atendente ({id}) pelo Agente RH"), cancellationToken: ct);
        }

        return Results.Ok(new
        {
            from = first.ToString("yyyy-MM-dd"), to = last.ToString("yyyy-MM-dd"),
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
        Demand(context);
        var (first, last) = Period(from, to, time);
        var services = await central.ServicesAsync(Input.Truncated(id, 40), first, last, limit ?? 100, ct) ?? throw ApiError.NotFound("Atendente não encontrada.");
        return Results.Ok(new
        {
            from = first.ToString("yyyy-MM-dd"), to = last.ToString("yyyy-MM-dd"), total = services.Total,
            efficacyAvailable = services.EfficacyAvailable, efficacyNote = services.EfficacyNote,
            items = services.Items.Select(s => new
            {
                caseId = s.CaseId, day = s.Day.ToString("yyyy-MM-dd"), lines = s.Lines, clientLines = s.ClientLines,
                attendantLines = s.AttendantLines, effective = s.Effective,
            }),
        });
    }

    private static async Task<IResult> CaseAsync(string id, HttpContext context, IRhCentral central, PontualDb db, AuditWriter audit, CancellationToken ct)
    {
        var admin = Demand(context);
        var found = await central.CaseAsync(Input.Truncated(id, 40), ct) ?? throw ApiError.NotFound("Caso não encontrado. As conversas do CRM ficam 30 dias na Central.");
        await audit.SaveAsync(db, AuditInfo.By(admin, "rh.case.read", $"{admin.Name} leu um caso de atendimento anônimo ({found.Id}) pelo Agente RH"), cancellationToken: ct);
        return Results.Ok(new { id = found.Id, lines = found.Lines, text = found.Text });
    }
}
