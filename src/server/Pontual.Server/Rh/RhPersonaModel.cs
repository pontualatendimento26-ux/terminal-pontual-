using System.Text.Json;
using System.Text.Json.Serialization;
using Pontual.Server.Data;

namespace Pontual.Server.Rh;

/// <summary>Um trecho que sustenta uma competência: a fala da ATENDENTE, já anônima, e se o atendimento fechou.</summary>
public sealed record RhEvidence(string Case, string Excerpt, string Outcome);

/// <summary>Em quantos atendimentos lidos o comportamento apareceu, separando os que fecharam dos que se perderam.</summary>
public sealed record RhCompetenceStats(int WonSeen, int WonRead, int LostSeen, int LostRead, double WonRate, double LostRate, double Difference);

/// <summary>Uma competência da persona: o comportamento observável, o peso (a soma da versão é 100) e o que se vê em cada nota.</summary>
public sealed record RhCompetence(
    string Code, string Name, string Description, double Weight, IReadOnlyDictionary<string, string> Anchors,
    IReadOnlyList<RhEvidence> Evidence, RhCompetenceStats? Stats);

/// <summary>Uma divergência (o manual pede e não aparece) ou uma candidata nova (aparece e o manual não cita).</summary>
public sealed record RhFinding(string Code, string Name, string Description, string Reason, RhCompetenceStats? Stats, IReadOnlyList<RhEvidence> Evidence);

/// <summary>O que mudou de uma versão para outra.</summary>
public sealed record RhPersonaDiff(
    int? From, IReadOnlyList<string> Entered, IReadOnlyList<string> Left, IReadOnlyList<RhWeightChange> Weights, IReadOnlyList<string> AnchorsChanged);

public sealed record RhWeightChange(string Code, double From, double To);

/// <summary>As regras do motor; a Central de RH pode mandar outras no pedido (elas ficam em <c>rh.configuracoes</c> lá).</summary>
public sealed record RhPersonaRules(double CompetenceRate = 50, double NewRate = 30, int MinPerGroup = 30, int PerGroup = 30, double MinWeight = 5);

/// <summary>Ler e escrever as colunas JSON de <see cref="RhPersonaVersion"/>.</summary>
public static class RhPersonaJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { DefaultIgnoreCondition = JsonIgnoreCondition.Never };

    public static string Write<T>(T value) => JsonSerializer.Serialize(value, Options);

    public static T Read<T>(string json, T fallback)
    {
        try
        {
            return string.IsNullOrWhiteSpace(json) ? fallback : JsonSerializer.Deserialize<T>(json, Options) ?? fallback;
        }
        catch (JsonException)
        {
            return fallback;
        }
    }

    public static List<RhCompetence> Competences(RhPersonaVersion version) => Read<List<RhCompetence>>(version.CompetencesJson, []);

    /// <summary>A diferença entre duas listas de competências: entrou, saiu, peso mudou, âncora mudou.</summary>
    public static RhPersonaDiff Diff(int? from, IReadOnlyList<RhCompetence> before, IReadOnlyList<RhCompetence> after)
    {
        var old = before.ToDictionary(c => c.Code, StringComparer.Ordinal);
        var now = after.ToDictionary(c => c.Code, StringComparer.Ordinal);
        return new RhPersonaDiff(
            from,
            [.. after.Where(c => !old.ContainsKey(c.Code)).Select(c => c.Code)],
            [.. before.Where(c => !now.ContainsKey(c.Code)).Select(c => c.Code)],
            [.. after.Where(c => old.TryGetValue(c.Code, out var o) && Math.Abs(o.Weight - c.Weight) >= 0.01).Select(c => new RhWeightChange(c.Code, old[c.Code].Weight, c.Weight))],
            [.. after.Where(c => old.TryGetValue(c.Code, out var o) && !SameAnchors(o.Anchors, c.Anchors)).Select(c => c.Code)]);
    }

    private static bool SameAnchors(IReadOnlyDictionary<string, string> a, IReadOnlyDictionary<string, string> b) =>
        a.Count == b.Count && a.All(p => b.TryGetValue(p.Key, out var v) && v == p.Value);

    /// <summary>
    /// Pesos inteiros que somam 100, proporcionais a <paramref name="raw"/>, com o mínimo de <paramref name="minimum"/>
    /// para cada um (sobra distribuída pelo maior resto).
    /// </summary>
    public static int[] Weights(IReadOnlyList<double> raw, double minimum)
    {
        var n = raw.Count;
        if (n == 0)
        {
            return [];
        }

        var floor = Math.Min(minimum, 100.0 / n);
        var positive = raw.Select(r => Math.Max(r, 0)).ToArray();
        var total = positive.Sum();
        var share = total > 0 ? positive.Select(r => r / total).ToArray() : [.. Enumerable.Repeat(1.0 / n, n)];
        var exact = share.Select(s => floor + s * (100 - floor * n)).ToArray();
        var result = exact.Select(e => (int)Math.Floor(e)).ToArray();
        foreach (var i in exact.Select((e, i) => (Left: e - Math.Floor(e), Index: i)).OrderByDescending(x => x.Left).ThenBy(x => x.Index).Take(100 - result.Sum()).Select(x => x.Index))
        {
            result[i]++;
        }

        return result;
    }
}
