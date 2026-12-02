using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Pontual.Server.Data;
using Pontual.Server.Rh;

namespace Pontual.Server.Api;

/// <summary>As rotas do RH que chamam a IA (tarefa N6) e as da chave de API da Central de RH.</summary>
public static partial class RhEndpoints
{
    private const int MaxQuestion = 2000;
    private const int MaxAnswer = 6000;
    private const int MaxPersona = 4000;
    private const int MaxTurns = 80;
    private const int MaxTurn = 2000;
    private const int MaxPersonas = 10;

    private sealed record CheckBody(string? Question, string? Answer);

    private sealed record TurnBody(string? Role, string? Text);

    private sealed record ReactionBody(JsonElement? Persona, List<TurnBody>? Conversation);

    private sealed record PersonasBody(int? Count, int? Difficulty, List<string>? Avoid);

    private sealed record DistractorsBody(string? Statement, string? Correct, List<string>? Incorrect, string? Theme, int? Count);

    private const int MaxDistractors = 5;

    /// <summary>Alternativas incorretas para uma questão do banco: só sugestão; quem grava é a Central de RH, depois que o RH aprova.</summary>
    private static async Task<IResult> DistractorsAsync(HttpContext context, IRhAi ai, PontualDb db, AuditWriter audit, CancellationToken ct)
    {
        var caller = Caller(context);
        var body = await context.ReadBodyAsync<DistractorsBody>();
        var count = body.Count ?? 3;
        if (count is < 1 or > MaxDistractors)
        {
            throw ApiError.BadRequest($"Peça de 1 a {MaxDistractors} alternativas por chamada.");
        }

        var existing = body.Incorrect ?? [];
        if (existing.Count >= MaxAlternatives - 1)
        {
            throw ApiError.BadRequest($"A questão já tem o máximo de alternativas ({MaxAlternatives}, contando a correta).");
        }

        var result = await ai.DistractorsAsync(
            Required(body.Statement, MaxStatement, "statement"), Required(body.Correct, MaxAlternative, "correct"),
            [.. existing.Where(a => !string.IsNullOrWhiteSpace(a)).Select(a => Required(a, MaxAlternative, "incorrect"))],
            Input.Truncated(body.Theme, 100), count, ct);
        await audit.SaveAsync(db, caller.Audit("rh.ai.distractors", $"{caller.Name} pediu à IA {result.Alternatives.Count} alternativas incorretas para uma questão"), cancellationToken: ct);
        return Results.Ok(new { contract = RhCentral.Contract, alternatives = result.Alternatives, sources = result.Sources });
    }

    private sealed record KeyBody(string? Name);

    private static string Required(string? value, int max, string name)
    {
        var text = (value ?? "").Trim();
        return text.Length == 0 ? throw ApiError.BadRequest($"Informe {name}.")
            : text.Length > max ? throw ApiError.BadRequest($"O campo {name} aceita no máximo {max} caracteres.")
            : text;
    }

    /// <summary>Conhecimento operacional: a resposta da candidata sobre produto está certa? No quê erra?</summary>
    private static async Task<IResult> CheckAsync(HttpContext context, IRhAi ai, PontualDb db, AuditWriter audit, CancellationToken ct)
    {
        var caller = Caller(context);
        var body = await context.ReadBodyAsync<CheckBody>();
        var check = await ai.CheckAsync(Required(body.Question, MaxQuestion, "question"), Required(body.Answer, MaxAnswer, "answer"), ct);
        await audit.SaveAsync(db, caller.Audit("rh.ai.check", $"{caller.Name} pediu à IA para conferir uma resposta sobre produto"), cancellationToken: ct);
        return Results.Ok(new
        {
            contract = RhCentral.Contract, verdict = check.Verdict, errors = check.Errors, missing = check.Missing,
            explanation = check.Explanation, sources = check.Sources,
        });
    }

    /// <summary>Reação de cliente: a próxima fala do cliente simulado, dado o perfil e a conversa até aqui.</summary>
    private static async Task<IResult> ReactionAsync(HttpContext context, IRhAi ai, PontualDb db, AuditWriter audit, CancellationToken ct)
    {
        var caller = Caller(context);
        var body = await context.ReadBodyAsync<ReactionBody>();
        if (body.Persona is not { ValueKind: JsonValueKind.Object } persona)
        {
            throw ApiError.BadRequest("Informe persona: o perfil do cliente, como objeto.");
        }

        var personaJson = persona.GetRawText();
        if (personaJson.Length > MaxPersona)
        {
            throw ApiError.BadRequest($"O perfil do cliente aceita no máximo {MaxPersona} caracteres.");
        }

        var turns = body.Conversation ?? [];
        if (turns.Count > MaxTurns)
        {
            throw ApiError.BadRequest($"A conversa aceita no máximo {MaxTurns} falas.");
        }

        var conversation = turns.Select(t => new RhTurn(
            t.Role is RhAi.RoleClient or RhAi.RoleAttendant ? t.Role : throw ApiError.BadRequest("Cada fala precisa de role: client ou attendant."),
            Required(t.Text, MaxTurn, "text"))).ToList();

        var reaction = await ai.ReactAsync(personaJson, conversation, ct);
        await audit.SaveAsync(db, caller.Audit("rh.ai.reaction", $"{caller.Name} pediu à IA a fala de um cliente simulado"), cancellationToken: ct);
        return Results.Ok(new { contract = RhCentral.Contract, reply = reaction.Reply, state = reaction.State, ended = reaction.Ended });
    }

    /// <summary>Geração de personas: perfis sintéticos de cliente, feitos de padrões gerais e nunca de um cliente real.</summary>
    private static async Task<IResult> PersonasAsync(HttpContext context, IRhAi ai, PontualDb db, AuditWriter audit, CancellationToken ct)
    {
        var caller = Caller(context);
        var body = await context.ReadBodyAsync<PersonasBody>();
        var count = body.Count ?? 5;
        if (count is < 1 or > MaxPersonas)
        {
            throw ApiError.BadRequest($"Peça de 1 a {MaxPersonas} personas por chamada.");
        }

        if (body.Difficulty is < 1 or > 3)
        {
            throw ApiError.BadRequest("A dificuldade vai de 1 a 3.");
        }

        var avoid = (body.Avoid ?? []).Where(a => !string.IsNullOrWhiteSpace(a)).Take(60).Select(a => Input.Truncated(a, 300)).ToList();
        var personas = await ai.PersonasAsync(count, body.Difficulty, avoid, ct);
        await audit.SaveAsync(db, caller.Audit("rh.ai.personas", $"{caller.Name} pediu à IA {personas.Count} personas sintéticas de cliente"), cancellationToken: ct);
        return Results.Ok(new
        {
            contract = RhCentral.Contract, synthetic = true,
            personas = personas.Select(p => new
            {
                ageRange = p.AgeRange, benefitType = p.BenefitType, marginSituation = p.MarginSituation, product = p.Product,
                temperament = p.Temperament, typicalObjection = p.TypicalObjection, difficulty = p.Difficulty,
            }),
        });
    }

    private static object KeyView(RhApiKey key) => new
    {
        id = key.Id, name = key.Name, prefix = key.Prefix, createdAt = key.CreatedAt, createdBy = key.CreatedBy,
        lastUsedAt = key.LastUsedAt, revokedAt = key.RevokedAt, active = key.RevokedAt is null,
    };

    private static async Task<IResult> KeysAsync(HttpContext context, PontualDb db, CancellationToken ct)
    {
        Demand(context);
        var keys = await db.RhApiKeys.AsNoTracking().OrderByDescending(k => k.CreatedAt).ToListAsync(ct);
        return Results.Ok(keys.Select(KeyView));
    }

    /// <summary>Cria a chave e a mostra esta única vez; depois só existe o resumo dela.</summary>
    private static async Task<IResult> CreateKeyAsync(HttpContext context, PontualDb db, AuditWriter audit, TimeProvider time, CancellationToken ct)
    {
        var admin = Demand(context);
        var body = await context.ReadBodyAsync<KeyBody>();
        var name = Input.Truncated(Required(body.Name, 60, "name"), 60);
        var (key, token) = RhKeys.Create(name, admin, time.GetUtcNow().UtcDateTime);
        db.RhApiKeys.Add(key);
        await audit.SaveAsync(db, AuditInfo.By(admin, "rh.key.create", $"{admin.Name} criou a chave de API \"{name}\" para a Central de RH"), cancellationToken: ct);
        return Results.Ok(new { key = token, info = KeyView(key) });
    }

    private static async Task<IResult> RevokeKeyAsync(Guid id, HttpContext context, PontualDb db, AuditWriter audit, TimeProvider time, CancellationToken ct)
    {
        var admin = Demand(context);
        var key = await db.RhApiKeys.FirstOrDefaultAsync(k => k.Id == id, ct) ?? throw ApiError.NotFound("Chave não encontrada.");
        if (key.RevokedAt is null)
        {
            key.RevokedAt = time.GetUtcNow().UtcDateTime;
            await audit.SaveAsync(db, AuditInfo.By(admin, "rh.key.revoke", $"{admin.Name} revogou a chave de API \"{key.Name}\" da Central de RH"), cancellationToken: ct);
        }

        return Results.NoContent();
    }
}
