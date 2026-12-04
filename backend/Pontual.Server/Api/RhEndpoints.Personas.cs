using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Pontual.Server.Data;
using Pontual.Server.Rh;

namespace Pontual.Server.Api;

/// <summary>
/// As personas de cliente do Agente RH. A Central de RH gera (com <c>/rh/personas/generate</c>), aprova ou rejeita e
/// manda para cá; a Central Neural guarda e mostra no mapa, pendendo da atendente ideal. Mesmo molde do banco de
/// questões: tabela à parte (<see cref="RhClientPersona"/>), fora da base de conhecimento, da assistente das atendentes e da
/// análise. As personas são sintéticas: nenhuma é um cliente real. Nunca são apagadas.
/// </summary>
public static partial class RhEndpoints
{
    private const int MaxPersonaText = 4000;

    private sealed record PersonaBody(
        string? Code, string? Scenario, JsonElement? Profile, string? Temperament, string? TypicalObjection, string? Text,
        int? Difficulty, string? Status, string? DecidedBy, string? Reason);

    private sealed record DecisionBody(string? Status, string? DecidedBy, string? Reason);

    private static readonly Dictionary<string, string> PersonaStatusName = new()
    {
        [RhClientPersonaStatus.Proposed] = "voltou para proposta", [RhClientPersonaStatus.Approved] = "aprovou", [RhClientPersonaStatus.Rejected] = "rejeitou",
    };

    private static object PersonaView(RhClientPersona p) => new
    {
        id = p.Id, code = p.Code, scenario = p.Scenario, profile = JsonSerializer.Deserialize<JsonElement>(p.ProfileJson),
        temperament = p.Temperament, typicalObjection = p.TypicalObjection, text = p.Text, difficulty = p.Difficulty,
        status = p.Status, decidedBy = p.DecidedBy, decidedAt = p.DecidedAt, reason = p.DecisionReason, synthetic = true,
        createdAt = p.CreatedAt, updatedAt = p.UpdatedAt, updatedBy = p.UpdatedBy,
    };

    private static string Status(string? value) =>
        RhClientPersonaStatus.All.Contains(value) ? value! : throw ApiError.BadRequest("O campo status aceita proposed, approved ou rejected.");

    /// <summary>As personas que a Central Neural tem. <c>status=proposed|approved|rejected</c> filtra.</summary>
    private static async Task<IResult> PersonasListAsync(string? status, HttpContext context, PontualDb db, CancellationToken ct)
    {
        Caller(context);
        if (status is not null)
        {
            Status(status);
        }

        var personas = await db.RhPersonas.AsNoTracking().Where(p => status == null || p.Status == status).OrderBy(p => p.Code).ToListAsync(ct);
        return Results.Ok(new { contract = RhCentral.Contract, total = personas.Count, personas = personas.Select(PersonaView) });
    }

    /// <summary>
    /// Cria a persona ou troca o conteúdo dela; o id é o da Central de RH, então mandar de novo não duplica.
    /// Pode já vir com <c>status</c> (para enviar uma que já foi decidida lá). Sem <c>status</c>: a nova nasce proposta,
    /// e a existente mantém a decisão só se o conteúdo não mudou. Conteúdo novo numa persona decidida a devolve para
    /// proposta, porque a aprovação valia para o texto antigo.
    /// </summary>
    private static async Task<IResult> SavePersonaAsync(Guid id, HttpContext context, PontualDb db, AuditWriter audit, TimeProvider time, CancellationToken ct)
    {
        var caller = Caller(context);
        var body = await context.ReadBodyAsync<PersonaBody>();
        var code = Required(body.Code, 40, "code");
        var profile = body.Profile is null or { ValueKind: JsonValueKind.Null } ? "{}"
            : body.Profile is { ValueKind: JsonValueKind.Object } p ? p.GetRawText()
            : throw ApiError.BadRequest("O campo profile precisa ser um objeto.");
        if (profile.Length > MaxPersonaText)
        {
            throw ApiError.BadRequest($"O perfil da persona aceita no máximo {MaxPersonaText} caracteres.");
        }

        if (body.Difficulty is < 1 or > 3)
        {
            throw ApiError.BadRequest("A dificuldade vai de 1 a 3.");
        }

        var scenario = Input.Truncated(body.Scenario, 1000);
        var temperament = Input.Truncated(body.Temperament, 300);
        var objection = Input.Truncated(body.TypicalObjection, 1000);
        var text = (body.Text ?? "").Trim();
        if (text.Length > MaxPersonaText)
        {
            throw ApiError.BadRequest($"O campo text aceita no máximo {MaxPersonaText} caracteres.");
        }

        if (text.Length == 0 && scenario.Length == 0 && profile == "{}")
        {
            throw ApiError.BadRequest("Informe ao menos text, scenario ou profile.");
        }

        var status = body.Status is null ? null : Status(body.Status);
        if (await db.RhPersonas.AnyAsync(x => x.Code == code && x.Id != id, ct))
        {
            throw new ApiError(StatusCodes.Status409Conflict, $"Já existe outra persona com o código {code}.");
        }

        var now = time.GetUtcNow().UtcDateTime;
        var persona = await db.RhPersonas.FirstOrDefaultAsync(x => x.Id == id, ct);
        var created = persona is null;
        if (persona is null)
        {
            db.RhPersonas.Add(persona = new RhClientPersona { Id = id, CreatedAt = now });
        }

        var changed = created || persona.Code != code || persona.Scenario != scenario || persona.ProfileJson != profile || persona.Temperament != temperament
            || persona.TypicalObjection != objection || persona.Text != text || persona.Difficulty != body.Difficulty;
        persona.Code = code;
        persona.Scenario = scenario;
        persona.ProfileJson = profile;
        persona.Temperament = temperament;
        persona.TypicalObjection = objection;
        persona.Text = text;
        persona.Difficulty = body.Difficulty;
        if (status is not null)
        {
            Decide(persona, status, body.DecidedBy, body.Reason, caller, now);
        }
        else if (changed && persona.Status != RhClientPersonaStatus.Proposed)
        {
            Decide(persona, RhClientPersonaStatus.Proposed, null, "O conteúdo mudou depois da decisão.", caller, now);
        }

        persona.UpdatedAt = now;
        persona.UpdatedBy = caller.Name;
        await audit.SaveAsync(db, caller.Audit(created ? "rh.persona.create" : "rh.persona.update",
            $"{caller.Name} {(created ? "enviou" : "alterou")} a persona de cliente {code} do Agente RH ({persona.Status})"), cancellationToken: ct);
        return Results.Ok(PersonaView(persona));
    }

    /// <summary>Aprova, rejeita (com o motivo, se houver) ou devolve para proposta. A persona nunca é apagada.</summary>
    private static async Task<IResult> DecidePersonaAsync(Guid id, HttpContext context, PontualDb db, AuditWriter audit, TimeProvider time, CancellationToken ct)
    {
        var caller = Caller(context);
        var body = await context.ReadBodyAsync<DecisionBody>();
        var status = Status(body.Status ?? throw ApiError.BadRequest("Informe status: approved, rejected ou proposed."));
        var persona = await db.RhPersonas.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw ApiError.NotFound("Persona não encontrada na Central Neural.");
        if (persona.Status != status)
        {
            var now = time.GetUtcNow().UtcDateTime;
            Decide(persona, status, body.DecidedBy, body.Reason, caller, now);
            persona.UpdatedAt = now;
            persona.UpdatedBy = caller.Name;
            await audit.SaveAsync(db, caller.Audit($"rh.persona.{status}",
                $"{caller.Name} {PersonaStatusName[status]} a persona de cliente {persona.Code} do Agente RH"), cancellationToken: ct);
        }

        return Results.Ok(PersonaView(persona));
    }

    private static void Decide(RhClientPersona persona, string status, string? decidedBy, string? reason, RhCaller caller, DateTime now)
    {
        // A mesma regra do schema rh (personas_cliente_check): só se aprova persona com a faixa de dificuldade.
        if (status == RhClientPersonaStatus.Approved && persona.Difficulty is null)
        {
            throw ApiError.BadRequest("Para aprovar, a persona precisa da dificuldade (1 a 3).");
        }

        persona.Status = status;
        var proposed = status == RhClientPersonaStatus.Proposed;
        persona.DecidedBy = proposed ? "" : Input.Truncated(decidedBy, 120) is { Length: > 0 } who ? who : caller.Name;
        persona.DecidedAt = proposed ? null : now;
        persona.DecisionReason = Input.Truncated(reason, 500);
    }
}
