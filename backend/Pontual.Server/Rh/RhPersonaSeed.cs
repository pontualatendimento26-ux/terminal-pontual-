using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Pontual.Server.Api;
using Pontual.Server.Data;

namespace Pontual.Server.Rh;

/// <summary>
/// A geração das personas de cliente da simulação (P11): perfis SINTÉTICOS feitos pela IA a partir de padrões gerais
/// (assuntos dos atendimentos e títulos da base), nunca de um cliente real. Nascem propostas: só entram em sorteio
/// depois que a operação aprova na Central de RH (E7). Ficam em <see cref="PontualDb.RhPersonas"/> com códigos PC-01,
/// PC-02…, e a Central de RH as lê em <c>GET /api/v1/rh/personas?status=proposed</c>.
/// </summary>
public static class RhPersonaSeed
{
    /// <summary>Distribuição combinada: 15 fáceis, 20 médias e 15 difíceis.</summary>
    public static readonly IReadOnlyDictionary<int, int> Default = new Dictionary<int, int> { [1] = 15, [2] = 20, [3] = 15 };

    private const int PerCall = 10;

    private static readonly string[] Level = ["", "fácil", "média", "difícil"];

    /// <summary>Quantas faltam em cada faixa para chegar à distribuição (as rejeitadas não contam).</summary>
    public static async Task<Dictionary<int, int>> MissingAsync(PontualDb db, IReadOnlyDictionary<int, int> target, CancellationToken ct)
    {
        var have = await db.RhPersonas.AsNoTracking()
            .Where(p => p.Status != RhClientPersonaStatus.Rejected && p.Difficulty != null)
            .GroupBy(p => p.Difficulty!.Value).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        return target.ToDictionary(t => t.Key, t => Math.Max(0, t.Value - (have.FirstOrDefault(h => h.Key == t.Key)?.Count ?? 0)));
    }

    public static string Text(RhPersona p) =>
        $"Cliente de {p.AgeRange}, {p.BenefitType}. Margem: {p.MarginSituation}. Procura: {p.Product}. Jeito de conversar: {p.Temperament}. "
        + $"Objeção típica: {p.TypicalObjection.TrimEnd('.')}. Dificuldade {Level[Math.Clamp(p.Difficulty, 1, 3)]} para a atendente conduzir.";

    private static string Summary(RhClientPersona p) => $"{p.Temperament} · {p.Scenario} · {p.TypicalObjection}";

    /// <summary>Gera as que faltam, faixa por faixa, gravando a cada chamada (o que já saiu fica mesmo se a próxima falhar).</summary>
    public static async Task<int> RunAsync(PontualDb db, IRhAi ai, IReadOnlyDictionary<int, int> target, string by, TimeProvider time, Action<string> progress, CancellationToken ct)
    {
        var missing = await MissingAsync(db, target, ct);
        var total = missing.Values.Sum();
        if (total == 0)
        {
            progress("Nada a gerar: a distribuição já está completa.");
            return 0;
        }

        var existing = await db.RhPersonas.AsNoTracking().ToListAsync(ct);
        var avoid = existing.Select(Summary).ToList();
        var next = existing.Select(p => p.Code.StartsWith("PC-", StringComparison.Ordinal) && int.TryParse(p.Code[3..], out var n) ? n : 0).DefaultIfEmpty(0).Max() + 1;
        var made = 0;
        foreach (var (difficulty, count) in missing.OrderBy(m => m.Key))
        {
            var left = count;
            var tries = 0;
            while (left > 0 && tries++ < count)
            {
                progress($"Gerando personas: {made} de {total} (faixa {Level[difficulty]})…");
                var batch = await ai.PersonasAsync(Math.Min(PerCall, left), difficulty, [.. avoid.TakeLast(60)], ct);
                var now = time.GetUtcNow().UtcDateTime;
                foreach (var p in batch.Take(left))
                {
                    var persona = new RhClientPersona
                    {
                        Id = Guid.NewGuid(), Code = $"PC-{next++:00}", Scenario = $"{p.Temperament} · {p.Product}",
                        ProfileJson = JsonSerializer.Serialize(new { faixa_etaria = p.AgeRange, tipo_beneficio = p.BenefitType, situacao_margem = p.MarginSituation, produto = p.Product }),
                        Temperament = p.Temperament, TypicalObjection = p.TypicalObjection, Text = Text(p), Difficulty = difficulty,
                        Status = RhClientPersonaStatus.Proposed, CreatedAt = now, UpdatedAt = now, UpdatedBy = by,
                    };
                    db.RhPersonas.Add(persona);
                    avoid.Add(Summary(persona));
                    left--;
                    made++;
                }

                await db.SaveChangesAsync(ct);
            }
        }

        progress(string.Create(CultureInfo.InvariantCulture, $"{made} personas geradas, todas propostas: aguardam a aprovação da operação na Central de RH."));
        return made;
    }

    /// <summary>A distribuição pedida, ou a padrão; cada faixa de 0 a 50, no máximo 100 ao todo.</summary>
    public static IReadOnlyDictionary<int, int> Distribution(int? easy, int? medium, int? hard)
    {
        if (easy is null && medium is null && hard is null)
        {
            return Default;
        }

        var d = new Dictionary<int, int> { [1] = easy ?? 0, [2] = medium ?? 0, [3] = hard ?? 0 };
        return d.Values.Any(v => v is < 0 or > 50) || d.Values.Sum() is 0 or > 100
            ? throw ApiError.BadRequest("Cada faixa vai de 0 a 50 personas, e a soma de 1 a 100.")
            : d;
    }
}
