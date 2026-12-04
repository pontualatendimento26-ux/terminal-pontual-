using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Pontual.Server.Assistant;
using Pontual.Server.Data;

namespace Pontual.Server.Rh;

/// <summary>O que uma atendente faz bem, como a análise da Central registrou. O nome vai junto (decisão do dono).</summary>
public sealed record RhStrengths(string Name, IReadOnlyList<string> Strengths, string Profile, DateTime? UpdatedAt);

public sealed record RhKnowledgeHit(Guid Id, string Kind, string Title, string Bank, int Part, int Parts, string Snippet);

public sealed record RhKnowledgeItem(Guid Id, string Kind, string Title, string Bank, string Content);

/// <summary>Um atendimento real disponível como caso. O <see cref="Id"/> é um código derivado: não é o número da conversa no CRM.</summary>
public sealed record RhCaseSummary(string Id, int Lines, int ClientLines, int AttendantLines, int Days);

/// <summary>O caso já sem dados pessoais (ver <see cref="Anonymizer"/>).</summary>
public sealed record RhCase(string Id, int Lines, string Text);

public sealed record RhStatus(int Attendants, int Strengths, int Knowledge, int Cases);

/// <summary>Uma atendente como a Central conhece. O <see cref="Id"/> é um código derivado do nome (não é o número do computador).</summary>
public sealed record RhAttendant(string Id, string Name, DateTime? ProfileUpdatedAt, int ProfileVersions);

/// <summary>A leitura de comportamento que a análise da Central escreveu numa data: os campos do perfil, como texto.</summary>
public sealed record RhBehavior(
    DateTime At, string Model, string Summary, string Service, string Style, string Experience,
    IReadOnlyList<string> Strengths, IReadOnlyList<string> Difficulties, IReadOnlyList<string> Recommendations, IReadOnlyList<string> Topics,
    int MessagesAnalyzed, int WhatsAppAnalyzed, int CrmAnalyzed);

/// <summary>
/// Um atendimento da atendente no período. <see cref="CaseId"/> abre o texto anônimo em <c>/rh/cases/{id}</c>.
/// <see cref="Effective"/> vem da etapa do cartão do cliente no CRM (<see cref="Stage"/>): Ganho = verdadeiro,
/// Perdido = falso, outra etapa, sem cartão ou ainda não conferido = nulo.
/// </summary>
public sealed record RhService(string CaseId, DateOnly Day, int Lines, int ClientLines, int AttendantLines, bool? Effective, string Stage);

/// <summary>Um atendimento com o desfecho e quem conduziu. <see cref="AttendantId"/> nulo = quem conduziu não é atendente cadastrada na Central.</summary>
public sealed record RhOutcome(string CaseId, string? AttendantId, string AttendantName, DateOnly Day, string Stage, bool? Effective, DateTime? StageSeenAt);

/// <summary>A produção de uma atendente no período, contada pelos desfechos: quantos atendimentos, quantos fecharam, quantos se perderam.</summary>
public sealed record RhProduction(string? AttendantId, string AttendantName, int Services, int Won, int Lost, int Open);

public sealed record RhOutcomes(IReadOnlyList<RhOutcome> Items, int Total, IReadOnlyList<RhProduction> Production, DateTime? CheckedThrough);

public sealed record RhServices(IReadOnlyList<RhService> Items, int Total, bool EfficacyAvailable, string EfficacyNote);

/// <summary>
/// A porta entre o Agente RH e a Central Neural (a linha "api" do mapa). O agente só enxerga a Central por aqui:
/// os pontos fortes de cada atendente, o conhecimento da base e os atendimentos reais, estes sempre anônimos.
/// É só leitura e não chama a IA.
/// </summary>
public interface IRhCentral
{
    Task<RhStatus> StatusAsync(CancellationToken ct);
    Task<IReadOnlyList<RhStrengths>> StrengthsAsync(CancellationToken ct);
    Task<IReadOnlyList<RhKnowledgeHit>> SearchKnowledgeAsync(string query, int max, CancellationToken ct);
    Task<RhKnowledgeItem?> KnowledgeAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<RhCaseSummary>> CasesAsync(int max, CancellationToken ct);
    Task<RhCase?> CaseAsync(string id, CancellationToken ct);
    Task<IReadOnlyList<RhAttendant>> AttendantsAsync(CancellationToken ct);
    /// <summary>Nulo = atendente não encontrada. As datas são dias de Brasília, as duas inclusive.</summary>
    Task<IReadOnlyList<RhBehavior>?> BehaviorAsync(string attendantId, DateOnly from, DateOnly to, CancellationToken ct);
    Task<RhServices?> ServicesAsync(string attendantId, DateOnly from, DateOnly to, int max, CancellationToken ct);
    /// <summary><paramref name="result"/>: "won", "lost", "open" ou "all". O período vale pela última mensagem do atendimento.</summary>
    Task<RhOutcomes> OutcomesAsync(DateOnly from, DateOnly to, string result, int max, CancellationToken ct);
    /// <summary>
    /// Os atendimentos do período que fecharam e os que se perderam, com o texto anônimo (os mais recentes primeiro,
    /// até <paramref name="perGroup"/> de cada). Só entram os que ainda têm as mensagens na Central (30 dias).
    /// </summary>
    Task<RhSample> SampleAsync(DateOnly from, DateOnly to, int perGroup, CancellationToken ct);
}

/// <summary>Um atendimento lido pelo motor de persona: o caso anônimo e se fechou (verdadeiro) ou se perdeu (falso).</summary>
public sealed record RhLabeledCase(string Id, bool Won, string Text);

/// <summary>A amostra do motor e quantos havia no período ao todo (com texto), antes do corte.</summary>
public sealed record RhSample(IReadOnlyList<RhLabeledCase> Cases, int WonAvailable, int LostAvailable, IReadOnlyList<string> WonStages);

public sealed class RhCentral(PontualDb db) : IRhCentral
{
    /// <summary>
    /// A versão do contrato de saída da análise (docs/central-rh/contrato-analise.md). Campo novo não muda o número;
    /// tirar, renomear ou mudar o sentido de um campo muda.
    /// </summary>
    public const string Contract = "rh-analise/1";

    /// <summary>Uma conversa só vira caso se o cliente e a equipe escreveram pelo menos isto cada um.</summary>
    public const int MinLinesEach = 2;

    private const int MaxLines = 150;
    private const int MaxLineChars = 1500;
    private const int SnippetChars = 240;

    public async Task<RhStatus> StatusAsync(CancellationToken ct)
    {
        var strengths = await StrengthsAsync(ct);
        return new RhStatus(
            strengths.Count,
            strengths.Sum(s => s.Strengths.Count),
            await Knowledge().CountAsync(ct),
            (await ConversationsAsync(ct)).Count);
    }

    public async Task<IReadOnlyList<RhStrengths>> StrengthsAsync(CancellationToken ct)
    {
        var settings = await db.TextSettings.AsNoTracking().ToDictionaryAsync(s => s.Key, s => s.Value, ct);
        var sources = await IdealAttendant.SourcesAsync(db, settings, ct);
        return [.. sources.Select(s => new RhStrengths(s.Name, s.Strengths, s.Text, s.UpdatedAt))];
    }

    // O que é "só para atendentes" na base (logins, senhas) fica de fora: o agente escreve material que candidatos vão ler.
    private IQueryable<AssistantScript> Knowledge() =>
        db.AssistantScripts.AsNoTracking().Where(s => s.Enabled && !s.StaffOnly && s.Content != "");

    public async Task<IReadOnlyList<RhKnowledgeHit>> SearchKnowledgeAsync(string query, int max, CancellationToken ct)
    {
        if (query.Trim().Length < 2)
        {
            return [];
        }

        var items = await Knowledge().ToListAsync(ct);
        return [.. KnowledgeText.Search(items, query, Math.Clamp(max, 1, 40), SnippetChars)
            .Select(h => new RhKnowledgeHit(h.Item.Id, h.Item.Kind, h.Item.Title, h.Item.Bank, h.Part, h.Parts, h.Snippet))];
    }

    public async Task<RhKnowledgeItem?> KnowledgeAsync(Guid id, CancellationToken ct)
    {
        var item = await Knowledge().FirstOrDefaultAsync(s => s.Id == id, ct);
        return item is null ? null : new RhKnowledgeItem(item.Id, item.Kind, item.Title, item.Bank, item.Content);
    }

    private sealed record Conversation(string Id, int Client, int Team, DateTime First, DateTime Last);

    /// <summary>As conversas do CRM que servem de caso, da mais recente para a mais antiga.</summary>
    private async Task<List<Conversation>> ConversationsAsync(CancellationToken ct)
    {
        var all = await db.CrmEvents.AsNoTracking()
            .Where(e => e.ConversationId != "" && e.Text != "")
            .GroupBy(e => e.ConversationId)
            .Select(g => new
            {
                Id = g.Key,
                Client = g.Sum(e => e.Author == CrmAuthor.Client ? 1 : 0),
                Team = g.Sum(e => e.Author == CrmAuthor.Team ? 1 : 0),
                First = g.Min(e => e.At),
                Last = g.Max(e => e.At),
            })
            .ToListAsync(ct);
        return [.. all.Where(c => c.Client >= MinLinesEach && c.Team >= MinLinesEach)
            .OrderByDescending(c => c.Last)
            .Select(c => new Conversation(c.Id, c.Client, c.Team, c.First, c.Last))];
    }

    /// <summary>O código do caso: derivado do número da conversa, mas sem dar para voltar a ele.</summary>
    private static string CaseId(string conversationId) =>
        "caso-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("rh|" + conversationId)))[..12].ToLowerInvariant();

    public async Task<IReadOnlyList<RhCaseSummary>> CasesAsync(int max, CancellationToken ct)
    {
        var recent = (await ConversationsAsync(ct)).Take(Math.Clamp(max, 1, 200));
        return [.. recent.Select(c => new RhCaseSummary(
            CaseId(c.Id), c.Client + c.Team, c.Client, c.Team, (Local(c.Last).Date - Local(c.First).Date).Days + 1))];
    }

    public async Task<RhCase?> CaseAsync(string id, CancellationToken ct)
    {
        var conversationId = (await ConversationsAsync(ct)).Select(c => c.Id).FirstOrDefault(c => CaseId(c) == id);
        return conversationId is null ? null : await CaseTextAsync(conversationId, id, ct);
    }

    private async Task<RhCase?> CaseTextAsync(string conversationId, string id, CancellationToken ct)
    {
        var rows = await db.CrmEvents.AsNoTracking()
            .Where(e => e.ConversationId == conversationId && e.Text != "")
            .OrderBy(e => e.Id)
            .Select(e => new { e.At, e.Author, e.Text, e.Contact, e.Sender })
            .Take(MaxLines)
            .ToListAsync(ct);
        if (rows.Count == 0)
        {
            return null;
        }

        // Os nomes que a Central conhece saem do texto: o contato no CRM, quem digitou e as atendentes cadastradas.
        var clients = rows.Select(r => r.Contact).Where(n => n.Length > 0).Distinct().ToList();
        var staff = rows.Select(r => r.Sender).Where(n => n.Length > 0).Distinct()
            .Concat(await db.Devices.AsNoTracking().Where(d => d.AttendantName != null && d.AttendantName != "").Select(d => d.AttendantName!).ToListAsync(ct))
            .Concat(await db.Admins.AsNoTracking().Select(a => a.Name).ToListAsync(ct))
            .ToList();

        var text = new StringBuilder();
        var firstDay = Local(rows[0].At).Date;
        foreach (var row in rows)
        {
            // Dia contado a partir do começo da conversa, sem a data real.
            var local = Local(row.At);
            var said = row.Text.Length > MaxLineChars ? row.Text[..MaxLineChars] + " […]" : row.Text;
            text.Append("[dia ").Append((local.Date - firstDay).Days + 1).Append(' ').Append(local.ToString("HH:mm", CultureInfo.InvariantCulture)).Append("] ")
                .Append(row.Author == CrmAuthor.Client ? "Cliente" : "Atendente").Append(": ")
                .Append(Anonymizer.Clean(said, clients, staff)).Append('\n');
        }

        return new RhCase(id, rows.Count, text.ToString().TrimEnd());
    }

    /// <summary>De onde vem o desfecho, dito em cada resposta para ninguém ler mais do que ele diz.</summary>
    public const string EfficacyNote =
        "O campo effective vem da etapa do cartão do cliente no funil do CRM: Ganho e as etapas depois do sim do cliente (Aguardando Digitação, Digitação, Pen. Assinatura, Cip; a lista é configurável) = true, Perdido = false; outra etapa, cliente sem cartão ou atendimento ainda não conferido = null. A etapa é marcada pela equipe no CRM. A Central não recebe o valor nem o pagamento da proposta.";

    public const string NoEfficacyNote =
        "A Central ainda não conferiu no CRM a etapa de nenhum atendimento (a ligação com o CRM pode estar desligada). O campo effective vem nulo.";

    private sealed record Person(string Id, string Name, string Folded, List<Guid> Devices);

    private static string AttendantId(string folded) =>
        "atd-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("rh-atendente|" + folded)))[..12].ToLowerInvariant();

    /// <summary>As atendentes com máquina aprovada: computador e celular com o mesmo nome são uma pessoa só.</summary>
    private async Task<List<Person>> PeopleAsync(CancellationToken ct)
    {
        var devices = await db.Devices.AsNoTracking()
            .Where(d => d.Approved && d.AttendantName != null && d.AttendantName != "")
            .OrderBy(d => d.CreatedAt)
            .Select(d => new { d.Id, Name = d.AttendantName! })
            .ToListAsync(ct);
        var people = new List<Person>();
        foreach (var device in devices)
        {
            var folded = CrmAgent.Fold(device.Name);
            if (folded.Length == 0)
            {
                continue;
            }

            var person = people.FirstOrDefault(p => p.Folded == folded);
            if (person is null)
            {
                people.Add(person = new Person(AttendantId(folded), device.Name.Trim(), folded, []));
            }

            person.Devices.Add(device.Id);
        }

        return [.. people.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)];
    }

    public async Task<IReadOnlyList<RhAttendant>> AttendantsAsync(CancellationToken ct)
    {
        var people = await PeopleAsync(ct);
        var history = await db.AttendantInsightHistory.AsNoTracking()
            .GroupBy(s => s.DeviceId)
            .Select(g => new { DeviceId = g.Key, Count = g.Count(), Last = g.Max(s => s.At) })
            .ToListAsync(ct);
        return [.. people.Select(p =>
        {
            var mine = history.Where(h => p.Devices.Contains(h.DeviceId)).ToList();
            return new RhAttendant(p.Id, p.Name, mine.Count == 0 ? null : mine.Max(h => h.Last), mine.Sum(h => h.Count));
        })];
    }

    /// <summary>O período em UTC: do começo do primeiro dia ao fim do último, na hora de Brasília.</summary>
    private static (DateTime From, DateTime Until) Range(DateOnly from, DateOnly to) =>
        (TimeZoneInfo.ConvertTimeToUtc(from.ToDateTime(TimeOnly.MinValue), AssistantPrompt.BrazilTime),
         TimeZoneInfo.ConvertTimeToUtc(to.AddDays(1).ToDateTime(TimeOnly.MinValue), AssistantPrompt.BrazilTime));

    public async Task<IReadOnlyList<RhBehavior>?> BehaviorAsync(string attendantId, DateOnly from, DateOnly to, CancellationToken ct)
    {
        var person = (await PeopleAsync(ct)).FirstOrDefault(p => p.Id == attendantId);
        if (person is null)
        {
            return null;
        }

        var (start, until) = Range(from, to);
        var rows = await db.AttendantInsightHistory.AsNoTracking()
            .Where(s => person.Devices.Contains(s.DeviceId) && s.At >= start && s.At < until && s.ProfileJson != "")
            .OrderBy(s => s.At)
            .ToListAsync(ct);

        var result = new List<RhBehavior>();
        foreach (var row in rows)
        {
            try
            {
                using var json = System.Text.Json.JsonDocument.Parse(row.ProfileJson);
                var root = json.RootElement;
                // A análise já é instruída a não copiar dado de cliente; o anonimizador passa de novo por garantia.
                string Text(string name) => root.TryGetProperty(name, out var value) && value.ValueKind == System.Text.Json.JsonValueKind.String
                    ? Anonymizer.Clean(value.GetString() ?? "") : "";
                List<string> List(string name) => root.TryGetProperty(name, out var value) && value.ValueKind == System.Text.Json.JsonValueKind.Array
                    ? [.. value.EnumerateArray().Where(v => v.ValueKind == System.Text.Json.JsonValueKind.String).Select(v => Anonymizer.Clean(v.GetString() ?? "")).Where(v => v.Length > 0)]
                    : [];
                result.Add(new RhBehavior(
                    row.At, row.Model, Text("resumo"), Text("atendimento"), Text("estilo"), Text("experiencia"),
                    List("pontos_fortes"), List("dificuldades"), List("recomendacoes"), List("temas"),
                    row.MessagesAnalyzed, row.WhatsAppAnalyzed, row.CrmAnalyzed));
            }
            catch (System.Text.Json.JsonException)
            {
                // Perfil gravado em formato quebrado não entra; os outros seguem.
            }
        }

        return result;
    }

    public async Task<RhServices?> ServicesAsync(string attendantId, DateOnly from, DateOnly to, int max, CancellationToken ct)
    {
        var people = await PeopleAsync(ct);
        var person = people.FirstOrDefault(p => p.Id == attendantId);
        if (person is null)
        {
            return null;
        }

        // Mesmo critério da análise: o nome de quem digitou no CRM começa pelo nome da atendente na Central.
        var names = people.Select(p => (Id: p.Devices[0], Name: p.Folded)).ToList();
        var (start, until) = Range(from, to);
        var written = await db.CrmEvents.AsNoTracking()
            .Where(e => e.Author == CrmAuthor.Team && e.Sender != "" && e.ConversationId != "" && e.Text != "" && e.At >= start && e.At < until)
            .Select(e => new { e.ConversationId, e.Sender })
            .ToListAsync(ct);
        var owners = new Dictionary<string, bool>(StringComparer.Ordinal);
        var mine = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var e in written)
        {
            if (!owners.TryGetValue(e.Sender, out var isMine))
            {
                owners[e.Sender] = isMine = CrmLearning.OwnerOf(CrmAgent.Fold(e.Sender), names) == person.Devices[0];
            }

            if (isMine)
            {
                mine[e.ConversationId] = mine.GetValueOrDefault(e.ConversationId) + 1;
            }
        }

        // Só as conversas que também existem como caso (cliente e equipe escreveram), para o código abrir em /rh/cases/{id}.
        var found = (await ConversationsAsync(ct)).Where(c => mine.ContainsKey(c.Id)).ToList();
        var shown = found.Take(Math.Clamp(max, 1, 500)).ToList();
        var shownIds = shown.Select(c => c.Id).ToList();
        var stages = await db.CrmOutcomes.AsNoTracking().Where(o => shownIds.Contains(o.ConversationId)).ToDictionaryAsync(o => o.ConversationId, o => o.Stage, ct);
        var won = await CrmOutcomes.WonStagesAsync(db, ct);
        var items = shown
            .Select(c => new RhService(
                CaseId(c.Id), DateOnly.FromDateTime(Local(c.First)), c.Client + c.Team, c.Client, mine[c.Id],
                CrmOutcomes.Effective(stages.GetValueOrDefault(c.Id, ""), won), stages.GetValueOrDefault(c.Id, "")))
            .ToList();
        var available = await db.CrmOutcomes.AsNoTracking().AnyAsync(o => o.Stage != "", ct);
        return new RhServices(items, found.Count, available, available ? EfficacyNote : NoEfficacyNote);
    }

    public async Task<RhOutcomes> OutcomesAsync(DateOnly from, DateOnly to, string result, int max, CancellationToken ct)
    {
        var (start, until) = Range(from, to);
        var rows = await db.CrmOutcomes.AsNoTracking().Where(o => o.LastAt >= start && o.LastAt < until).OrderByDescending(o => o.LastAt).ToListAsync(ct);
        var people = await PeopleAsync(ct);
        var names = people.Select(p => (Id: p.Devices[0], Name: p.Folded)).ToList();
        var owners = new Dictionary<string, Person?>(StringComparer.Ordinal);
        Person? Owner(string sender)
        {
            if (!owners.TryGetValue(sender, out var person))
            {
                var device = sender.Length == 0 ? null : CrmLearning.OwnerOf(CrmAgent.Fold(sender), names);
                owners[sender] = person = device is null ? null : people.First(p => p.Devices[0] == device);
            }

            return person;
        }

        var wonStages = await CrmOutcomes.WonStagesAsync(db, ct);
        var all = rows.Select(o => (Outcome: o, Person: Owner(o.Sender), Effective: CrmOutcomes.Effective(o.Stage, wonStages))).ToList();
        var production = all
            .GroupBy(r => r.Person?.Id)
            .Select(g => new RhProduction(
                g.Key, g.First().Person?.Name ?? "", g.Count(), g.Count(r => r.Effective == true), g.Count(r => r.Effective == false), g.Count(r => r.Effective is null)))
            .OrderBy(p => p.AttendantId is null).ThenBy(p => p.AttendantName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var wanted = all.Where(r => result switch
        {
            "won" => r.Effective == true,
            "lost" => r.Effective == false,
            "open" => r.Effective is null,
            _ => true,
        }).ToList();
        var items = wanted.Take(Math.Clamp(max, 1, 1000))
            .Select(r => new RhOutcome(
                CaseId(r.Outcome.ConversationId), r.Person?.Id, r.Person?.Name ?? "", DateOnly.FromDateTime(Local(r.Outcome.LastAt)),
                r.Outcome.Stage, r.Effective, r.Outcome.StageSince))
            .ToList();
        return new RhOutcomes(items, wanted.Count, production, rows.Count == 0 ? null : rows.Max(o => o.CheckedAt));
    }

    public async Task<RhSample> SampleAsync(DateOnly from, DateOnly to, int perGroup, CancellationToken ct)
    {
        var (start, until) = Range(from, to);
        var won = await CrmOutcomes.WonStagesAsync(db, ct);
        var withText = (await ConversationsAsync(ct)).Select(c => c.Id).ToHashSet(StringComparer.Ordinal);
        var rows = (await db.CrmOutcomes.AsNoTracking()
                .Where(o => o.LastAt >= start && o.LastAt < until && o.Stage != "")
                .OrderByDescending(o => o.LastAt)
                .Select(o => new { o.ConversationId, o.Stage })
                .ToListAsync(ct))
            .Where(o => withText.Contains(o.ConversationId))
            .Select(o => (o.ConversationId, Effective: CrmOutcomes.Effective(o.Stage, won)))
            .Where(o => o.Effective is not null)
            .ToList();

        var cases = new List<RhLabeledCase>();
        foreach (var group in new[] { true, false })
        {
            foreach (var row in rows.Where(r => r.Effective == group).Take(Math.Clamp(perGroup, 1, 100)))
            {
                if (await CaseTextAsync(row.ConversationId, CaseId(row.ConversationId), ct) is { } found && found.Text.Length > 0)
                {
                    cases.Add(new RhLabeledCase(found.Id, group, found.Text));
                }
            }
        }

        return new RhSample(cases, rows.Count(r => r.Effective == true), rows.Count(r => r.Effective == false), [.. won.Order(StringComparer.Ordinal)]);
    }

    private static DateTime Local(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), AssistantPrompt.BrazilTime);
}
