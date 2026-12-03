using Microsoft.EntityFrameworkCore;
using Pontual.Domain.Authorization;
using Pontual.Server.Assistant;
using Pontual.Server.Data;

namespace Pontual.Server.Api;

/// <summary>
/// Os exemplos reais de comunicação na Central Neural (ramo Manual de comunicação): quantos há, a busca por
/// semelhança para testar o que a IA receberia, e marcar um exemplo como bom ou tirá-lo. Só admin e superadmin.
/// </summary>
public static class NeuralExamplesEndpoints
{
    private const int MaxQuery = 2000;

    private sealed record RateBody(int? Rating);

    public static void Map(RouteGroupBuilder api)
    {
        api.MapGet("/neural/examples", SummaryAsync).Panel(Permission.ConfigEdit);
        api.MapGet("/neural/examples/search", SearchAsync).Panel(Permission.ConfigEdit);
        api.MapPut("/neural/examples/{id:long}", RateAsync).Panel(Permission.ConfigEdit);
    }

    /// <summary>Os números do ramo: quantos exemplos, quantos já com vetor, bons e tirados, e se a busca é por sentido.</summary>
    public static async Task<object> CountsAsync(PontualDb db, CancellationToken ct)
    {
        var groups = await db.CommunicationExamples.AsNoTracking()
            .GroupBy(x => new { x.Rating, Ready = x.VectorModel == TextEmbedder.ModelName })
            .Select(g => new { g.Key.Rating, g.Key.Ready, Count = g.Count() }).ToListAsync(ct);
        var attendants = await db.CommunicationExamples.AsNoTracking().Where(x => x.Rating != CommunicationExamples.Removed)
            .GroupBy(x => x.Attendant).Select(g => new { name = g.Key, count = g.Count() }).OrderByDescending(g => g.count).ToListAsync(ct);
        return new
        {
            total = groups.Where(g => g.Rating != CommunicationExamples.Removed).Sum(g => g.Count),
            ready = groups.Where(g => g.Rating != CommunicationExamples.Removed && g.Ready).Sum(g => g.Count),
            good = groups.Where(g => g.Rating == CommunicationExamples.Good).Sum(g => g.Count),
            removed = groups.Where(g => g.Rating == CommunicationExamples.Removed).Sum(g => g.Count),
            semantic = TextEmbedder.Shared is not null,
            problem = TextEmbedder.Problem,
            attendants,
        };
    }

    private static async Task<IResult> SummaryAsync(PontualDb db, CancellationToken ct) => Results.Ok(await CountsAsync(db, ct));

    private static async Task<IResult> SearchAsync(string? q, string? attendant, PontualDb db, CancellationToken ct)
    {
        var query = (q ?? "").Trim();
        if (query.Length == 0)
        {
            throw ApiError.BadRequest("Escreva a mensagem do cliente para procurar exemplos parecidos.");
        }

        if (query.Length > MaxQuery)
        {
            query = query[^MaxQuery..];
        }

        var (hits, semantic) = await CommunicationExamples.SearchAsync(db, query, (attendant ?? "").Trim(), 8, 0, ct);
        return Results.Ok(new
        {
            semantic,
            minimum = CommunicationExamples.MinSimilarity,
            hits = hits.Select(h => new
            {
                id = h.Example.Id,
                attendant = h.Example.Attendant,
                contact = h.Example.Contact,
                at = h.Example.At,
                won = h.Won,
                sameAttendant = h.SameAttendant,
                similarity = Math.Round(h.Similarity, 3),
                rating = h.Example.Rating,
                note = h.Example.Note,
                ratedBy = h.Example.RatedBy,
                context = h.Example.Context,
                client = h.Example.ClientText,
                reply = h.Example.ReplyText,
            }),
        });
    }

    private static async Task<IResult> RateAsync(long id, HttpContext context, PontualDb db, CancellationToken ct)
    {
        var admin = context.Admin();
        var body = await context.ReadBodyAsync<RateBody>();
        var rating = body.Rating ?? 0;
        if (rating is not (CommunicationExamples.Good or CommunicationExamples.Neutral or CommunicationExamples.Removed))
        {
            throw ApiError.BadRequest("Avaliação inválida.");
        }

        var item = await db.CommunicationExamples.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw ApiError.NotFound("Exemplo não encontrado.");
        item.Rating = rating;
        item.RatedBy = admin.Name;
        item.Note = rating switch
        {
            CommunicationExamples.Good => $"Marcado como bom por {admin.Name}.",
            CommunicationExamples.Removed => $"Tirado dos exemplos por {admin.Name}.",
            _ => "",
        };
        await db.SaveChangesAsync(ct);
        CommunicationExamples.Invalidate();
        return Results.Ok(new { id, rating });
    }
}
