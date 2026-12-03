using Microsoft.EntityFrameworkCore;
using Pontual.Server.Data;

namespace Pontual.Server.Assistant;

/// <summary>
/// O desfecho de cada atendimento do CRM (tarefa N4). O desfecho é a etapa em que o cartão do cliente está no funil
/// do CRM ("Ganho", "Perdido", "Digitação"…), lida pela mesma rota que a tela Clientes perdidos já usa. A Central
/// guarda a etapa ao lado do número da conversa e de quem conduziu, sem nome nem telefone do cliente, e por isso
/// o registro continua valendo depois que as mensagens do CRM são apagadas (30 dias).
/// Só lê o CRM; não chama a IA e não escreve nada lá.
/// </summary>
public static class CrmOutcomes
{
    public const string Won = "ganho";
    public const string Lost = "perdido";

    /// <summary>Atendimento em aberto é conferido de novo depois disto; encerrado, bem mais devagar.</summary>
    private static readonly TimeSpan OpenAgain = TimeSpan.FromHours(20);
    private static readonly TimeSpan ClosedAgain = TimeSpan.FromDays(3);

    /// <summary>
    /// As etapas que contam como "fechou" quando o superadministrador não escolheu outras (<see cref="TextSetting.RhWonStages"/>):
    /// "Ganho" e as etapas que só existem depois do sim do cliente (a proposta já está sendo digitada, assinada ou paga).
    /// "Proposta Enviada" fica de fora: o cliente ainda não aceitou.
    /// </summary>
    public static readonly IReadOnlyList<string> DefaultWonStages = ["Ganho", "Aguardando Digitação", "Digitação", "Pen. Assinatura", "Cip"];

    /// <summary>As etapas que contam como "fechou", já dobradas (sem acento, minúsculas), lidas das configurações.</summary>
    public static IReadOnlySet<string> WonStages(IReadOnlyDictionary<string, string> settings)
    {
        var chosen = settings.GetValueOrDefault(TextSetting.RhWonStages, "")
            .Split([',', ';', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(CrmAgent.Fold).Where(s => s.Length > 0 && s != Lost).ToHashSet(StringComparer.Ordinal);
        return chosen.Count > 0 ? chosen : DefaultWonStages.Select(CrmAgent.Fold).ToHashSet(StringComparer.Ordinal);
    }

    public static async Task<IReadOnlySet<string>> WonStagesAsync(PontualDb db, CancellationToken ct) =>
        WonStages(await db.TextSettings.AsNoTracking().Where(s => s.Key == TextSetting.RhWonStages).ToDictionaryAsync(s => s.Key, s => s.Value, ct));

    /// <summary>Verdadeiro = fechou (Ganho); falso = perdido; nulo = ainda em andamento, sem cartão ou não conferido.</summary>
    public static bool? Effective(string stage) => Effective(stage, null);

    /// <summary>Verdadeiro = fechou (uma das <paramref name="won"/>); falso = perdido; nulo = em andamento, sem cartão ou não conferido.</summary>
    public static bool? Effective(string stage, IReadOnlySet<string>? won)
    {
        var folded = CrmAgent.Fold(stage);
        return folded == Lost ? false
            : folded.Length > 0 && (won?.Contains(folded) ?? folded == Won) ? true
            : null;
    }

    /// <summary>
    /// Confere no CRM a etapa de até <paramref name="max"/> atendimentos: primeiro os que nunca foram conferidos,
    /// depois os conferidos há mais tempo. Devolve quantos foram conferidos.
    /// </summary>
    public static async Task<int> RefreshAsync(PontualDb db, CrmClient crm, DateTime now, int max, CancellationToken ct)
    {
        if (await CrmClient.AccessAsync(db, ct) is not { } access)
        {
            return 0;
        }

        // Os mesmos atendimentos que a porta do RH lista: cliente e equipe escreveram.
        var conversations = (await db.CrmEvents.AsNoTracking()
                .Where(e => e.ConversationId != "" && e.Text != "")
                .GroupBy(e => e.ConversationId)
                .Select(g => new
                {
                    Id = g.Key,
                    Client = g.Sum(e => e.Author == CrmAuthor.Client ? 1 : 0),
                    Team = g.Sum(e => e.Author == CrmAuthor.Team ? 1 : 0),
                    First = g.Min(e => e.At),
                    Last = g.Max(e => e.At),
                    Phone = g.Max(e => e.Phone),
                })
                .ToListAsync(ct))
            .Where(c => c.Client >= Rh.RhCentral.MinLinesEach && c.Team >= Rh.RhCentral.MinLinesEach && !string.IsNullOrEmpty(c.Phone))
            .ToList();

        var known = await db.CrmOutcomes.ToDictionaryAsync(o => o.ConversationId, ct);
        var due = conversations
            .Select(c => (Conversation: c, Outcome: known.GetValueOrDefault(c.Id)))
            .Where(p => p.Outcome is null || now - p.Outcome.CheckedAt > (Effective(p.Outcome.Stage) is null ? OpenAgain : ClosedAgain))
            .OrderBy(p => p.Outcome?.CheckedAt ?? DateTime.MinValue)
            .ThenByDescending(p => p.Conversation.Last)
            .Take(max)
            .ToList();
        if (due.Count == 0)
        {
            return 0;
        }

        // Quem conduziu: o nome, no CRM, de quem mais escreveu pela equipe naquela conversa.
        var ids = due.Select(p => p.Conversation.Id).ToList();
        var senders = (await db.CrmEvents.AsNoTracking()
                .Where(e => ids.Contains(e.ConversationId) && e.Author == CrmAuthor.Team && e.Sender != "" && e.Text != "")
                .Select(e => new { e.ConversationId, e.Sender })
                .ToListAsync(ct))
            .GroupBy(e => e.ConversationId)
            .ToDictionary(g => g.Key, g => g.GroupBy(e => e.Sender).OrderByDescending(s => s.Count()).ThenBy(s => s.Key, StringComparer.Ordinal).First().Key);

        var stages = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (conversation, existing) in due)
        {
            if (!stages.TryGetValue(conversation.Phone!, out var stage))
            {
                stages[conversation.Phone!] = stage = await crm.StageAsync(access, conversation.Phone!, ct);
            }

            var outcome = existing;
            if (outcome is null)
            {
                db.CrmOutcomes.Add(outcome = new CrmOutcome { ConversationId = conversation.Id });
            }

            outcome.FirstAt = conversation.First;
            outcome.LastAt = conversation.Last;
            outcome.ClientLines = conversation.Client;
            outcome.TeamLines = conversation.Team;
            outcome.CheckedAt = now;
            if (senders.TryGetValue(conversation.Id, out var sender))
            {
                outcome.Sender = sender;
            }

            // Etapa vazia é "sem cartão" ou CRM fora do ar: nunca apaga uma etapa que já foi vista.
            if (stage.Length > 0 && !string.Equals(stage, outcome.Stage, StringComparison.Ordinal))
            {
                outcome.Stage = stage;
                outcome.StageSince = now;
            }
        }

        await db.SaveChangesAsync(ct);
        return due.Count;
    }
}

/// <summary>De tempos em tempos confere no CRM a etapa dos atendimentos, aos poucos, para não pesar no CRM.</summary>
public sealed class CrmOutcomeWorker(IServiceScopeFactory scopes, TimeProvider time, ILogger<CrmOutcomeWorker> logger) : BackgroundService
{
    private const int PerRound = 150;
    private static readonly TimeSpan FirstWait = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan Every = TimeSpan.FromMinutes(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(FirstWait, time, stoppingToken);
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    var checkedNow = await CrmOutcomes.RefreshAsync(
                        scope.ServiceProvider.GetRequiredService<PontualDb>(), scope.ServiceProvider.GetRequiredService<CrmClient>(),
                        time.GetUtcNow().UtcDateTime, PerRound, stoppingToken);
                    if (checkedNow > 0)
                    {
                        logger.LogInformation("Desfecho do CRM: {Count} atendimentos conferidos nesta rodada.", checkedNow);
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogWarning(ex, "A conferência do desfecho no CRM parou nesta rodada: {Message}", ex.Message);
                }

                await Task.Delay(Every, time, stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Servidor encerrando.
        }
    }
}
