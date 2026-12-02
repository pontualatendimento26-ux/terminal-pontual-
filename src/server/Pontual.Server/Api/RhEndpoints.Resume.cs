using System.Text.Json;
using Microsoft.AspNetCore.Http.Features;
using Pontual.Server.Assistant;
using Pontual.Server.Data;
using Pontual.Server.Rh;

namespace Pontual.Server.Api;

/// <summary>Categoria do log da leitura de currículo.</summary>
public sealed class RhResumeLog;

/// <summary>
/// Leitura do currículo pela IA (pedido do Erick, 02/12/2026): a Central de RH manda o arquivo, a Central Neural tira o
/// texto, a IA copia nome, idade, formação, telefone e cidade, e tudo volta na resposta. NADA é gravado aqui nem o arquivo
/// é guardado: quem grava em rh.curriculos é o serviço do Erick (rh_app). O arquivo some ao fim da requisição, com a foto.
/// </summary>
public static partial class RhEndpoints
{
    public const int MaxResumeBytes = 10 * 1024 * 1024;

    /// <summary>O que vai para a IA: um currículo cabe com folga; o texto inteiro volta na resposta.</summary>
    private const int MaxResumeText = 30_000;

    private static readonly string[] ResumeDocuments = [".pdf", ".docx", ".txt"];
    private static readonly string[] ResumeImages = [".jpg", ".jpeg", ".png"];

    private const string ToolsDown =
        "O leitor de imagens deste computador (Pontual Tools) não respondeu: sem ele não dá para ler foto nem PDF escaneado. Tente de novo mais tarde.";

    private static readonly HttpClient ToolsHttp = new() { Timeout = TimeSpan.FromMinutes(2) };

    private static void MapResume(RouteGroupBuilder api) =>
        api.MapPost("/rh/curriculos/ler", ReadResumeAsync).Rh().RequireRateLimiting(AiRateLimit);

    private static async Task<IResult> ReadResumeAsync(HttpContext context, IRhAi ai, PontualDb db, AuditWriter audit, TimeProvider time,
        ILogger<RhResumeLog> logger, CancellationToken ct)
    {
        var caller = Caller(context);
        if (context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
        {
            limit.MaxRequestBodySize = MaxResumeBytes + 64 * 1024;
        }

        if (!context.Request.HasFormContentType)
        {
            throw ApiError.BadRequest("Envie o currículo como multipart/form-data, no campo file.");
        }

        IFormCollection form;
        try
        {
            form = await context.Request.ReadFormAsync(ct);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException)
        {
            throw new ApiError(StatusCodes.Status413PayloadTooLarge, $"O arquivo passa de {MaxResumeBytes / (1024 * 1024)} MB ou chegou incompleto.");
        }

        var file = form.Files.GetFile("file") ?? throw ApiError.BadRequest("Envie o arquivo no campo file.");
        if (file.Length == 0)
        {
            throw ApiError.BadRequest("O arquivo está vazio.");
        }

        if (file.Length > MaxResumeBytes)
        {
            throw new ApiError(StatusCodes.Status413PayloadTooLarge, $"O arquivo passa de {MaxResumeBytes / (1024 * 1024)} MB.");
        }

        var name = Path.GetFileName(Input.Truncated(file.FileName, 150));
        var extension = Path.GetExtension(name).ToLowerInvariant();
        byte[] bytes;
        using (var buffer = new MemoryStream())
        {
            await file.CopyToAsync(buffer, ct);
            bytes = buffer.ToArray();
        }

        string text, type, note = "";
        var ocr = false;
        if (ResumeDocuments.Contains(extension))
        {
            // O mesmo leitor da base de conhecimento; PDF escaneado passa pelo OCR do Pontual Tools.
            var extracted = await Task.Run(() => DocumentText.Extract(name, bytes, logger), ct);
            if (extracted.Status != FileStatus.Processed)
            {
                throw extracted.Status == FileStatus.NoText
                    ? new ApiError(StatusCodes.Status503ServiceUnavailable, ToolsDown)
                    : ApiError.BadRequest(extracted.Error);
            }

            text = extracted.Text;
            type = extension.TrimStart('.');
        }
        else if (ResumeImages.Contains(extension))
        {
            (text, note) = await ReadImageAsync(name, extension, bytes, logger, ct)
                ?? throw new ApiError(StatusCodes.Status503ServiceUnavailable, ToolsDown);
            type = "imagem";
            ocr = true;
        }
        else
        {
            throw ApiError.BadRequest("Formato não aceito. Envie PDF, DOCX, TXT, JPG ou PNG.");
        }

        var resume = await ai.ResumeAsync(text.Length > MaxResumeText ? text[..MaxResumeText] : text, DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime), ct);
        // A auditoria não leva o nome do arquivo: costuma ser o nome da candidata.
        await audit.SaveAsync(db, caller.Audit("rh.ai.resume", $"{caller.Name} pediu à IA a leitura de um currículo ({type})"), cancellationToken: ct);
        return Results.Ok(new
        {
            contract = RhCentral.Contract,
            nome = resume.Name,
            idade = resume.Age,
            formacao = resume.Education,
            telefone = resume.Phone,
            cidade = resume.City,
            texto = text,
            arquivo = new { nome = name, tipo = type, ocr_usado = ocr, aviso = note },
            modelo_ia = resume.Model,
        });
    }

    /// <summary>Foto do currículo: o Pontual Tools lê com o OCR do Windows (nada sai da máquina). Fora do ar: null.</summary>
    private static async Task<(string Text, string Note)?> ReadImageAsync(string name, string extension, byte[] bytes, ILogger logger, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(ScannedOcr.BaseUrl))
        {
            return null;
        }

        try
        {
            using var form = new MultipartFormDataContent();
            var content = new ByteArrayContent(bytes);
            content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(extension == ".png" ? "image/png" : "image/jpeg");
            form.Add(content, "file", "curriculo" + extension);
            using var response = await ToolsHttp.PostAsync(ScannedOcr.BaseUrl.TrimEnd('/') + "/api/document/read", form, ct);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Pontual Tools recusou a imagem de currículo: HTTP {Status}", (int)response.StatusCode);
                return null;
            }

            using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            var root = json.RootElement;
            var text = root.TryGetProperty("text", out var t) && t.ValueKind == JsonValueKind.String ? (t.GetString() ?? "").Trim() : "";
            if (text.Count(char.IsLetterOrDigit) == 0)
            {
                throw ApiError.BadRequest("Não deu para ler nenhum texto na imagem. Envie uma foto mais nítida ou o PDF do currículo.");
            }

            var note = root.TryGetProperty("note", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() ?? "" : "";
            return (text, note);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException && !ct.IsCancellationRequested)
        {
            logger.LogWarning("Pontual Tools indisponível para ler imagem de currículo: {Error}", ex.Message);
            return null;
        }
    }
}
