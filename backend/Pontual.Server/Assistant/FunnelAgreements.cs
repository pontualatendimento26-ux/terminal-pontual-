using System.Globalization;
using System.Text.RegularExpressions;
using Pontual.Server.Data;

namespace Pontual.Server.Assistant;

/// <summary>
/// O convênio do cliente no funil (pedido do dono em 03/12/2026: "identifique se o cliente é INSS, SIAPE, Exército,
/// CLT, FGTS e todos os convênios e governos"). Duas coisas: o TIPO pelas palavras do convênio ("aposentado",
/// "exército", "prefeitura"…), sem custo e antes da IA; e o NOME exato do convênio quando o cliente diz
/// ("Prefeitura de Anápolis", "Governo de Goiás", "Marinha").
/// </summary>
public static partial class FunnelAgent
{
    public const int MaxKeywords = 2_000;

    /// <summary>Um tipo pronto para criar com um clique na aba.</summary>
    public sealed record Preset(string Name, string Description, string Keywords, string Steps, string Greeting, bool Unknown = false);

    public const string UnknownPreset = "Não disse o convênio";

    /// <summary>Os tipos por convênio que a aba cria prontos (dá para editar tudo depois).</summary>
    public static readonly IReadOnlyList<Preset> Presets =
    [
        new("INSS", "Aposentado ou pensionista do INSS (inclui LOAS/BPC).",
            "inss\nmeu inss\nloas\nbpc\naposentado\naposentada\naposentadoria\npensionista\npensão\nbenefício",
            "1. Confirmar se é aposentado(a) ou pensionista do INSS\n2. Pedir o CPF e consultar a margem\n3. Simular e mandar a proposta\n4. Pedir os documentos\n5. Digitar a proposta",
            "Olá, {nome}! Tudo bem? 😊 Aqui é da Pontual. Vi que você quer saber do consignado do INSS. Me passa o seu CPF que eu já consulto as opções pra você?"),
        new("SIAPE", "Servidor público federal, aposentado ou pensionista do governo federal (SIAPE).",
            "siape\nsigepe\nservidor federal\nservidora federal\nfuncionário federal\ngoverno federal\nuniversidade federal\ninstituto federal\npolícia federal\npolícia rodoviária federal\nprf\nreceita federal\nfederal",
            "1. Confirmar o órgão federal\n2. Pedir o CPF e consultar a margem no SIAPE\n3. Simular e mandar a proposta\n4. Pedir os documentos\n5. Digitar a proposta",
            "Olá, {nome}! Tudo bem? 😊 Aqui é da Pontual. Vi que você é servidor(a) federal. Me passa o seu CPF que eu já consulto a sua margem no SIAPE?"),
        new("Forças Armadas", "Militar do Exército, da Marinha ou da Aeronáutica (ativa, reserva, reformado ou pensionista).",
            "exército\nmarinha\naeronáutica\nforças armadas\nfab\nmilitar do exército\nmilitar\nreformado",
            "1. Confirmar a força (Exército, Marinha ou Aeronáutica) e se é da ativa, reserva ou pensionista\n2. Pedir o CPF e o contracheque\n3. Simular e mandar a proposta\n4. Pedir os documentos\n5. Digitar a proposta",
            "Olá, {nome}! Tudo bem? 😊 Aqui é da Pontual. Vi que você é das Forças Armadas. Você é da ativa, da reserva ou pensionista?"),
        new("CLT", "Trabalhador de carteira assinada (consignado privado, Crédito do Trabalhador).",
            "clt\ncarteira assinada\nconsignado privado\ncrédito do trabalhador\nconsignado clt\nempresa privada\nregistrado em carteira\ntrabalhador",
            "1. Confirmar que trabalha de carteira assinada e há quanto tempo\n2. Pedir o CPF e consultar\n3. Simular e mandar a proposta\n4. Pedir os documentos\n5. Digitar a proposta",
            "Olá, {nome}! Tudo bem? 😊 Aqui é da Pontual. Vi que você quer saber do consignado para quem trabalha de carteira assinada. Me passa o seu CPF que eu já consulto pra você?"),
        new("FGTS", "Antecipação do saque-aniversário do FGTS.",
            "fgts\nsaque aniversário\nsaque-aniversário\nfundo de garantia\nantecipação do saque",
            "1. Confirmar se o saque-aniversário está ativado no app do FGTS\n2. Pedir para autorizar o banco no app\n3. Pedir o CPF e simular\n4. Mandar a proposta\n5. Digitar a proposta",
            "Olá, {nome}! Tudo bem? 😊 Aqui é da Pontual. Vi que você quer antecipar o saque-aniversário do FGTS. Você já ativou o saque-aniversário no app do FGTS?"),
        new("Governo do estado", "Servidor estadual, aposentado ou pensionista de um governo de estado (inclui Polícia Militar, Polícia Civil, Bombeiros e professores da rede estadual).",
            "governo do estado\ngoverno estadual\nservidor estadual\nservidora estadual\nfuncionário do estado\npolícia militar\npolicial militar\npolícia civil\nbombeiro\npm\nseduc\nsecretaria de estado\nrede estadual\nprofessor do estado\nprofessora do estado\ngdf\ngoverno do distrito federal\ndistrito federal\ngov\nestadual",
            "1. Confirmar o estado e o órgão\n2. Pedir o CPF e o contracheque\n3. Simular e mandar a proposta\n4. Pedir os documentos\n5. Digitar a proposta",
            "Olá, {nome}! Tudo bem? 😊 Aqui é da Pontual. Vi que você é servidor(a) do estado. Me passa o seu CPF que eu já consulto a sua margem?"),
        new("Prefeitura", "Servidor municipal, aposentado ou pensionista de uma prefeitura ou da previdência municipal.",
            "prefeitura\nservidor municipal\nservidora municipal\nfuncionário da prefeitura\nrede municipal\nprofessor municipal\nprofessora municipal\nguarda municipal\nprevidência municipal\nmunicipal\nmunicípio",
            "1. Confirmar a prefeitura e o cargo\n2. Pedir o CPF e o contracheque\n3. Simular e mandar a proposta\n4. Pedir os documentos\n5. Digitar a proposta",
            "Olá, {nome}! Tudo bem? 😊 Aqui é da Pontual. Vi que você é servidor(a) da prefeitura. Me passa o seu CPF que eu já consulto a sua margem?"),
        new("Tribunais e outros órgãos", "Servidor de tribunal, câmara, assembleia, senado, ministério público ou defensoria.",
            "tribunal\ntj\ntrt\ntre\ntrf\nassembleia\nassembleia legislativa\ncâmara municipal\ncâmara dos deputados\nsenado\nministério público\nmpdft\njudiciário\ndefensoria",
            "1. Confirmar o órgão\n2. Pedir o CPF e o contracheque\n3. Simular e mandar a proposta\n4. Pedir os documentos\n5. Digitar a proposta",
            "Olá, {nome}! Tudo bem? 😊 Aqui é da Pontual. Vi que você é servidor(a) público(a). Me passa o seu CPF que eu já consulto a sua margem?"),
        new(UnknownPreset, "O cliente não disse o convênio na mensagem (\"oi\", \"quero saber mais\"). A saudação pergunta qual é; pela resposta a Central acha o convênio.",
            "",
            "1. Perguntar o convênio (INSS, servidor público, militar, carteira assinada ou FGTS)\n2. Seguir o passo a passo do convênio que ele disser",
            "Olá, {nome}! Tudo bem? 😊 Aqui é da Pontual. Pra eu te ajudar certinho: você é aposentado(a) ou pensionista do INSS, servidor(a) público(a), militar ou trabalha de carteira assinada?",
            Unknown: true),
    ];

    /// <summary>
    /// Palavras que, sozinhas, só dão um palpite fraco: valem quando nenhum outro convênio aparece com palavra forte.
    /// "Aposentado do Exército" é Forças Armadas (forte) e não INSS (fraco).
    /// </summary>
    private static readonly HashSet<string> WeakWords = new(StringComparer.Ordinal)
    {
        "aposentado", "aposentada", "aposentadoria", "pensionista", "pensao", "beneficio", "federal", "estadual", "municipal", "municipio",
        "militar", "reformado", "trabalhador", "gov", "servidor", "servidora",
    };

    /// <summary>As palavras do convênio do tipo, uma por linha (ou separadas por vírgula), já normalizadas.</summary>
    public static IEnumerable<string> KeywordLines(string keywords) =>
        (keywords ?? "").Split(['\n', ',', ';'], StringSplitOptions.RemoveEmptyEntries).Select(Normalize).Where(k => k.Length >= 2).Distinct(StringComparer.Ordinal);

    /// <summary>Palavra curta (até 4 letras: "inss", "pm", "tj") só vale inteira; as outras valem como começo de palavra ("aposentad…").</summary>
    private static bool Mentions(string paddedMessage, string keyword) =>
        paddedMessage.Contains(keyword.Length <= 4 ? $" {keyword} " : $" {keyword}", StringComparison.Ordinal);

    /// <summary>
    /// O tipo pelas palavras do convênio. Palavra forte de um só tipo decide; forte de dois tipos é dúvida (nulo, vai à
    /// IA). Sem palavra forte, palavra fraca de um só tipo decide.
    /// </summary>
    public static Match? ByKeyword(IEnumerable<FunnelType> types, string message)
    {
        var msg = $" {Normalize(message)} ";
        if (msg.Trim().Length < 2)
        {
            return null;
        }

        var strong = new List<(FunnelType Type, string Word)>();
        var weak = new List<(FunnelType Type, string Word)>();
        foreach (var type in types.Where(t => t.Enabled))
        {
            foreach (var word in KeywordLines(type.Keywords).Where(w => Mentions(msg, w)).OrderByDescending(w => w.Length))
            {
                (WeakWords.Contains(word) ? weak : strong).Add((type, word));
            }
        }

        static Match? One(List<(FunnelType Type, string Word)> hits) =>
            hits.Select(h => h.Type.Id).Distinct().Count() == 1
                ? new Match(hits[0].Type, "palavra", $"A mensagem fala em \"{hits[0].Word}\".")
                : null;

        return strong.Count > 0 ? One(strong) : weak.Count > 0 ? One(weak) : null;
    }

    // ------------------------------------------------------------------ o nome exato do convênio

    private sealed record State(string Uf, string Name, string Of);

    private static readonly State[] States =
    [
        new("AC", "Acre", "do"), new("AL", "Alagoas", "de"), new("AP", "Amapá", "do"), new("AM", "Amazonas", "do"), new("BA", "Bahia", "da"),
        new("CE", "Ceará", "do"), new("DF", "Distrito Federal", "do"), new("ES", "Espírito Santo", "do"), new("GO", "Goiás", "de"),
        new("MA", "Maranhão", "do"), new("MT", "Mato Grosso", "de"), new("MS", "Mato Grosso do Sul", "de"), new("MG", "Minas Gerais", "de"),
        new("PA", "Pará", "do"), new("PB", "Paraíba", "da"), new("PR", "Paraná", "do"), new("PE", "Pernambuco", "de"), new("PI", "Piauí", "do"),
        new("RJ", "Rio de Janeiro", "do"), new("RN", "Rio Grande do Norte", "do"), new("RS", "Rio Grande do Sul", "do"), new("RO", "Rondônia", "de"),
        new("RR", "Roraima", "de"), new("SC", "Santa Catarina", "de"), new("SP", "São Paulo", "de"), new("SE", "Sergipe", "de"), new("TO", "Tocantins", "do"),
    ];

    /// <summary>Palavras que mostram que a conversa é de governo de estado (para ler o estado que vier junto).</summary>
    private static readonly HashSet<string> StateWords = new(StringComparer.Ordinal)
    {
        "governo", "gov", "estado", "estadual", "policia", "policial", "pm", "pc", "bombeiro", "bombeiros", "seduc", "gdf",
    };

    /// <summary>Onde o nome da cidade da prefeitura acaba: palavras que não fazem parte de nome de cidade.</summary>
    private static readonly HashSet<string> NotCity = new(StringComparer.Ordinal)
    {
        "e", "eu", "sou", "quero", "queria", "gostaria", "tenho", "pra", "para", "aqui", "ja", "mas", "meu", "minha", "com", "que", "como",
        "por", "favor", "vi", "o", "a", "os", "as", "no", "na", "em", "um", "uma", "sobre", "ver", "saber", "fazer", "emprestimo", "consignado",
        "margem", "aposentado", "aposentada", "servidor", "servidora", "pensionista", "professor", "professora", "bom", "boa", "dia", "tarde",
        "noite", "obrigado", "obrigada", "estado", "municipal", "ok", "sim", "nao", "trabalho", "atualmente", "hoje", "desde", "ha", "faz",
    };

    private static readonly HashSet<string> Connectors = new(StringComparer.Ordinal) { "de", "do", "da", "dos", "das" };

    [GeneratedRegex(@"[\p{L}\p{N}]+")]
    private static partial Regex WordPattern();

    private static List<(string Raw, string Folded)> WordsOf(string text) =>
        [.. WordPattern().Matches(text ?? "").Select(m => (m.Value, CrmAgent.Fold(m.Value)))];

    /// <summary>
    /// O nome exato do convênio que o cliente disse: "Prefeitura de Anápolis", "Governo de Goiás", "Exército", "TJ-MS".
    /// Vazio quando ele não disse (aí vale o nome do tipo).
    /// </summary>
    public static string AgreementOf(string message)
    {
        var words = WordsOf(message);
        var folded = words.Select(w => w.Folded).ToList();

        // Prefeitura (ou município) de <cidade>.
        for (var i = 0; i < folded.Count; i++)
        {
            if (folded[i] is not ("prefeitura" or "pref" or "municipio" or "prefeitur"))
            {
                continue;
            }

            var j = i + 1;
            if (j < folded.Count && folded[j] == "municipal")
            {
                j++;
            }

            var of = j < folded.Count && Connectors.Contains(folded[j]) ? folded[j++] : "de";
            var city = new List<string>();
            while (j < folded.Count && city.Count < 5)
            {
                if (Connectors.Contains(folded[j]))
                {
                    // "Aparecida de Goiânia": o "de" só entra se vier um nome depois.
                    if (city.Count == 0 || j + 1 >= folded.Count || NotCity.Contains(folded[j + 1]) || !char.IsLetter(words[j + 1].Raw[0]))
                    {
                        break;
                    }

                    city.Add(folded[j]);
                    j++;
                    continue;
                }

                if (NotCity.Contains(folded[j]) || !words[j].Raw.All(char.IsLetter) || words[j].Raw.Length < 2)
                {
                    break;
                }

                city.Add(Title(words[j].Raw));
                j++;
            }

            if (city.Count > 0)
            {
                return $"Prefeitura {of} {string.Join(' ', city)}";
            }
        }

        // Forças Armadas.
        if (folded.Contains("exercito"))
        {
            return "Exército";
        }

        if (folded.Contains("marinha"))
        {
            return "Marinha";
        }

        if (folded.Contains("aeronautica") || folded.Contains("fab"))
        {
            return "Aeronáutica";
        }

        // Tribunal de Justiça do estado: "TJ GO", "TJGO", "TJ-MS".
        for (var i = 0; i < folded.Count; i++)
        {
            var uf = folded[i] == "tj" && i + 1 < folded.Count ? folded[i + 1]
                : folded[i].Length == 4 && folded[i].StartsWith("tj", StringComparison.Ordinal) ? folded[i][2..]
                : "";
            if (States.FirstOrDefault(s => s.Uf.Equals(uf, StringComparison.OrdinalIgnoreCase)) is { } court)
            {
                return $"TJ-{court.Uf}";
            }
        }

        // Governo de estado: só quando a conversa fala de governo/estado/polícia, para "São Paulo" de cidade não virar estado.
        if (!folded.Any(StateWords.Contains))
        {
            return "";
        }

        if (folded.Contains("gdf"))
        {
            return "Governo do Distrito Federal";
        }

        foreach (var state in States.OrderByDescending(s => s.Name.Split(' ').Length))
        {
            var name = CrmAgent.Fold(state.Name).Split(' ');
            for (var i = 0; i + name.Length <= folded.Count; i++)
            {
                if (!name.Select((part, k) => folded[i + k] == part).All(same => same))
                {
                    continue;
                }

                // "Pará" escrito sem acento é "para" ("o governo para aposentados"): só vale em "governo do Pará" ou "estado do Pará".
                if (state.Uf == "PA" && !(i >= 2 && folded[i - 1] == "do" && folded[i - 2] is "estado" or "governo" or "gov"))
                {
                    continue;
                }

                return $"Governo {state.Of} {state.Name}";
            }
        }

        // Sigla depois de governo/estado/PM: "gov GO", "governo-MT", "PM DF".
        for (var i = 0; i + 1 < folded.Count; i++)
        {
            if (folded[i] is "gov" or "governo" or "estado" or "pm" or "pc"
                && States.FirstOrDefault(s => s.Uf.Equals(folded[i + 1], StringComparison.OrdinalIgnoreCase)) is { } state)
            {
                return $"Governo {state.Of} {state.Name}";
            }
        }

        return "";
    }

    private static string Title(string word)
    {
        var culture = CultureInfo.GetCultureInfo("pt-BR");
        return word.Length == 0 ? word : char.ToUpper(word[0], culture) + word[1..].ToLower(culture);
    }
}
