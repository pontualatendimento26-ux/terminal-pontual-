using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using Pontual.Domain.Authorization;
using Pontual.Server.Assistant;
using Pontual.Server.Data;

namespace Pontual.Server.Api;

/// <summary>
/// "Conversar com a IA" da Central Neural: o administrador conversa com a mesma IA Pontual das atendentes
/// (mesmas regras, manual e base de conhecimento). Opcionalmente, ela responde como responderia a uma atendente,
/// com o perfil e as orientações dela, para conferir o que a atendente recebe.
/// A conversa fica no navegador de quem conversa: o servidor não grava as falas, só o consumo da IA.
/// </summary>
public static class NeuralChatEndpoints
{
    public const string RateLimit = "neural-chat";

    private const int MaxTurns = 40;
    private const int MaxText = 8000;
    private const int MaxTotal = 160_000;

    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    /// <summary>Uma resposta por vez por administrador.</summary>
    private static readonly ConcurrentDictionary<Guid, byte> Busy = new();

    private sealed record TurnBody(string? Role, string? Text);
    private sealed record ChatBody(List<TurnBody?>? Messages, Guid? AttendantId);

    public static void Map(RouteGroupBuilder api) =>
        api.MapPost("/neural/chat", ChatAsync).Panel(Permission.ConfigEdit).RequireRateLimiting(RateLimit);

    private static async Task<IResult> ChatAsync(HttpContext context, PontualDb db, IConfiguration configuration, IAssistantModel model, TimeProvider time, CancellationToken ct)
    {
        var admin = context.Admin();
        if (context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
        {
            limit.MaxRequestBodySize = 1024 * 1024;
        }

        var body = await context.ReadBodyAsync<ChatBody>();
        var turns = ReadTurns(body.Messages);

        var apiKey = await AssistantSecrets.ReadKeyAsync(db, configuration, ct)
            ?? throw ApiError.Conflict("Cadastre a chave da IA em Central do TI → Assistente antes de conversar.");

        Device? attendant = null;
        if (body.AttendantId is { } attendantId && attendantId != Guid.Empty)
        {
            attendant = await db.Devices.AsNoTracking().FirstOrDefaultAsync(d => d.Id == attendantId, ct)
                ?? throw ApiError.NotFound("Essa atendente não foi encontrada. Escolha outra ou converse sem atendente.");
        }

        if (!Busy.TryAdd(admin.Id, 0))
        {
            throw ApiError.Conflict("Aguarde a resposta anterior terminar.");
        }

        try
        {
            var now = time.GetUtcNow().UtcDateTime;
            var settings = await db.TextSettings.AsNoTracking().ToDictionaryAsync(s => s.Key, s => s.Value, ct);
            var scripts = KnowledgeText.Ordered(await db.AssistantScripts.AsNoTracking().Where(s => s.Enabled && s.Content != "").ToListAsync(ct));
            var inline = AssistantEndpoints.FitsInline(scripts.Sum(s => (long)s.Content.Length));
            var general = settings.GetValueOrDefault(TextSetting.AssistantInstructions, "");
            // As mesmas instruções comuns das atendentes, letra por letra: a IA é a mesma e o cache da IA é reaproveitado.
            var about = AssistantPrompt.About(
                settings.GetValueOrDefault(TextSetting.AssistantScreen, "1") != "0",
                settings.GetValueOrDefault(TextSetting.AssistantWhatsAppLearning, "1") != "0");

            string personal;
            if (attendant is null)
            {
                personal = AdminPersonal(admin, now);
            }
            else
            {
                var profile = await db.AssistantProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.DeviceId == attendant.Id, ct);
                var learned = await AssistantEndpoints.LearnedAsync(db, attendant, settings, ct);
                personal = AssistantPrompt.Personal(attendant, profile, now, learned) + "\n\n" + AsAttendantNote(admin);
            }

            context.Response.ContentType = "text/event-stream";
            context.Response.Headers.CacheControl = "no-store";
            context.Features.Get<IHttpResponseBodyFeature>()?.DisableBuffering();
            await SendAsync(context, new { started = true, mode = inline ? "inline" : "index" }, ct);

            var request = new AssistantRequest(
                apiKey,
                AssistantEndpoints.ModelOf(settings),
                inline ? AssistantPrompt.Shared(general, scripts, about) : AssistantPrompt.Index(general, scripts, about),
                personal,
                turns,
                inline ? null : new KnowledgeTools(scripts),
                inline ? null : status => SendAsync(context, new { status }, ct),
                Usage: new AssistantUsageTag(UsageKind.Central, attendant?.Id));

            var answer = new StringBuilder();
            string? error = null;
            try
            {
                var stop = await model.AskAsync(request, async piece =>
                {
                    answer.Append(piece);
                    await SendAsync(context, new { delta = piece }, ct);
                }, ct);

                if (stop == AssistantStop.Refusal && answer.Length == 0)
                {
                    error = "A IA não pôde responder a essa pergunta. Reformule.";
                }
                else if (stop == AssistantStop.MaxTokens)
                {
                    const string cut = "\n\n(A resposta ficou longa demais e foi cortada. Peça para continuar.)";
                    await SendAsync(context, new { delta = cut }, ct);
                }
                else if (answer.Length == 0)
                {
                    error = "A IA não respondeu. Tente de novo.";
                }
            }
            catch (AssistantFailure failure)
            {
                error = failure.Message;
            }

            await SendAsync(context, error is null ? new { done = true } : new { error }, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Quem conversava fechou a página ou parou a resposta.
        }
        finally
        {
            Busy.TryRemove(admin.Id, out _);
        }

        return Results.Empty;
    }

    /// <summary>
    /// As falas que o navegador mandou, no formato que a API exige: começa por quem pergunta, alterna os lados
    /// (falas seguidas do mesmo lado são juntadas) e termina com a pergunta nova.
    /// </summary>
    private static List<AssistantTurn> ReadTurns(List<TurnBody?>? messages)
    {
        var list = (messages ?? []).Where(m => m is not null).Select(m => m!).ToList();
        if (list.Count > MaxTurns)
        {
            list = list[^MaxTurns..];
        }

        var turns = new List<AssistantTurn>();
        var total = 0;
        foreach (var message in list)
        {
            var role = message.Role == AssistantRole.Assistant ? AssistantRole.Assistant
                : message.Role == AssistantRole.User ? AssistantRole.User
                : throw ApiError.BadRequest("Conversa em formato inválido.");
            var text = AssistantEndpoints.Multiline(message.Text);
            if (text.Length == 0)
            {
                continue;
            }

            if (text.Length > MaxText)
            {
                if (role == AssistantRole.User)
                {
                    throw ApiError.BadRequest($"Cada mensagem aceita no máximo {MaxText.ToString("N0", CultureInfo.GetCultureInfo("pt-BR"))} caracteres. Divida em partes menores.");
                }

                text = text[..MaxText];
            }

            total += text.Length;
            if (turns.Count == 0 && role != AssistantRole.User)
            {
                continue;
            }

            if (turns.Count > 0 && turns[^1].Role == role)
            {
                turns[^1] = turns[^1] with { Text = turns[^1].Text + "\n\n" + text };
            }
            else
            {
                turns.Add(new AssistantTurn(role, text));
            }
        }

        if (total > MaxTotal)
        {
            throw ApiError.BadRequest("A conversa ficou longa demais. Clique em Nova conversa para começar outra.");
        }

        if (turns.Count == 0 || turns[^1].Role != AssistantRole.User)
        {
            throw ApiError.BadRequest("Escreva a sua mensagem.");
        }

        return turns;
    }

    private static string RoleName(Admin admin) => admin.Role == Role.SuperAdmin ? "superadministrador(a)" : "administrador(a)";

    private static string Today(DateTime utcNow) =>
        TimeZoneInfo.ConvertTimeFromUtc(utcNow, AssistantPrompt.BrazilTime).ToString("dddd, d 'de' MMMM 'de' yyyy", CultureInfo.GetCultureInfo("pt-BR"));

    /// <summary>Quem conversa é da administração, pela Central Neural, e não uma atendente.</summary>
    internal static string AdminPersonal(Admin admin, DateTime utcNow) =>
        $"""
        Você está conversando com {admin.Name}, {RoleName(admin)} da Pontual, pela Central Neural: o painel em que a administração cuida do que você sabe. Hoje é {Today(utcNow)}.

        Esta pessoa não é uma atendente, mas você continua sendo a mesma IA Pontual, com as mesmas regras e a mesma base. Responda às perguntas dela como responderia a qualquer pessoa da equipe e, além disso:
        - Quando perguntarem o que você sabe, de onde veio uma resposta ou por que respondeu de um jeito, diga com franqueza qual conhecimento da base usou (pelo nome) ou que a base não cobre o assunto e você respondeu com conhecimento geral.
        - Quando a base estiver incompleta, desatualizada ou contraditória num ponto, aponte isso: esta pessoa pode corrigir a base.
        - Nesta conversa você não recebe tela nem WhatsApp, não consulta o Nexus e não há textos salvos: conte só com o que ela escreve. Nada desta conversa entra sozinho na sua base.
        """;

    /// <summary>Nota que vai depois do perfil da atendente quando a administração quer ver como a IA responde a ela.</summary>
    internal static string AsAttendantNote(Admin admin) =>
        $"""
        Atenção: quem está escrevendo agora, pela Central Neural, é {admin.Name} ({RoleName(admin)} da Pontual), para ver como você responde a esta atendente. Responda exatamente como responderia a ela. Nesta conversa não há tela, WhatsApp, consulta ao Nexus nem textos salvos.
        """;

    private static async Task SendAsync(HttpContext context, object payload, CancellationToken ct)
    {
        await context.Response.WriteAsync("data: " + JsonSerializer.Serialize(payload, Web) + "\n\n", ct);
        await context.Response.Body.FlushAsync(ct);
    }
}
