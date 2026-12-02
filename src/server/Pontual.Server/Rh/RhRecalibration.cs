namespace Pontual.Server.Rh;

/// <summary>
/// Uma decisão do RH (E10) como a recalibração a recebe: a nota que o sistema sugeriu, o que o RH decidiu e, quando
/// foi contra a sugestão, o motivo escolhido numa LISTA (<see cref="RhRecalibration.Reasons"/>). Motivo em texto livre
/// não entra: é por ali que atributo pessoal contaminaria a persona.
/// </summary>
public sealed record RhDecisionInput(
    int PersonaVersion, double? FinalScore, bool Hired, bool AgainstSuggestion, string ReasonCode, string ReasonCompetence,
    IReadOnlyDictionary<string, double> Competences);

public sealed record RhAdjustment(string Code, double From, double To, double Signal, double Consistency, int Decisions);

public sealed record RhRecalibrationReport(
    int BaseVersion, int Decisions, int Against, int Used, int OtherVersions, double AgreementRate,
    IReadOnlyList<RhAdjustment> Adjustments, IReadOnlyList<string> AnchorsToReview, IReadOnlyList<string> Notes);

/// <summary>
/// A recalibração da persona com as decisões do RH (P12). Sem IA: só conta. Se a nota erra sempre no mesmo ponto,
/// é o critério que muda: para cada competência, compara a nota dela com a nota geral da candidata nas decisões
/// tomadas contra a sugestão.
/// <list type="bullet">
/// <item>Contratou com nota baixa e a competência puxou a nota para baixo: ela pesa mais do que o RH vê. Peso desce.</item>
/// <item>Não contratou com nota alta e a competência estava abaixo da nota geral: ela importa mais do que pesa. Peso sobe.</item>
/// </list>
/// Só muda o peso quando o sinal é forte (5 pontos ou mais) e consistente (60% das decisões no mesmo sentido), e no
/// máximo 30% por recalibração. O resultado é uma versão NOVA, não vigente: uma pessoa decide se passa a valer.
/// </summary>
public static class RhRecalibration
{
    public const string WeightHigh = "peso_alto";
    public const string WeightLow = "peso_baixo";
    public const string WrongAnchor = "ancora_errada";
    public const string NotCompetence = "fora_da_competencia";
    public static readonly string[] Reasons = [WeightHigh, WeightLow, WrongAnchor, NotCompetence];

    public const int MinAgainst = 5;
    private const double MinSignal = 5;
    private const double MinConsistency = 0.6;
    private const double MaxChange = 0.3;
    /// <summary>Quanto um motivo da lista que aponta a competência vale, em pontos de sinal.</summary>
    private const double ReasonVote = 15;

    public static (List<RhCompetence> Competences, RhRecalibrationReport Report) Run(
        int baseVersion, IReadOnlyList<RhCompetence> competences, IReadOnlyList<RhDecisionInput> decisions, double minWeight)
    {
        var mine = decisions.Where(d => d.PersonaVersion == baseVersion).ToList();
        var against = mine.Where(d => d.AgainstSuggestion).ToList();
        var notes = new List<string>();
        var adjustments = new List<RhAdjustment>();
        var anchors = new List<string>();
        var agreement = mine.Count == 0 ? 0 : Math.Round(100.0 * (mine.Count - against.Count) / mine.Count, 1);

        if (against.Count < MinAgainst)
        {
            notes.Add($"Só {against.Count} decisões contra a sugestão com a versão {baseVersion} (o mínimo é {MinAgainst}). Nada muda ainda.");
            return ([.. competences], new RhRecalibrationReport(baseVersion, decisions.Count, against.Count, mine.Count, decisions.Count - mine.Count, agreement, [], [], notes));
        }

        var weights = competences.ToDictionary(c => c.Code, c => c.Weight, StringComparer.Ordinal);
        double Overall(RhDecisionInput d)
        {
            if (d.FinalScore is { } score)
            {
                return score;
            }

            var known = d.Competences.Where(p => weights.ContainsKey(p.Key)).ToList();
            var total = known.Sum(p => weights[p.Key]);
            return total > 0 ? known.Sum(p => weights[p.Key] * p.Value) / total : 0;
        }

        var factors = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var c in competences)
        {
            var signals = new List<double>();
            foreach (var d in against)
            {
                var direction = d.Hired ? 1 : -1;
                var signal = d.Competences.TryGetValue(c.Code, out var score) ? direction * (score - Overall(d)) : 0;
                if (d.ReasonCompetence == c.Code)
                {
                    signal += d.ReasonCode switch { WeightHigh => -ReasonVote, WeightLow => ReasonVote, _ => 0 };
                }

                if (d.Competences.ContainsKey(c.Code) || d.ReasonCompetence == c.Code)
                {
                    signals.Add(signal);
                }
            }

            if (against.Count(d => d.ReasonCompetence == c.Code && d.ReasonCode == WrongAnchor) >= 2)
            {
                anchors.Add(c.Code);
            }

            if (signals.Count == 0)
            {
                continue;
            }

            var mean = signals.Average();
            var consistency = signals.Count(s => Math.Sign(s) == Math.Sign(mean) && s != 0) / (double)signals.Count;
            if (Math.Abs(mean) >= MinSignal && consistency >= MinConsistency)
            {
                factors[c.Code] = Math.Clamp(1 + mean / 100, 1 - MaxChange, 1 + MaxChange);
                adjustments.Add(new RhAdjustment(c.Code, c.Weight, 0, Math.Round(mean, 1), Math.Round(consistency, 2), signals.Count));
            }
        }

        if (adjustments.Count == 0)
        {
            notes.Add("As decisões contra a sugestão não apontam um erro repetido em nenhuma competência: os pesos ficam.");
            return ([.. competences], new RhRecalibrationReport(baseVersion, decisions.Count, against.Count, mine.Count, decisions.Count - mine.Count, agreement, [], anchors, notes));
        }

        var raw = competences.Select(c => c.Weight * factors.GetValueOrDefault(c.Code, 1)).ToList();
        var newWeights = RhPersonaJson.Weights(raw, minWeight);
        var result = competences.Select((c, i) => c with { Weight = newWeights[i] }).ToList();
        var final = adjustments.Select(a => a with { To = result.First(c => c.Code == a.Code).Weight }).ToList();
        if (anchors.Count > 0)
        {
            notes.Add("Âncoras a revisar: o RH disse mais de uma vez que a nota destas competências não bateu com o que viu. A recalibração não reescreve âncora; isso é com uma pessoa.");
        }

        return (result, new RhRecalibrationReport(baseVersion, decisions.Count, against.Count, mine.Count, decisions.Count - mine.Count, agreement, final, anchors, notes));
    }
}
