using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace Pontual.Server.Assistant;

/// <summary>
/// Busca por semelhança de sentido sem gastar a IA paga: um modelo pequeno (multilingual-e5-small, ~120 MB, entende
/// português) roda no próprio servidor e transforma cada texto num vetor de 384 números; textos com o mesmo sentido
/// ficam com vetores parecidos, mesmo com palavras diferentes ("quando cai o dinheiro?" e "qual o prazo do pagamento?").
/// O modelo fica fora do pacote da Central (as cópias de segurança de cada atualização não crescem): na pasta
/// <c>modelos\multilingual-e5-small</c> ao lado dos dados ou em <c>F:\Pontual-Central\modelos</c>. Sem o modelo,
/// <see cref="Shared"/> é nulo e quem usa cai para a busca por palavras.
/// </summary>
public sealed class TextEmbedder : IDisposable
{
    public const string ModelName = "multilingual-e5-small";
    public const int Dimensions = 384;

    /// <summary>Até quantos pedaços de palavra cada texto é lido (o resto é ignorado). Mensagem de WhatsApp cabe folgada.</summary>
    private const int MaxTokens = 160;

    private const int Bos = 0;
    private const int Eos = 2;

    private readonly InferenceSession session;
    private readonly UnigramTokenizer tokenizer;
    private readonly bool hasTypeIds;

    /// <summary>O modelo carregado no início da Central; nulo se a pasta do modelo não foi achada ou não abriu.</summary>
    public static TextEmbedder? Shared { get; private set; }

    /// <summary>Por que o modelo não está carregado (para a tela), ou vazio.</summary>
    public static string Problem { get; private set; } = "";

    private TextEmbedder(string folder)
    {
        tokenizer = UnigramTokenizer.Load(Path.Combine(folder, "tokenizer.json"));
        var options = new Microsoft.ML.OnnxRuntime.SessionOptions { IntraOpNumThreads = 2, InterOpNumThreads = 1, GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL };
        var file = Path.Combine(folder, "model_quantized.onnx");
        session = new InferenceSession(File.Exists(file) ? file : Path.Combine(folder, "model.onnx"), options);
        hasTypeIds = session.InputMetadata.ContainsKey("token_type_ids");
    }

    /// <summary>As pastas em que o modelo é procurado, na ordem.</summary>
    public static IEnumerable<string> Folders(string? configured, string dataFolder)
    {
        if (!string.IsNullOrWhiteSpace(configured))
        {
            yield return configured;
        }

        yield return Path.Combine(dataFolder, "modelos", ModelName);
        yield return Path.Combine(AppContext.BaseDirectory, "modelos", ModelName);
        yield return Path.Combine(@"F:\Pontual-Central\modelos", ModelName);
    }

    /// <summary>Carrega o modelo da primeira pasta que o tiver. Chamado uma vez, no início da Central.</summary>
    public static void Start(IEnumerable<string> folders, ILogger logger)
    {
        foreach (var folder in folders)
        {
            if (!File.Exists(Path.Combine(folder, "tokenizer.json")))
            {
                continue;
            }

            try
            {
                Shared = new TextEmbedder(folder);
                Problem = "";
                logger.LogInformation("Busca por semelhança ligada com o modelo em {Folder}.", folder);
                return;
            }
            catch (Exception ex)
            {
                Problem = "O modelo da busca por semelhança não abriu: " + ex.Message;
                logger.LogWarning(ex, "O modelo da busca por semelhança em {Folder} não abriu.", folder);
                return;
            }
        }

        Problem = $"O modelo da busca por semelhança ({ModelName}) não foi achado; a busca usa as palavras.";
        logger.LogInformation("{Problem}", Problem);
    }

    /// <summary>O vetor do texto, já com tamanho 1 (a semelhança é o produto escalar).</summary>
    public float[] Embed(string text)
    {
        // O e5 foi treinado com prefixo: "query: " dos dois lados serve para comparar mensagem com mensagem.
        var ids = tokenizer.Encode("query: " + text, MaxTokens - 2);
        var length = ids.Count + 2;
        var input = new DenseTensor<long>([1, length]);
        var mask = new DenseTensor<long>([1, length]);
        var types = new DenseTensor<long>([1, length]);
        input[0, 0] = Bos;
        for (var i = 0; i < ids.Count; i++)
        {
            input[0, i + 1] = ids[i];
        }

        input[0, length - 1] = Eos;
        for (var i = 0; i < length; i++)
        {
            mask[0, i] = 1;
        }

        var inputs = new List<NamedOnnxValue>
        {
            NamedOnnxValue.CreateFromTensor("input_ids", input),
            NamedOnnxValue.CreateFromTensor("attention_mask", mask),
        };
        if (hasTypeIds)
        {
            inputs.Add(NamedOnnxValue.CreateFromTensor("token_type_ids", types));
        }

        using var results = session.Run(inputs);
        var hidden = results.First().AsTensor<float>();
        var vector = new float[Dimensions];
        for (var t = 0; t < length; t++)
        {
            for (var d = 0; d < Dimensions; d++)
            {
                vector[d] += hidden[0, t, d];
            }
        }

        Normalize(vector);
        return vector;
    }

    public static void Normalize(float[] vector)
    {
        double sum = 0;
        foreach (var v in vector)
        {
            sum += v * v;
        }

        var norm = (float)Math.Sqrt(sum);
        if (norm > 0)
        {
            for (var i = 0; i < vector.Length; i++)
            {
                vector[i] /= norm;
            }
        }
    }

    public static float Similarity(float[] a, float[] b)
    {
        var sum = 0f;
        for (var i = 0; i < a.Length && i < b.Length; i++)
        {
            sum += a[i] * b[i];
        }

        return sum;
    }

    public static byte[] ToBytes(float[] vector)
    {
        var bytes = new byte[vector.Length * sizeof(float)];
        Buffer.BlockCopy(vector, 0, bytes, 0, bytes.Length);
        return bytes;
    }

    public static float[] FromBytes(byte[] bytes)
    {
        var vector = new float[bytes.Length / sizeof(float)];
        Buffer.BlockCopy(bytes, 0, vector, 0, vector.Length * sizeof(float));
        return vector;
    }

    public void Dispose() => session.Dispose();
}

/// <summary>
/// O tokenizador do modelo (SentencePiece "unigram", o do XLM-RoBERTa), lido do tokenizer.json: separa o texto em
/// palavras, põe o "▁" na frente de cada uma e escolhe a divisão em pedaços conhecidos de maior pontuação (Viterbi).
/// </summary>
public sealed class UnigramTokenizer
{
    private const char Space = '\u2581';
    private readonly Dictionary<string, (int Id, double Score)> pieces;
    private readonly int unknownId;
    private readonly int longest;
    private readonly double unknownScore;

    private UnigramTokenizer(Dictionary<string, (int Id, double Score)> pieces, int unknownId)
    {
        this.pieces = pieces;
        this.unknownId = unknownId;
        longest = pieces.Keys.Max(k => k.Length);
        unknownScore = pieces.Values.Min(p => p.Score) - 10;
    }

    public static UnigramTokenizer Load(string path)
    {
        using var stream = File.OpenRead(path);
        using var json = JsonDocument.Parse(stream);
        var model = json.RootElement.GetProperty("model");
        if (model.GetProperty("type").GetString() != "Unigram")
        {
            throw new InvalidDataException("O tokenizador do modelo não é do tipo Unigram.");
        }

        var pieces = new Dictionary<string, (int, double)>(StringComparer.Ordinal);
        var id = 0;
        foreach (var entry in model.GetProperty("vocab").EnumerateArray())
        {
            pieces.TryAdd(entry[0].GetString() ?? "", (id, entry[1].GetDouble()));
            id++;
        }

        var unknown = model.TryGetProperty("unk_id", out var u) && u.ValueKind == JsonValueKind.Number ? u.GetInt32() : 3;
        return new UnigramTokenizer(pieces, unknown);
    }

    /// <summary>Os números dos pedaços do texto, sem os marcadores de começo e fim, até <paramref name="max"/>.</summary>
    public List<int> Encode(string text, int max)
    {
        var ids = new List<int>();
        var normal = text.Normalize(NormalizationForm.FormKC);
        foreach (var word in normal.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            EncodeWord(Space + word, ids);
            if (ids.Count >= max)
            {
                ids.RemoveRange(max, ids.Count - max);
                break;
            }
        }

        return ids;
    }

    private void EncodeWord(string word, List<int> ids)
    {
        // Pedaços por posição de texto (pares de surrogate contam como um caractere só para o desconhecido).
        var n = word.Length;
        var best = new double[n + 1];
        var from = new int[n + 1];
        var piece = new int[n + 1];
        Array.Fill(best, double.NegativeInfinity);
        best[0] = 0;
        for (var end = 1; end <= n; end++)
        {
            for (var start = Math.Max(0, end - longest); start < end; start++)
            {
                if (double.IsNegativeInfinity(best[start]))
                {
                    continue;
                }

                if (pieces.TryGetValue(word[start..end], out var found) && best[start] + found.Score > best[end])
                {
                    best[end] = best[start] + found.Score;
                    from[end] = start;
                    piece[end] = found.Id;
                }
            }

            // Um caractere que nenhum pedaço cobre vira "desconhecido".
            var single = end >= 2 && char.IsSurrogatePair(word[end - 2], word[end - 1]) ? end - 2 : end - 1;
            if (double.IsNegativeInfinity(best[end]) && !double.IsNegativeInfinity(best[single]))
            {
                best[end] = best[single] + unknownScore;
                from[end] = single;
                piece[end] = unknownId;
            }
        }

        var path = new List<int>();
        for (var at = n; at > 0; at = from[at])
        {
            if (double.IsNegativeInfinity(best[at]))
            {
                // Não deveria acontecer: sem caminho, a palavra inteira vira um desconhecido.
                ids.Add(unknownId);
                return;
            }

            path.Add(piece[at]);
        }

        path.Reverse();
        // Desconhecidos seguidos viram um só, como no tokenizador original.
        foreach (var id in path)
        {
            if (id == unknownId && ids.Count > 0 && ids[^1] == unknownId)
            {
                continue;
            }

            ids.Add(id);
        }
    }

    internal static string Describe(IEnumerable<int> ids) => string.Join(' ', ids.Select(i => i.ToString(CultureInfo.InvariantCulture)));
}
