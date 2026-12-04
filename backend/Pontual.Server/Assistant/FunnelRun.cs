using System.Collections.Concurrent;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using Pontual.Server.Api;
using Pontual.Server.Data;

namespace Pontual.Server.Assistant;

/// <summary>
/// O funil ao vivo (ver <see cref="FunnelAgent"/>): para cada mensagem de cliente que o CRM avisa, decide se é um
/// cliente de tráfego que acabou de chegar, reconhece o tipo e manda a saudação. Também move as etapas.
/// </summary>
public static class FunnelRun
{
    public enum Outcome { Done, Ignore, CheckTagAgain }

    /// <summary>Clientes novos lidos hoje sem a etiqueta de tráfego (só na memória, para a tela explicar).</summary>
    private static readonly ConcurrentDictionary<DateOnly, int> WithoutTag = new();

    public static int WithoutTagToday(DateTime utcNow) => WithoutTag.GetValueOrDefault(Day(utcNow));

    private static DateOnly Day(DateTime utcNow) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utcNow, AssistantPrompt.BrazilTime));

    /// <summary>
    /// Trata a conversa: cliente que já está no funil anda de etapa; cliente novo de tráfego ganha a saudação.
    /// <paramref name="lastCheck"/>: última vez que olha a etiqueta (ela pode chegar uns segundos depois da mensagem).
    /// </summary>
    public static async Task<Outcome> HandleAsync(IServiceProvider services, string conversationId, bool lastCheck, CancellationToken ct)
    {
        var db = services.GetRequiredService<PontualDb>();
        var now = services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;
        var events = await db.CrmEvents.AsNoTracking().Where(e => e.ConversationId == conversationId).OrderBy(e => e.Id).ToListAsync(ct);
        var client = events.Where(e => e.Author == CrmAuthor.Client && e.Text.Length > 0).ToList();
        if (client.Count == 0)
        {
            return Outcome.Ignore;
        }

        // Já está no funil: o cliente respondeu depois da saudação, então passou para a Qualificação; e a resposta
        // pode dizer o convênio que a primeira mensagem não disse.
        var lead = await db.FunnelLeads.FirstOrDefaultAsync(l => l.ConversationId == conversationId, ct);
        if (lead is not null)
        {
            var changed = false;
            if (lead.Status == FunnelLeadStatus.Sent && lead.Stage == "saudacao" && lead.GreetedAt is { } greeted && client.Any(e => e.At > greeted))
            {
                lead.Stage = "qualificacao";
                lead.StageAt = now;
                changed = true;
            }

            changed |= await LearnAsync(services, db, lead, client, events, now, ct);
            if (changed)
            {
                lead.UpdatedAt = services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;
                await db.SaveChangesAsync(ct);
            }

            return Outcome.Done;
        }

        var settings = await db.TextSettings.AsNoTracking().ToDictionaryAsync(s => s.Key, s => s.Value, ct);
        if (settings.GetValueOrDefault(FunnelAgent.EnabledKey, "") != "1")
        {
            return Outcome.Ignore;
        }

        // Só quem acabou de escrever: aviso atrasado, conversa antiga ou com gente da equipe nela fica de fora.
        var first = client[0];
        var latest = client[^1];
        if (now - latest.At > FunnelAgent.Fresh || FunnelAgent.SentAt(latest.Body) is { } sentAt && now - sentAt > FunnelAgent.Fresh
            || client.Any(e => e.At < latest.At - FunnelAgent.OldHistory)
            || events.Any(e => e.Author == CrmAuthor.Team && FunnelAgent.IsHuman(e.Sender) || e.Text.Length == 0 && e.Body.Contains("atendente_entrou", StringComparison.Ordinal)))
        {
            return Outcome.Ignore;
        }

        var phone = events.LastOrDefault(e => e.Phone.Length > 0)?.Phone ?? "";
        var lineId = events.Select(e => CrmAgent.LineIdOf(e.Body)).LastOrDefault(id => id.Length > 0) ?? "";
        if (phone.Length == 0 || lineId.Length == 0
            || await db.FunnelLeads.AnyAsync(l => l.Phone == phone && l.CreatedAt > now.AddDays(-30), ct))
        {
            return Outcome.Ignore;
        }

        var crm = services.GetRequiredService<CrmClient>();
        if (await CrmClient.AccessAsync(db, ct) is not { } access)
        {
            return Outcome.Ignore;
        }

        var tag = settings.GetValueOrDefault(FunnelAgent.TagKey, "") is { Length: > 0 } t ? t : FunnelAgent.DefaultTag;
        JsonElement chat = default;
        try
        {
            foreach (var variant in CrmReasons.Variants(phone))
            {
                if (FunnelAgent.ChatOf(await crm.SearchChatsAsync(access, [lineId], variant, ct), phone) is { } found)
                {
                    chat = found;
                    break;
                }
            }
        }
        catch (CrmFailure)
        {
            return lastCheck ? Outcome.Ignore : Outcome.CheckTagAgain;
        }

        if (chat.ValueKind != JsonValueKind.Object || !FunnelAgent.HasTag(chat, tag))
        {
            if (lastCheck)
            {
                WithoutTag.AddOrUpdate(Day(now), 1, (_, n) => n + 1);
                return Outcome.Ignore;
            }

            return Outcome.CheckTagAgain;
        }

        // Daqui em diante o cliente fica registrado no funil, com o que aconteceu.
        lead = new FunnelLead
        {
            Id = Guid.NewGuid(), ConversationId = conversationId, Phone = phone, Contact = events.LastOrDefault(e => e.Contact.Length > 0)?.Contact ?? "",
            LineId = lineId, LineName = events.LastOrDefault(e => e.LineName.Length > 0)?.LineName ?? "",
            FirstMessage = FunnelAgent.Cut(string.Join('\n', client.Select(e => e.Text)), 1_500), EventId = first.Id, MessageAt = first.At,
            CreatedAt = now, UpdatedAt = now, Stage = "mensagem", Status = FunnelLeadStatus.Waiting,
        };
        db.FunnelLeads.Add(lead);
        await db.SaveChangesAsync(ct);

        try
        {
            await DecideAsync(services, db, crm, access, settings, lead, chat, events, ct);
        }
        catch (CrmFailure failure)
        {
            lead.Status = FunnelLeadStatus.Failed;
            lead.Reason = $"O CRM recusou: {failure.Message}";
        }

        lead.UpdatedAt = services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(ct);
        return Outcome.Done;
    }

    private static async Task DecideAsync(IServiceProvider services, PontualDb db, CrmClient crm, CrmAccess access, Dictionary<string, string> settings,
        FunnelLead lead, JsonElement chat, List<CrmEvent> events, CancellationToken ct)
    {
        var chatId = chat.TryGetProperty("chat_id", out var id) ? id.ToString() : "";
        var history = CrmLost.Read(await crm.MessagesAsync(access, chatId, lead.LineId, ct));
        if (FunnelAgent.NotNew(history, lead.MessageAt) is { } why)
        {
            lead.Status = FunnelLeadStatus.Skipped;
            lead.Reason = why;
            return;
        }

        lead.Attendant = await AttendantAsync(db, crm, access, chat, lead.LineId, events.LastOrDefault(e => e.Line.Length > 0)?.Line ?? "", ct);

        var types = await db.FunnelTypes.AsNoTracking().Where(t => t.Enabled).OrderBy(t => t.Order).ThenBy(t => t.Name).ToListAsync(ct);
        var match = FunnelAgent.ByPhrase(types, lead.FirstMessage)
            ?? FunnelAgent.ByKeyword(types, lead.FirstMessage)
            ?? FunnelAgent.BySimilarity(types, lead.FirstMessage, TextEmbedder.Shared)
            ?? await ByAiAsync(services, db, settings, types, lead.FirstMessage, ct)
            ?? Default(settings, types);
        lead.Agreement = FunnelAgent.Cut(FunnelAgent.AgreementOf(lead.FirstMessage) is { Length: > 0 } said ? said : match?.Agreement ?? "", 80);
        if (match is null)
        {
            lead.Reason = types.Count == 0
                ? "Nenhum tipo de cliente cadastrado ainda. Cadastre os tipos na aba Funil de atendimento."
                : "A Central não reconheceu o tipo pela mensagem. Escolha o tipo aqui para mandar a saudação.";
            return;
        }

        lead.TypeId = match.Type.Id;
        lead.TypeName = match.Type.Name;
        lead.TypeHow = match.How;
        await GreetAsync(db, crm, access, lead, match.Type, match.Note, ct);
    }

    /// <summary>Manda a saudação do tipo para o cliente (no jeito da atendente dele) e marca a etapa. Usado também pelo botão da tela.</summary>
    public static async Task GreetAsync(PontualDb db, CrmClient crm, CrmAccess access, FunnelLead lead, FunnelType type, string note, CancellationToken ct)
    {
        var greetings = await db.FunnelGreetings.AsNoTracking().Where(g => g.TypeId == type.Id).ToListAsync(ct);
        var (template, whose) = FunnelAgent.GreetingFor(type, greetings, lead.Attendant);
        if (template.Length == 0)
        {
            lead.Status = FunnelLeadStatus.Waiting;
            lead.Reason = $"O tipo \"{type.Name}\" ainda não tem saudação. Monte a saudação na aba e mande daqui.";
            return;
        }

        var text = FunnelAgent.Fill(template, lead.Contact, lead.Agreement.Length > 0 ? lead.Agreement : type.Name);
        if (await BlockedAsync(db, crm, access, lead, ct) is { } blocked)
        {
            lead.Status = blocked.Retry ? FunnelLeadStatus.Failed : FunnelLeadStatus.Skipped;
            lead.Reason = blocked.Why;
            return;
        }

        await crm.SendTextAsync(access, lead.ConversationId, text, ct);
        var now = DateTime.UtcNow;
        lead.Greeting = text;
        lead.Status = FunnelLeadStatus.Sent;
        lead.GreetedAt = now;
        lead.Stage = "saudacao";
        lead.StageAt = now;
        lead.Reason = FunnelAgent.Cut($"{note} Saudação {(whose.Length > 0 ? $"de {whose}" : "geral do tipo")}.".Trim(), 400);
        try
        {
            await crm.TagAsync(access, lead.Phone, lead.LineId, ct);
        }
        catch (CrmFailure failure)
        {
            lead.Reason = FunnelAgent.Cut($"{lead.Reason} Sem a etiqueta \"{CrmAgent.AiTag}\": {failure.Message}", 400);
        }
    }

    /// <summary>A última conferência antes de enviar: gente da equipe escreveu enquanto isso, ou a linha caiu.</summary>
    private static async Task<(string Why, bool Retry)?> BlockedAsync(PontualDb db, CrmClient crm, CrmAccess access, FunnelLead lead, CancellationToken ct)
    {
        var team = await db.CrmEvents.AsNoTracking().Where(e => e.ConversationId == lead.ConversationId && e.Author == CrmAuthor.Team)
            .Select(e => e.Sender).ToListAsync(ct);
        if (team.Any(FunnelAgent.IsHuman))
        {
            return ("A atendente respondeu o cliente antes de a saudação sair.", false);
        }

        if (team.Any(FunnelAgent.IsArrivalFlow))
        {
            return ("O fluxo de chegada do CRM já cumprimentou o cliente: a saudação não foi para não repetir.", false);
        }

        try
        {
            var lines = await crm.LineStatusAsync(access, ct);
            if (lines.TryGetValue(lead.LineId, out var line) && !line.Online)
            {
                return ($"A linha \"{line.Name}\" está desconectada no CRM. Reconecte e mande daqui.", true);
            }
        }
        catch (CrmFailure)
        {
            // Sem a lista de linhas, segue: o próprio envio diz se falhar.
        }

        return null;
    }

    /// <summary>Por quanto tempo depois da primeira mensagem as respostas do cliente ainda ensinam o convênio, e até quantas mensagens dele.</summary>
    private static readonly TimeSpan LearnWindow = TimeSpan.FromHours(24);
    private const int LearnMessages = 6;
    /// <summary>A IA só lê as respostas enquanto o cliente mandou até tantas mensagens (cada leitura é um pedido pago).</summary>
    private const int LearnByAi = 4;

    /// <summary>
    /// O cliente disse o convênio depois da primeira mensagem (respondendo à saudação que pergunta, ou numa segunda
    /// mensagem): guarda o convênio e acerta o tipo. Se ele ainda não recebeu saudação e está escrevendo agora, manda
    /// a do convênio. Devolve se mudou algo.
    /// </summary>
    private static async Task<bool> LearnAsync(IServiceProvider services, PontualDb db, FunnelLead lead, List<CrmEvent> client, List<CrmEvent> events,
        DateTime now, CancellationToken ct)
    {
        var unsure = lead.TypeId is null || lead.TypeHow == "padrao";
        if (lead.Status == FunnelLeadStatus.Skipped || !unsure && lead.Agreement.Length > 0 || now - lead.MessageAt > LearnWindow || client.Count > LearnMessages)
        {
            return false;
        }

        var text = string.Join('\n', client.Select(e => e.Text));
        var changed = false;
        if (lead.Agreement.Length == 0 && FunnelAgent.AgreementOf(text) is { Length: > 0 } said)
        {
            lead.Agreement = FunnelAgent.Cut(said, 80);
            changed = true;
        }

        if (!unsure)
        {
            return changed;
        }

        var settings = await db.TextSettings.AsNoTracking().ToDictionaryAsync(s => s.Key, s => s.Value, ct);
        var types = await db.FunnelTypes.AsNoTracking().Where(t => t.Enabled).OrderBy(t => t.Order).ThenBy(t => t.Name).ToListAsync(ct);
        var match = FunnelAgent.ByKeyword(types, text)
            ?? (client.Count <= LearnByAi && client[^1].Id != lead.EventId ? await ByAiAsync(services, db, settings, types, text, ct) : null);
        if (match is null || match.Type.Id == lead.TypeId || match.Type.Name == FunnelAgent.UnknownPreset)
        {
            return changed;
        }

        lead.TypeId = match.Type.Id;
        lead.TypeName = match.Type.Name;
        lead.TypeHow = match.How;
        if (lead.Agreement.Length == 0 && match.Agreement.Length > 0)
        {
            lead.Agreement = match.Agreement;
        }

        var note = $"Convênio pela resposta do cliente. {match.Note}";
        lead.Reason = FunnelAgent.Cut(lead.Status == FunnelLeadStatus.Sent ? $"{lead.Reason} {note}".Trim() : note, 400);

        // Ainda sem saudação e escrevendo agora: vai a saudação do convênio (mesmas travas da primeira mensagem).
        var latest = client[^1];
        if (lead.Status == FunnelLeadStatus.Waiting && lead.GreetedAt is null && settings.GetValueOrDefault(FunnelAgent.EnabledKey, "") == "1"
            && now - latest.At <= FunnelAgent.Fresh && !(FunnelAgent.SentAt(latest.Body) is { } sentAt && now - sentAt > FunnelAgent.Fresh)
            && !events.Any(e => e.Author == CrmAuthor.Team && FunnelAgent.IsHuman(e.Sender))
            && await CrmClient.AccessAsync(db, ct) is { } access)
        {
            try
            {
                await GreetAsync(db, services.GetRequiredService<CrmClient>(), access, lead, match.Type, note, ct);
            }
            catch (CrmFailure failure)
            {
                lead.Status = FunnelLeadStatus.Failed;
                lead.Reason = $"O CRM recusou: {failure.Message}";
            }
        }

        return true;
    }

    /// <summary>A atendente do cliente: o Responsável no CRM; sem ele, a dona da linha cadastrada na Central.</summary>
    private static async Task<string> AttendantAsync(PontualDb db, CrmClient crm, CrmAccess access, JsonElement chat, string lineId, string lineNumber, CancellationToken ct)
    {
        var ownerId = FunnelAgent.OwnerId(chat, lineId);
        if (ownerId.Length > 0)
        {
            try
            {
                if ((await crm.UsersAsync(access, ct)).FirstOrDefault(u => u.Id == ownerId) is { } user)
                {
                    return user.Name;
                }
            }
            catch (CrmFailure)
            {
                // Segue para a dona da linha.
            }
        }

        if (lineNumber.Length == 0)
        {
            return "";
        }

        var owners = await db.AssistantProfiles.AsNoTracking().Where(p => p.CrmLines != "")
            .Join(db.Devices.AsNoTracking(), p => p.DeviceId, d => d.Id, (p, d) => new { p.CrmLines, d.AttendantName, d.Hostname })
            .ToListAsync(ct);
        var owner = owners.FirstOrDefault(o => CrmAgent.HasLine(o.CrmLines, lineNumber));
        return owner is null ? "" : string.IsNullOrWhiteSpace(owner.AttendantName) ? owner.Hostname : owner.AttendantName;
    }

    private static async Task<FunnelAgent.Match?> ByAiAsync(IServiceProvider services, PontualDb db, Dictionary<string, string> settings,
        List<FunnelType> types, string message, CancellationToken ct)
    {
        if (types.Count == 0 || await AssistantSecrets.ReadKeyAsync(db, services.GetRequiredService<IConfiguration>(), ct) is not { } apiKey)
        {
            return null;
        }

        try
        {
            var request = new AssistantJsonRequest(apiKey, AssistantEndpoints.ModelOf(settings), "", FunnelAgent.ClassifyInput(types, message),
                FunnelAgent.ClassifySchema(types), [FunnelAgent.ClassifyRules], new AssistantUsageTag(UsageKind.Crm));
            return FunnelAgent.ParseClassify(types, await services.GetRequiredService<IAssistantModel>().AskJsonAsync(request, ct));
        }
        catch (AssistantFailure)
        {
            return null;
        }
    }

    private static FunnelAgent.Match? Default(Dictionary<string, string> settings, List<FunnelType> types) =>
        Guid.TryParse(settings.GetValueOrDefault(FunnelAgent.DefaultTypeKey, ""), out var id) && types.FirstOrDefault(t => t.Id == id) is { } type
            ? new FunnelAgent.Match(type, "padrao", "A mensagem não mostrou o assunto: foi o tipo padrão.")
            : null;

    /// <summary>Lê no CRM a coluna do cartão de cada cliente do funil ainda aberto (últimos 30 dias) e move a etapa. Devolve quantos mudaram.</summary>
    public static async Task<int> RefreshStagesAsync(IServiceProvider services, CancellationToken ct)
    {
        var db = services.GetRequiredService<PontualDb>();
        var now = services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;
        await db.FunnelLeads.Where(l => l.CreatedAt < now - FunnelAgent.Keep).ExecuteDeleteAsync(ct);
        if (await CrmClient.AccessAsync(db, ct) is not { } access)
        {
            return 0;
        }

        var since = now.AddDays(-30);
        var open = await db.FunnelLeads.Where(l => l.Status != FunnelLeadStatus.Skipped && l.Stage != "ganho" && l.Stage != "perdido" && l.MessageAt > since)
            .OrderByDescending(l => l.MessageAt).Take(200).ToListAsync(ct);
        var crm = services.GetRequiredService<CrmClient>();
        var changed = 0;
        foreach (var lead in open)
        {
            var column = await crm.StageAsync(access, lead.Phone, ct);
            if (column.Length > 0)
            {
                lead.CrmStage = FunnelAgent.Cut(column, 80);
            }

            if (FunnelAgent.Advance(lead.Stage, FunnelAgent.StageFromCrm(column)) is { } stage)
            {
                lead.Stage = stage;
                lead.StageAt = now;
                lead.UpdatedAt = now;
                changed++;
            }
        }

        await db.SaveChangesAsync(ct);
        return changed;
    }
}

/// <summary>Conversas com mensagem nova de cliente, esperando o <see cref="FunnelWorker"/>.</summary>
public sealed class FunnelQueue
{
    private readonly Channel<string> _channel = Channel.CreateUnbounded<string>();
    private readonly ConcurrentDictionary<string, DateTime> _lastMessage = new();

    public ChannelReader<string> Reader => _channel.Reader;

    public void Signal(string conversationId, DateTime at)
    {
        _lastMessage[conversationId] = at;
        _channel.Writer.TryWrite(conversationId);
    }

    public DateTime LastMessage(string conversationId) => _lastMessage.GetValueOrDefault(conversationId);
}

/// <summary>
/// Para cada conversa avisada: espera o cliente parar de digitar, confere a etiqueta (de novo em 30 s e 60 s, se ainda
/// não veio) e manda a saudação. A cada 20 minutos lê as etapas no CRM. No máximo três conversas ao mesmo tempo.
/// </summary>
public sealed class FunnelWorker(IServiceScopeFactory scopes, FunnelQueue queue, TimeProvider time, ILogger<FunnelWorker> logger) : BackgroundService
{
    private readonly SemaphoreSlim _slots = new(3, 3);
    private readonly ConcurrentDictionary<string, byte> _running = new();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _ = StagesLoopAsync(stoppingToken);
        await foreach (var conversationId in queue.Reader.ReadAllAsync(stoppingToken))
        {
            if (_running.TryAdd(conversationId, 0))
            {
                _ = HandleAsync(conversationId, stoppingToken);
            }
        }
    }

    private async Task HandleAsync(string conversationId, CancellationToken ct)
    {
        try
        {
            DateTime seen;
            do
            {
                // Junta as mensagens picadas: espera uns segundos sem mensagem nova.
                while (true)
                {
                    var wait = queue.LastMessage(conversationId) + CrmAgent.Quiet - time.GetUtcNow().UtcDateTime;
                    if (wait <= TimeSpan.Zero)
                    {
                        break;
                    }

                    await Task.Delay(wait, time, ct);
                }

                seen = queue.LastMessage(conversationId);
                for (var i = 0; i < FunnelAgent.TagChecks.Length; i++)
                {
                    if (i > 0)
                    {
                        await Task.Delay(FunnelAgent.TagChecks[i] - FunnelAgent.TagChecks[i - 1], time, ct);
                    }

                    FunnelRun.Outcome outcome;
                    await _slots.WaitAsync(ct);
                    try
                    {
                        await using var scope = scopes.CreateAsyncScope();
                        outcome = await FunnelRun.HandleAsync(scope.ServiceProvider, conversationId, i == FunnelAgent.TagChecks.Length - 1, ct);
                    }
                    finally
                    {
                        _slots.Release();
                    }

                    if (outcome != FunnelRun.Outcome.CheckTagAgain)
                    {
                        break;
                    }
                }
            }
            // Mensagem nova enquanto isso: olha de novo (pode mover a etapa).
            while (queue.LastMessage(conversationId) > seen);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Falha no funil de atendimento para a conversa {Conversation}", conversationId);
        }
        finally
        {
            _running.TryRemove(conversationId, out _);
        }
    }

    private async Task StagesLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(TimeSpan.FromMinutes(20), time, ct);
                await using var scope = scopes.CreateAsyncScope();
                await FunnelRun.RefreshStagesAsync(scope.ServiceProvider, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Falha ao ler as etapas do funil de atendimento no CRM");
            }
        }
    }
}
