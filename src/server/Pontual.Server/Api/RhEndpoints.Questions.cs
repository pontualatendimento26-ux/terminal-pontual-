using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Pontual.Server.Data;
using Pontual.Server.Rh;

namespace Pontual.Server.Api;

/// <summary>
/// O banco de questões do Agente RH. É a única escrita que a chave da Central de RH faz na Central Neural, e ela
/// cai numa tabela à parte (<see cref="RhQuestion"/>): não entra na base de conhecimento, não vai para a assistente
/// das atendentes nem para o cliente simulado, e a análise não lê. As questões têm gabarito.
/// </summary>
public static partial class RhEndpoints
{
    private const int MaxStatement = 4000;
    private const int MaxAlternatives = 10;
    private const int MaxAlternative = 1000;

    private sealed record AlternativeBody(string? Id, string? Text);

    private sealed record QuestionBody(string? Competence, string? Type, string? Statement, List<AlternativeBody>? Alternatives, string? Answer, double? Weight, bool? Active);

    private sealed record ToggleBody(bool? Active, string? Reason);

    private sealed record Alternative(string Id, string Text);

    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static object QuestionView(RhQuestion q) => new
    {
        id = q.Id, competence = q.Competence, type = q.Kind, statement = q.Statement,
        alternatives = q.AlternativesJson.Length > 0 ? JsonSerializer.Deserialize<List<Alternative>>(q.AlternativesJson, Web)!.Select(a => new { id = a.Id, text = a.Text }) : [],
        answer = q.Answer, weight = q.Weight, active = q.Active, inactiveReason = q.InactiveReason,
        createdAt = q.CreatedAt, updatedAt = q.UpdatedAt, updatedBy = q.UpdatedBy,
    };

    /// <summary>As questões que a Central Neural tem. <c>active=true|false</c> filtra.</summary>
    private static async Task<IResult> QuestionsAsync(bool? active, HttpContext context, PontualDb db, CancellationToken ct)
    {
        Caller(context);
        var questions = await db.RhQuestions.AsNoTracking().Where(q => active == null || q.Active == active).OrderBy(q => q.Competence).ThenBy(q => q.CreatedAt).ToListAsync(ct);
        return Results.Ok(new { contract = RhCentral.Contract, total = questions.Count, questions = questions.Select(QuestionView) });
    }

    /// <summary>
    /// Cria a questão ou troca o conteúdo dela. O id é o da Central de RH: mandar a mesma questão de novo não duplica.
    /// Sem <c>active</c> no corpo, a questão nova nasce ativa e a existente mantém o estado.
    /// </summary>
    private static async Task<IResult> SaveQuestionAsync(Guid id, HttpContext context, PontualDb db, AuditWriter audit, TimeProvider time, CancellationToken ct)
    {
        var caller = Caller(context);
        var body = await context.ReadBodyAsync<QuestionBody>();
        var statement = Required(body.Statement, MaxStatement, "statement");
        var competence = Required(body.Competence, 80, "competence");
        var kind = body.Type is RhQuestionKind.MultipleChoice or RhQuestionKind.Written
            ? body.Type : throw ApiError.BadRequest("O campo type aceita multiple_choice ou written.");
        if (body.Weight is <= 0 or > 100)
        {
            throw ApiError.BadRequest("O peso da questão vai de mais que 0 até 100.");
        }

        var alternatives = new List<Alternative>();
        var answer = "";
        if (kind == RhQuestionKind.MultipleChoice)
        {
            alternatives = [.. (body.Alternatives ?? []).Select(a => new Alternative(Required(a.Id, 20, "alternatives.id"), Required(a.Text, MaxAlternative, "alternatives.text")))];
            if (alternatives.Count is < 2 or > MaxAlternatives || alternatives.Select(a => a.Id).Distinct(StringComparer.Ordinal).Count() != alternatives.Count)
            {
                throw ApiError.BadRequest($"A múltipla escolha precisa de 2 a {MaxAlternatives} alternativas, cada uma com um id diferente.");
            }

            answer = Required(body.Answer, 20, "answer");
            if (alternatives.All(a => a.Id != answer))
            {
                throw ApiError.BadRequest("O gabarito (answer) precisa ser o id de uma das alternativas.");
            }
        }
        else if (body.Alternatives is { Count: > 0 } || !string.IsNullOrWhiteSpace(body.Answer))
        {
            throw ApiError.BadRequest("Questão escrita não tem alternativas nem gabarito.");
        }

        var now = time.GetUtcNow().UtcDateTime;
        var question = await db.RhQuestions.FirstOrDefaultAsync(q => q.Id == id, ct);
        var created = question is null;
        if (question is null)
        {
            db.RhQuestions.Add(question = new RhQuestion { Id = id, CreatedAt = now });
        }

        question.Competence = competence;
        question.Kind = kind;
        question.Statement = statement;
        question.AlternativesJson = alternatives.Count > 0 ? JsonSerializer.Serialize(alternatives, Web) : "";
        question.Answer = answer;
        question.Weight = body.Weight ?? (created ? 1 : question.Weight);
        if (body.Active is { } active)
        {
            question.Active = active;
            question.InactiveReason = active ? "" : question.InactiveReason;
        }

        question.UpdatedAt = now;
        question.UpdatedBy = caller.Name;
        await audit.SaveAsync(db, caller.Audit(created ? "rh.question.create" : "rh.question.update",
            $"{caller.Name} {(created ? "criou" : "alterou")} uma questão do Agente RH ({competence})"), cancellationToken: ct);
        return Results.Ok(QuestionView(question));
    }

    /// <summary>Inativa (com o motivo, se houver) ou reativa. A questão nunca é apagada.</summary>
    private static async Task<IResult> ToggleQuestionAsync(Guid id, HttpContext context, PontualDb db, AuditWriter audit, TimeProvider time, CancellationToken ct)
    {
        var caller = Caller(context);
        var body = await context.ReadBodyAsync<ToggleBody>();
        var active = body.Active ?? throw ApiError.BadRequest("Informe active: true para reativar, false para inativar.");
        var question = await db.RhQuestions.FirstOrDefaultAsync(q => q.Id == id, ct) ?? throw ApiError.NotFound("Questão não encontrada na Central Neural.");
        if (question.Active != active)
        {
            question.Active = active;
            question.InactiveReason = active ? "" : Input.Truncated(body.Reason, 500);
            question.UpdatedAt = time.GetUtcNow().UtcDateTime;
            question.UpdatedBy = caller.Name;
            await audit.SaveAsync(db, caller.Audit(active ? "rh.question.reactivate" : "rh.question.deactivate",
                $"{caller.Name} {(active ? "reativou" : "inativou")} uma questão do Agente RH ({question.Competence})"), cancellationToken: ct);
        }

        return Results.Ok(QuestionView(question));
    }
}
