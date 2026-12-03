using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Pontual.Server.Data;

namespace Pontual.Server.Assistant;

/// <summary>
/// Exemplos reais de comunicação (2ª etapa do manual de comunicação): pares "o que o cliente escreveu → o que a
/// atendente respondeu", colhidos das conversas do CRM do jeito que aconteceram, SEM anonimização (decisão do dono).
/// Quando a IA vai escrever a um cliente, a Central procura os pares de sentido mais parecido com o que este cliente
/// escreveu (busca semântica local, <see cref="TextEmbedder"/>, sem gastar a IA paga) e manda os melhores junto, para
/// a IA calibrar a forma com o jeito real da equipe. A análise diária marca os bons e os ruins; a Central Neural
/// mostra, testa a busca e deixa tirar um exemplo.
/// </summary>
public static class CommunicationExamples
{
    /// <summary>Último aviso do CRM até onde todos os pares já foram colhidos.</summary>
    public const string ScanKey = "assistant.examplesScan";

    public const int Good = 1;
    public const int Neutral = 0;
    public const int Removed = -1;

    /// <summary>Teto da base; passando dele, saem os neutros mais antigos.</summary>
    public const int MaxStored = 40_000;

    private const int ContextLines = 4;
    private const int MaxClient = 700;
    private const int MaxReply = 1_200;
    private const int MaxContext = 700;
    /// <summary>Resposta da atendente sem fala nova do cliente depois: só vira exemplo quando ela parou de escrever há este tempo.</summary>
    private static readonly TimeSpan Settle = TimeSpan.FromHours(2);

    /// <summary>Quantos exemplos vão para a IA a cada resposta.</summary>
    public const int PromptCount = 4;
    /// <summary>
    /// Semelhança mínima para um exemplo ir para a IA. No modelo e5 as notas são apertadas: sem relação ≈ 0,82–0,89,
    /// mesmo assunto a partir de ≈ 0,90 (medido com as conversas reais do CRM em 03/12/2026).
    /// </summary>
    public const float MinSimilarity = 0.90f;

    private static readonly Regex Placeholder = new(@"^\s*\[(image|imagem|audio|áudio|video|vídeo|document|documento|sticker|figurinha|ptt|location|vcard)\]\s*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
    private static readonly Regex Words = new(@"[\p{L}\p{N}]+", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    internal sealed record Line(long Id, string ConversationId, DateTime At, string Author, string Sender, string Text, string LineNumber, string Funnel, string Contact);

    /// <summary>
    /// Lê os avisos do CRM que chegaram depois da última colheita e grava os pares novos. Não chama a IA. Devolve quantos entraram.
    /// </summary>
    public static async Task<int> HarvestAsync(PontualDb db, DateTime now, CancellationToken ct)
    {
        var scanned = await db.TextSettings.FirstOrDefaultAsync(s => s.Key == ScanKey, ct);
        var from = long.TryParse(scanned?.Value, CultureInfo.InvariantCulture, out var f) ? f : 0;
        var last = await db.CrmEvents.MaxAsync(e => (long?)e.Id, ct) ?? 0;
        if (last <= from)
        {
            return 0;
        }

        var conversations = await db.CrmEvents.AsNoTracking()
            .Where(e => e.Id > from && e.Id <= last && e.ConversationId != "")
            .Select(e => e.ConversationId).Distinct().ToListAsync(ct);

        // Quem respondeu pelo celular chega como "Externo": vale a dona da linha de WhatsApp na Central.
        var lineOwners = (await db.AssistantProfiles.AsNoTracking().Where(p => p.CrmLines != "")
                .Join(db.Devices.AsNoTracking(), p => p.DeviceId, d => d.Id, (p, d) => new { p.CrmLines, d.AttendantName })
                .ToListAsync(ct))
            .Where(o => !string.IsNullOrWhiteSpace(o.AttendantName))
            .Select(o => (o.CrmLines, Name: o.AttendantName!)).ToList();

        var known = (await db.CommunicationExamples.AsNoTracking().Where(x => x.ConversationId != "" && conversations.Contains(x.ConversationId))
            .Select(x => x.ReplyFromEventId).ToListAsync(ct)).ToHashSet();

        var added = 0;
        var openFrom = long.MaxValue;
        foreach (var chunk in conversations.Chunk(200))
        {
            var rows = await db.CrmEvents.AsNoTracking()
                .Where(e => chunk.Contains(e.ConversationId) && e.Id <= last)
                .OrderBy(e => e.Id)
                .Select(e => new Line(e.Id, e.ConversationId, e.At, e.Author, e.Sender, e.Text, e.Line, e.Funnel, e.Contact))
                .ToListAsync(ct);

            foreach (var conversation in rows.GroupBy(r => r.ConversationId))
            {
                var (pairs, open) = Pairs(conversation.Key, conversation.ToList(), lineOwners, now);
                if (open > 0)
                {
                    openFrom = Math.Min(openFrom, open);
                }

                foreach (var pair in pairs.Where(p => known.Add(p.ReplyFromEventId)))
                {
                    pair.CreatedAt = now;
                    db.CommunicationExamples.Add(pair);
                    added++;
                }
            }

            await db.SaveChangesAsync(ct);
        }

        // O que ainda pode receber resposta volta na próxima colheita.
        var through = openFrom == long.MaxValue ? last : Math.Min(last, openFrom - 1);
        through = Math.Max(through, from);
        if (scanned is null)
        {
            db.TextSettings.Add(new TextSetting { Key = ScanKey, Value = through.ToString(CultureInfo.InvariantCulture) });
        }
        else
        {
            scanned.Value = through.ToString(CultureInfo.InvariantCulture);
        }

        await db.SaveChangesAsync(ct);
        await PruneAsync(db, ct);
        if (added > 0)
        {
            Invalidate();
        }

        return added;
    }

    /// <summary>
    /// Os pares de uma conversa: as falas do cliente desde a última resposta de uma pessoa da equipe e a resposta que
    /// veio em seguida (as mensagens seguidas da mesma pessoa). Mensagens do sistema, fluxos e robôs servem só de contexto.
    /// Devolve também o primeiro aviso de um par ainda aberto (0 se nenhum).
    /// </summary>
    internal static (List<CommunicationExample> Pairs, long OpenFrom) Pairs(
        string conversationId, List<Line> lines, List<(string CrmLines, string Name)> lineOwners, DateTime now)
    {
        var pairs = new List<CommunicationExample>();
        var client = new List<Line>();
        long open = 0;
        var i = 0;
        while (i < lines.Count)
        {
            var line = lines[i];
            if (line.Author == CrmAuthor.Client)
            {
                if (Useful(line.Text))
                {
                    client.Add(line);
                }

                i++;
                continue;
            }

            var who = Person(line, lineOwners);
            if (who is null || client.Count == 0 || !Useful(line.Text))
            {
                if (who is not null && Useful(line.Text))
                {
                    // A equipe escreveu sem pergunta pendente: o que o cliente disse antes já não espera esta resposta.
                    client.Clear();
                }

                i++;
                continue;
            }

            // A resposta: esta mensagem e as seguintes da mesma pessoa, até o cliente escrever de novo.
            var reply = new List<Line> { line };
            var j = i + 1;
            while (j < lines.Count && lines[j].Author != CrmAuthor.Client)
            {
                if (Person(lines[j], lineOwners) == who && Useful(lines[j].Text))
                {
                    reply.Add(lines[j]);
                }
                else if (Person(lines[j], lineOwners) is { } other && other != who)
                {
                    break;
                }

                j++;
            }

            var closed = j < lines.Count || now - reply[^1].At >= Settle;
            if (!closed)
            {
                open = open == 0 ? client[0].Id : Math.Min(open, client[0].Id);
                break;
            }

            var clientText = string.Join("\n", client.Select(c => Clean(c.Text)));
            var replyText = string.Join("\n", reply.Select(r => Clean(r.Text)));
            if (Worth(clientText, replyText))
            {
                var first = lines.FindIndex(l => l.Id == client[0].Id);
                var context = lines.Skip(Math.Max(0, first - ContextLines)).Take(first - Math.Max(0, first - ContextLines))
                    .Where(l => l.Text.Trim().Length > 0)
                    .Select(l => (l.Author == CrmAuthor.Client ? "Cliente: " : "Pontual: ") + Clean(l.Text));
                pairs.Add(new CommunicationExample
                {
                    ConversationId = conversationId,
                    ReplyFromEventId = reply[0].Id,
                    ReplyToEventId = reply[^1].Id,
                    Attendant = who,
                    Funnel = line.Funnel,
                    Contact = client.Select(c => c.Contact).LastOrDefault(c => c.Length > 0) ?? "",
                    Context = Tail(string.Join("\n", context), MaxContext),
                    ClientText = Tail(clientText, MaxClient),
                    ReplyText = Head(replyText, MaxReply),
                    ClientAt = client[^1].At,
                    At = reply[0].At,
                });
            }

            client.Clear();
            i = j;
        }

        return (pairs, open);
    }

    /// <summary>O nome de quem da equipe escreveu, se foi uma pessoa; nulo para sistema, fluxos, robôs e a própria IA.</summary>
    private static string? Person(Line line, List<(string CrmLines, string Name)> lineOwners)
    {
        if (line.Author != CrmAuthor.Team)
        {
            return null;
        }

        var sender = line.Sender.Trim();
        if (CrmAgent.Fold(sender) == "externo")
        {
            return lineOwners.FirstOrDefault(o => CrmAgent.HasLine(o.CrmLines, line.LineNumber)).Name;
        }

        return CrmAgent.IsPerson(sender) && !sender.StartsWith("FLUXO", StringComparison.OrdinalIgnoreCase)
            && !sender.Equals("Sistema", StringComparison.OrdinalIgnoreCase) ? sender : null;
    }

    private static bool Useful(string text) => text.Trim().Length > 0 && !Placeholder.IsMatch(text);

    private static string Clean(string text) => text.Replace("\r\n", "\n").Trim();

    /// <summary>Só vira exemplo o que ensina algo: o cliente disse mais que "ok"/"oi" e a atendente respondeu de verdade.</summary>
    public static bool Worth(string client, string reply)
    {
        var asked = QueryText(client);
        var clientWords = Words.Matches(asked).Count;
        // Resposta que é só link, valor solto ou código do banco não ensina a falar com o cliente.
        var replyWords = Words.Matches(Link.Replace(reply, " ")).Count(m => m.Value.Any(char.IsLetter));
        return replyWords >= 6 && (clientWords >= 4 || (asked.Contains('?') && clientWords >= 2));
    }

    private static readonly Regex Link = new(@"https?://\S+|www\.\S+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    /// <summary>Cumprimentos e confirmações soltas: não dizem do que o cliente precisa e atrapalham a busca.</summary>
    private static readonly HashSet<string> Small = new(StringComparer.Ordinal)
    {
        "oi", "oii", "oiii", "ola", "bom dia", "boa tarde", "boa noite", "tudo bem", "tudo bem e voce", "tudo otimo", "tudo sim",
        "ok", "okay", "blz", "beleza", "certo", "sim", "nao", "ta", "ta bom", "ta bem", "obrigado", "obrigada", "obg", "grato", "grata",
        "valeu", "show", "perfeito", "entendi", "aguardo", "ok obrigado", "ok obrigada", "bom dia tudo bem", "boa tarde tudo bem", "boa noite tudo bem",
        "ola bom dia", "ola boa tarde", "ola boa noite", "oi bom dia", "oi boa tarde", "oi boa noite", "oi tudo bem", "ola tudo bem",
    };

    /// <summary>
    /// O pedaço do texto do cliente que entra na busca: as últimas falas que dizem algo (sem "bom dia", "ok"...), até
    /// 300 caracteres. Vale igual para o que se procura e para o que se guarda.
    /// </summary>
    public static string QueryText(string clientText)
    {
        var lines = clientText.Replace("\r\n", "\n").Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Where(l => !Small.Contains(string.Join(' ', Words.Matches(CrmAgent.Fold(l)).Select(m => m.Value))))
            .TakeLast(3).ToList();
        var text = lines.Count > 0 ? string.Join("\n", lines) : clientText.Trim();
        return text.Length <= 300 ? text : text[^300..];
    }

    private static string Tail(string text, int max) => text.Length <= max ? text : "…" + text[^(max - 1)..];

    private static string Head(string text, int max) => text.Length <= max ? text : text[..(max - 1)] + "…";

    private static async Task PruneAsync(PontualDb db, CancellationToken ct)
    {
        var total = await db.CommunicationExamples.CountAsync(ct);
        if (total <= MaxStored)
        {
            return;
        }

        var cut = await db.CommunicationExamples.Where(x => x.Rating == Neutral).OrderBy(x => x.Id)
            .Skip(total - MaxStored - 1).Select(x => x.Id).FirstOrDefaultAsync(ct);
        await db.CommunicationExamples.Where(x => x.Rating == Neutral && x.Id <= cut).ExecuteDeleteAsync(ct);
        Invalidate();
    }

    /// <summary>Calcula o vetor dos pares que ainda não têm, até <paramref name="max"/> por vez. Roda no servidor, sem a IA paga.</summary>
    public static async Task<int> EmbedAsync(PontualDb db, TextEmbedder embedder, int max, CancellationToken ct)
    {
        var done = 0;
        while (done < max)
        {
            var batch = await db.CommunicationExamples.Where(x => x.VectorModel != TextEmbedder.ModelName)
                .OrderByDescending(x => x.Id).Take(Math.Min(200, max - done)).ToListAsync(ct);
            if (batch.Count == 0)
            {
                break;
            }

            foreach (var item in batch)
            {
                item.Vector = TextEmbedder.ToBytes(embedder.Embed(QueryText(item.ClientText)));
                item.VectorModel = TextEmbedder.ModelName;
            }

            await db.SaveChangesAsync(ct);
            done += batch.Count;
        }

        if (done > 0)
        {
            Invalidate();
        }

        return done;
    }


    // ---------------------------------------------------------------- busca

    private sealed record Cached(long Id, string ConversationId, string AttendantFold, int Rating, float[]? Vector, string[] Terms);

    private sealed record Snapshot(long Version, List<Cached> Items, HashSet<string> Won);

    private static readonly SemaphoreSlim CacheGate = new(1, 1);
    private static Snapshot? cache;
    private static long version;

    /// <summary>Avisa que a base mudou: a próxima busca relê os vetores.</summary>
    public static void Invalidate() => Interlocked.Increment(ref version);

    private static async Task<Snapshot> SnapshotAsync(PontualDb db, CancellationToken ct)
    {
        var wanted = Interlocked.Read(ref version);
        if (cache is { } ready && ready.Version == wanted)
        {
            return ready;
        }

        await CacheGate.WaitAsync(ct);
        try
        {
            if (cache is { } again && again.Version == wanted)
            {
                return again;
            }

            var rows = await db.CommunicationExamples.AsNoTracking().Where(x => x.Rating != Removed)
                .Select(x => new { x.Id, x.ConversationId, x.Attendant, x.Rating, x.Vector, x.VectorModel, x.ClientText }).ToListAsync(ct);
            var items = rows.Select(r => new Cached(r.Id, r.ConversationId, CrmAgent.Fold(r.Attendant), r.Rating,
                r.Vector is { Length: > 0 } && r.VectorModel == TextEmbedder.ModelName ? TextEmbedder.FromBytes(r.Vector) : null,
                Terms(r.ClientText))).ToList();
            var stages = await db.CrmOutcomes.AsNoTracking().Where(o => o.Stage != "").Select(o => new { o.ConversationId, o.Stage }).ToListAsync(ct);
            var won = stages.Where(s => CrmOutcomes.DefaultWonStages.Any(w => w.Equals(s.Stage.Trim(), StringComparison.OrdinalIgnoreCase)))
                .Select(s => s.ConversationId).ToHashSet();
            cache = new Snapshot(wanted, items, won);
            return cache;
        }
        finally
        {
            CacheGate.Release();
        }
    }

    private static string[] Terms(string text) =>
        [.. Words.Matches(CrmAgent.Fold(text)).Select(m => m.Value).Where(w => w.Length >= 4).Distinct()];

    /// <summary>Um exemplo achado: a nota de semelhança (0 a 1) e se a conversa fechou.</summary>
    public sealed record Hit(CommunicationExample Example, float Similarity, bool Won, bool SameAttendant);

    /// <summary>
    /// Os pares de sentido mais parecido com <paramref name="clientText"/>; os da mesma atendente, os marcados como bons e
    /// os de conversas que fecharam sobem um pouco. Um por conversa.
    /// </summary>
    public static async Task<(List<Hit> Hits, bool Semantic)> SearchAsync(
        PontualDb db, string clientText, string attendant, int count, float minimum, CancellationToken ct)
    {
        var query = clientText.Trim();
        if (query.Length == 0)
        {
            return ([], false);
        }

        var snapshot = await SnapshotAsync(db, ct);
        var embedder = TextEmbedder.Shared;
        var vector = embedder is null || !snapshot.Items.Any(i => i.Vector is not null) ? null : embedder.Embed(QueryText(query));
        var terms = vector is null ? Terms(query) : [];
        var me = CrmAgent.Fold(attendant);

        var scored = new List<(Cached Item, float Similarity, float Score)>();
        foreach (var item in snapshot.Items)
        {
            float similarity;
            if (vector is not null)
            {
                if (item.Vector is null)
                {
                    continue;
                }

                similarity = TextEmbedder.Similarity(vector, item.Vector);
            }
            else
            {
                var shared = item.Terms.Count(t => terms.Contains(t));
                similarity = shared == 0 ? 0 : 0.80f + 0.20f * shared / (float)Math.Sqrt(Math.Max(1, terms.Length) * Math.Max(1, item.Terms.Length));
            }

            if (similarity < minimum)
            {
                continue;
            }

            var score = similarity
                + (me.Length > 0 && SameName(me, item.AttendantFold) ? 0.006f : 0)
                + (item.Rating == Good ? 0.01f : 0)
                + (snapshot.Won.Contains(item.ConversationId) ? 0.004f : 0);
            scored.Add((item, similarity, score));
        }

        var chosen = scored.OrderByDescending(s => s.Score)
            .DistinctBy(s => s.Item.ConversationId)
            .Take(count).ToList();
        var ids = chosen.Select(c => c.Item.Id).ToList();
        var rows = await db.CommunicationExamples.AsNoTracking().Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var hits = chosen.Where(c => rows.ContainsKey(c.Item.Id))
            .Select(c => new Hit(rows[c.Item.Id], c.Similarity, snapshot.Won.Contains(c.Item.ConversationId), me.Length > 0 && SameName(me, c.Item.AttendantFold)))
            .ToList();
        return (hits, vector is not null);
    }

    /// <summary>Um nome é o outro ou o começo dele ("kamila" e "kamila oliveira borges").</summary>
    internal static bool SameName(string a, string b) =>
        a.Length > 0 && b.Length > 0 && (a == b || a.StartsWith(b + " ", StringComparison.Ordinal) || b.StartsWith(a + " ", StringComparison.Ordinal));

    /// <summary>
    /// O bloco que vai para a IA junto da conversa, quando ela escreve a um cliente: os pares reais mais parecidos.
    /// Vazio se a base ainda não tem nada parecido o bastante (nesse caso a IA segue só o manual e o perfil).
    /// </summary>
    public static async Task<string> PromptAsync(PontualDb db, string attendant, string clientText, CancellationToken ct, string? skipConversation = null)
    {
        List<Hit> hits;
        try
        {
            (hits, _) = await SearchAsync(db, clientText, attendant, PromptCount + 1, MinSimilarity, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // A busca nunca impede a resposta: sem exemplos, a IA segue o manual.
            return "";
        }

        hits = [.. hits.Where(h => h.Example.ConversationId != skipConversation).Take(PromptCount)];
        if (hits.Count == 0)
        {
            return "";
        }

        var text = new StringBuilder("\n\n<exemplos_reais>\n")
            .Append("Atendimentos reais da Pontual com cliente em situação parecida com esta, e o que a atendente respondeu de verdade (o texto como foi enviado, sem retoque), achados pelo sentido do que o cliente escreveu. ")
            .Append("Use-os como o manual de comunicação pede: para calibrar a forma (tamanho, ordem, tom, como explica e como leva ao próximo passo). ")
            .Append("Os marcados \"desta atendente\" mostram a voz dela e valem mais; \"fechou\" quer dizer que aquele atendimento virou venda. ")
            .Append("São respostas reais e nem todas são modelo: aproveite o que funciona e ignore o que contraria o manual (resposta seca, sem explicação, cobrando o cliente ou sem próximo passo). ")
            .Append("Não copie fatos deles: valor, taxa, prazo, banco e situação eram de outro cliente e de outro dia, e o que vale para este cliente vem da conversa atual e da base. ")
            .Append("Nome, CPF, telefone e dados que aparecem aqui são de outros clientes: nunca os use nesta resposta.\n");
        var n = 1;
        foreach (var hit in hits)
        {
            var x = hit.Example;
            var local = TimeZoneInfo.ConvertTimeFromUtc(x.At, AssistantPrompt.BrazilTime);
            text.Append("\n[exemplo ").Append(n++).Append(" | ").Append(x.Attendant.Length > 0 ? x.Attendant : "equipe")
                .Append(hit.SameAttendant ? " (desta atendente)" : "")
                .Append(hit.Won ? " | fechou" : "")
                .Append(x.Rating == Good ? " | marcado como bom" : "")
                .Append(" | ").Append(local.ToString("dd/MM", CultureInfo.InvariantCulture)).Append("]\n");
            if (x.Context.Length > 0)
            {
                text.Append("Antes:\n").Append(x.Context).Append('\n');
            }

            text.Append("Cliente:\n").Append(x.ClientText).Append("\nResposta da atendente:\n").Append(x.ReplyText).Append('\n');
        }

        return text.Append("</exemplos_reais>").ToString();
    }

    /// <summary>
    /// A análise diária avaliou uma mensagem da atendente (o número do aviso do CRM): o par que a contém fica marcado
    /// como bom ou sai dos exemplos. Uma avaliação feita na Central Neural por uma pessoa não é trocada pela da IA.
    /// </summary>
    public static async Task<int> RateFromAnalysisAsync(PontualDb db, IEnumerable<(long EventId, int Rating, string Note)> ratings, CancellationToken ct)
    {
        var changed = 0;
        foreach (var (eventId, rating, note) in ratings)
        {
            var item = await db.CommunicationExamples.FirstOrDefaultAsync(x => x.ReplyFromEventId <= eventId && x.ReplyToEventId >= eventId, ct);
            if (item is null || item.RatedBy.Length > 0 && item.RatedBy != AnalysisRater)
            {
                continue;
            }

            item.Rating = rating;
            item.Note = note.Length > 300 ? note[..300] : note;
            item.RatedBy = AnalysisRater;
            changed++;
        }

        if (changed > 0)
        {
            Invalidate();
        }

        return changed;
    }

    public const string AnalysisRater = "análise diária";
}

/// <summary>Colhe os exemplos reais do CRM e calcula os vetores da busca, a cada 30 minutos. Não usa a IA paga.</summary>
public sealed class CommunicationExamplesWorker(IServiceProvider services, ILogger<CommunicationExamplesWorker> logger, TimeProvider time) : BackgroundService
{
    private static readonly TimeSpan FirstWait = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan Every = TimeSpan.FromMinutes(30);
    private const int EmbedPerRound = 6_000;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(FirstWait, stoppingToken);
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await using var scope = services.CreateAsyncScope();
                    var db = scope.ServiceProvider.GetRequiredService<PontualDb>();
                    var added = await CommunicationExamples.HarvestAsync(db, time.GetUtcNow().UtcDateTime, stoppingToken);
                    var embedded = TextEmbedder.Shared is { } embedder
                        ? await Task.Run(() => CommunicationExamples.EmbedAsync(db, embedder, EmbedPerRound, stoppingToken), stoppingToken)
                        : 0;
                    if (added + embedded > 0)
                    {
                        logger.LogInformation("Exemplos reais de comunicação: {Added} novos, {Embedded} vetores calculados.", added, embedded);
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogWarning(ex, "A colheita dos exemplos reais parou nesta rodada; tenta de novo na próxima.");
                }

                await Task.Delay(Every, stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Servidor encerrando.
        }
    }
}
