using Microsoft.EntityFrameworkCore;
using Pontual.Domain.Authorization;
using Pontual.Server.Assistant;
using Pontual.Server.Data;

namespace Pontual.Server.Api;

/// <summary>
/// Aba Funil de atendimento da Central Neural (ver <see cref="FunnelAgent"/>): ligar a saudação automática, os tipos de
/// cliente com as frases, o passo a passo e as saudações por atendente, e os clientes de tráfego em cada etapa.
/// </summary>
public static class FunnelEndpoints
{
    private static readonly Permission Access = Permission.ConfigEdit;

    private sealed record SettingsBody(bool? Enabled, string? Tag, string? DefaultTypeId);
    private sealed record TypeBody(string? Name, string? Description, string? Examples, string? Keywords, string? Steps, string? Greeting, bool? Enabled, int? Order);
    private sealed record GreetingBody(string? Attendant, string? Text);
    private sealed record BuildBody(string[]? Attendants, bool? Overwrite);
    private sealed record SendBody(string? TypeId);
    private sealed record StageBody(string? Stage);

    /// <summary>Quantas atendentes ganham saudação montada pela IA de uma vez (cada uma é um pedido à IA).</summary>
    private const int MaxBuild = 12;

    public static void Map(RouteGroupBuilder api)
    {
        api.MapGet("/neural/funnel", OverviewAsync).Panel(Access);
        api.MapPut("/neural/funnel/settings", SaveSettingsAsync).Panel(Access);
        api.MapPost("/neural/funnel/types", CreateTypeAsync).Panel(Access);
        api.MapPost("/neural/funnel/types/presets", CreatePresetsAsync).Panel(Access);
        api.MapPut("/neural/funnel/types/{id:guid}", SaveTypeAsync).Panel(Access);
        api.MapDelete("/neural/funnel/types/{id:guid}", DeleteTypeAsync).Panel(Access);
        api.MapPut("/neural/funnel/types/{id:guid}/greetings", SaveGreetingAsync).Panel(Access);
        api.MapPost("/neural/funnel/types/{id:guid}/greetings/build", BuildGreetingsAsync).Panel(Access);
        api.MapPost("/neural/funnel/leads/{id:guid}/send", SendAsync).Panel(Access);
        api.MapPut("/neural/funnel/leads/{id:guid}/stage", SaveStageAsync).Panel(Access);
        api.MapPost("/neural/funnel/stages/refresh", RefreshStagesAsync).Panel(Access);
    }

    private static Task<IResult> OverviewAsync(HttpContext context, PontualDb db, TimeProvider time, CancellationToken ct) =>
        ViewAsync(context, db, time, "", ct);

    /// <summary>A tela inteira; <paramref name="message"/> é o recado da ação que acabou de rodar.</summary>
    private static async Task<IResult> ViewAsync(HttpContext context, PontualDb db, TimeProvider time, string message, CancellationToken ct)
    {
        var days = int.TryParse(context.Request.Query["days"], out var d) ? Math.Clamp(d, 1, 90) : 7;
        var now = time.GetUtcNow().UtcDateTime;
        var since = now.AddDays(-days);
        var settings = await db.TextSettings.AsNoTracking().Where(s => s.Key.StartsWith("funnel.")).ToDictionaryAsync(s => s.Key, s => s.Value, ct);
        var types = await db.FunnelTypes.AsNoTracking().OrderBy(t => t.Order).ThenBy(t => t.Name).ToListAsync(ct);
        var greetings = await db.FunnelGreetings.AsNoTracking().OrderBy(g => g.Attendant).ToListAsync(ct);
        var leads = await db.FunnelLeads.AsNoTracking().Where(l => l.MessageAt >= since).OrderByDescending(l => l.MessageAt).Take(500).ToListAsync(ct);

        // Quem pode ganhar saudação própria: as atendentes com conversas reais colhidas do CRM.
        var recent = now.AddDays(-90);
        var speakers = await db.CommunicationExamples.AsNoTracking().Where(e => e.At > recent && e.Rating >= 0 && e.Attendant != "")
            .GroupBy(e => e.Attendant).Select(g => new { name = g.Key, count = g.Count() }).ToListAsync(ct);
        var attendants = speakers.Where(s => s.count >= 5).Select(s => s.name)
            .Concat(greetings.Select(g => g.Attendant)).Where(n => n.Length > 0)
            .Distinct(StringComparer.Ordinal).Order(StringComparer.Create(System.Globalization.CultureInfo.GetCultureInfo("pt-BR"), true))
            .Select(n => new { name = n, examples = speakers.FirstOrDefault(s => s.name == n)?.count ?? 0 }).ToList();

        var today = TimeZoneInfo.ConvertTimeToUtc(TimeZoneInfo.ConvertTimeFromUtc(now, AssistantPrompt.BrazilTime).Date, AssistantPrompt.BrazilTime);
        var todays = leads.Where(l => l.MessageAt >= today).ToList();
        return Results.Ok(new
        {
            message,
            enabled = settings.GetValueOrDefault(FunnelAgent.EnabledKey, "") == "1",
            tag = settings.GetValueOrDefault(FunnelAgent.TagKey, "") is { Length: > 0 } tag ? tag : FunnelAgent.DefaultTag,
            defaultTypeId = settings.GetValueOrDefault(FunnelAgent.DefaultTypeKey, ""),
            semantic = TextEmbedder.Shared is not null,
            days,
            manualHours = (int)FunnelAgent.ManualWindow.TotalHours,
            stages = FunnelAgent.Stages.Select(s => new { id = s.Id, name = s.Name }),
            types = types.Select(t => new
            {
                id = t.Id, name = t.Name, description = t.Description, examples = t.Examples, keywords = t.Keywords, steps = t.Steps, greeting = t.Greeting,
                enabled = t.Enabled, order = t.Order, updatedAt = t.UpdatedAt, updatedBy = t.UpdatedBy,
                greetings = greetings.Where(g => g.TypeId == t.Id).Select(g => new { attendant = g.Attendant, text = g.Text, source = g.Source, updatedAt = g.UpdatedAt, updatedBy = g.UpdatedBy }),
            }),
            attendants,
            leads = leads.Select(Dto),
            today = new
            {
                arrived = todays.Count,
                sent = todays.Count(l => l.Status == FunnelLeadStatus.Sent),
                waiting = todays.Count(l => l.Status is FunnelLeadStatus.Waiting or FunnelLeadStatus.Failed),
                skipped = todays.Count(l => l.Status == FunnelLeadStatus.Skipped),
                withoutTag = FunnelRun.WithoutTagToday(now),
            },
            waitingNow = leads.Count(l => l.Status is FunnelLeadStatus.Waiting or FunnelLeadStatus.Failed && now - l.MessageAt <= FunnelAgent.ManualWindow),
        });
    }

    private static object Dto(FunnelLead l) => new
    {
        id = l.Id, conversationId = l.ConversationId, phone = l.Phone, contact = l.Contact, lineName = l.LineName, attendant = l.Attendant,
        typeId = l.TypeId, typeName = l.TypeName, typeHow = l.TypeHow, agreement = l.Agreement, firstMessage = l.FirstMessage, greeting = l.Greeting,
        status = l.Status, reason = l.Reason, stage = l.Stage, crmStage = l.CrmStage, messageAt = l.MessageAt, greetedAt = l.GreetedAt, stageAt = l.StageAt,
    };

    private static async Task<IResult> SaveSettingsAsync(HttpContext context, PontualDb db, AuditWriter audit, TimeProvider time, CancellationToken ct)
    {
        var admin = context.Admin();
        var body = await context.ReadBodyAsync<SettingsBody>();
        if (body.Enabled is { } enabled)
        {
            await SetAsync(db, FunnelAgent.EnabledKey, enabled ? "1" : "0", ct);
            await audit.SaveAsync(db, AuditInfo.By(admin, "funnel.settings",
                $"{admin.Name} {(enabled ? "ligou" : "desligou")} a saudação automática do funil de atendimento"), cancellationToken: ct);
        }

        if (body.Tag is not null)
        {
            var tag = Input.Truncated(body.Tag, 60);
            await SetAsync(db, FunnelAgent.TagKey, tag.Length > 0 ? tag : FunnelAgent.DefaultTag, ct);
        }

        if (body.DefaultTypeId is not null)
        {
            var id = body.DefaultTypeId.Trim();
            if (id.Length > 0 && !(Guid.TryParse(id, out var typeId) && await db.FunnelTypes.AnyAsync(t => t.Id == typeId, ct)))
            {
                throw ApiError.BadRequest("Esse tipo de cliente não existe mais.");
            }

            await SetAsync(db, FunnelAgent.DefaultTypeKey, id, ct);
        }

        return await OverviewAsync(context, db, time, ct);
    }

    private static async Task SetAsync(PontualDb db, string key, string value, CancellationToken ct)
    {
        var row = await db.TextSettings.FirstOrDefaultAsync(s => s.Key == key, ct);
        if (row is null)
        {
            db.TextSettings.Add(new TextSetting { Key = key, Value = value });
        }
        else
        {
            row.Value = value;
        }

        await db.SaveChangesAsync(ct);
    }

    // ------------------------------------------------------------------ tipos de cliente

    private static async Task<IResult> CreateTypeAsync(HttpContext context, PontualDb db, AuditWriter audit, TimeProvider time, CancellationToken ct)
    {
        var admin = context.Admin();
        var body = await context.ReadBodyAsync<TypeBody>();
        if (await db.FunnelTypes.CountAsync(ct) >= FunnelAgent.MaxTypes)
        {
            throw ApiError.BadRequest($"O funil aceita até {FunnelAgent.MaxTypes} tipos de cliente.");
        }

        var now = time.GetUtcNow().UtcDateTime;
        var type = new FunnelType
        {
            Id = Guid.NewGuid(), CreatedAt = now, Order = (await db.FunnelTypes.Select(t => (int?)t.Order).MaxAsync(ct) ?? 0) + 1,
        };
        await FillAsync(db, type, body, admin.Name, now, ct);
        db.FunnelTypes.Add(type);
        await db.SaveChangesAsync(ct);
        await audit.SaveAsync(db, AuditInfo.By(admin, "funnel.type", $"{admin.Name} criou o tipo de cliente \"{type.Name}\" no funil de atendimento"), cancellationToken: ct);
        return await OverviewAsync(context, db, time, ct);
    }

    private static async Task<IResult> SaveTypeAsync(Guid id, HttpContext context, PontualDb db, AuditWriter audit, TimeProvider time, CancellationToken ct)
    {
        var admin = context.Admin();
        var type = await db.FunnelTypes.FirstOrDefaultAsync(t => t.Id == id, ct) ?? throw ApiError.NotFound("Tipo de cliente não encontrado.");
        await FillAsync(db, type, await context.ReadBodyAsync<TypeBody>(), admin.Name, time.GetUtcNow().UtcDateTime, ct);
        await db.SaveChangesAsync(ct);
        await audit.SaveAsync(db, AuditInfo.By(admin, "funnel.type", $"{admin.Name} alterou o tipo de cliente \"{type.Name}\" do funil de atendimento"), cancellationToken: ct);
        return await OverviewAsync(context, db, time, ct);
    }

    /// <summary>
    /// Cria de uma vez os tipos por convênio (INSS, SIAPE, Forças Armadas, CLT, FGTS, governo do estado, prefeitura,
    /// tribunais e "Não disse o convênio"), com palavras, passo a passo e saudação geral. Não mexe nos que já existem
    /// com o mesmo nome. Sem tipo padrão, "Não disse o convênio" vira o padrão: a saudação dele pergunta o convênio.
    /// </summary>
    private static async Task<IResult> CreatePresetsAsync(HttpContext context, PontualDb db, AuditWriter audit, TimeProvider time, CancellationToken ct)
    {
        var admin = context.Admin();
        var now = time.GetUtcNow().UtcDateTime;
        var existing = await db.FunnelTypes.AsNoTracking().Select(t => new { t.Id, t.Name }).ToListAsync(ct);
        var missing = FunnelAgent.Presets.Where(p => !existing.Any(e => CrmAgent.Fold(e.Name) == CrmAgent.Fold(p.Name))).ToList();
        if (existing.Count + missing.Count > FunnelAgent.MaxTypes)
        {
            throw ApiError.BadRequest($"O funil aceita até {FunnelAgent.MaxTypes} tipos de cliente. Apague algum antes.");
        }

        var order = (existing.Count == 0 ? 0 : await db.FunnelTypes.MaxAsync(t => t.Order, ct)) + 1;
        foreach (var preset in missing)
        {
            db.FunnelTypes.Add(new FunnelType
            {
                Id = Guid.NewGuid(), Name = preset.Name, Description = preset.Description, Keywords = preset.Keywords, Steps = preset.Steps,
                Greeting = preset.Greeting, Enabled = true, Order = order++, UpdatedBy = admin.Name, CreatedAt = now, UpdatedAt = now,
            });
        }

        await db.SaveChangesAsync(ct);
        var defaultId = await db.TextSettings.AsNoTracking().Where(s => s.Key == FunnelAgent.DefaultTypeKey).Select(s => s.Value).FirstOrDefaultAsync(ct) ?? "";
        var hasDefault = Guid.TryParse(defaultId, out var current) && await db.FunnelTypes.AnyAsync(t => t.Id == current, ct);
        var unknown = await db.FunnelTypes.AsNoTracking().Where(t => t.Name == FunnelAgent.UnknownPreset).Select(t => (Guid?)t.Id).FirstOrDefaultAsync(ct);
        if (!hasDefault && unknown is { } unknownId)
        {
            await SetAsync(db, FunnelAgent.DefaultTypeKey, unknownId.ToString(), ct);
        }

        if (missing.Count > 0)
        {
            await audit.SaveAsync(db, AuditInfo.By(admin, "funnel.type",
                $"{admin.Name} criou os tipos por convênio do funil de atendimento: {string.Join(", ", missing.Select(p => p.Name))}"), cancellationToken: ct);
        }

        return await ViewAsync(context, db, time, missing.Count == 0
            ? "Os tipos por convênio já estavam todos criados."
            : $"Criados {missing.Count} tipos por convênio: {string.Join(", ", missing.Select(p => p.Name))}. Confira as saudações antes de ligar.", ct);
    }

    /// <summary>Copia o que veio da tela (campo ausente fica como está) e confere nome e tamanhos.</summary>
    private static async Task FillAsync(PontualDb db, FunnelType type, TypeBody body, string by, DateTime now, CancellationToken ct)
    {
        if (body.Name is not null || type.Name.Length == 0)
        {
            var name = Input.Required(body.Name, "o nome do tipo", 60);
            var folded = CrmAgent.Fold(name);
            var others = await db.FunnelTypes.AsNoTracking().Where(t => t.Id != type.Id).Select(t => t.Name).ToListAsync(ct);
            if (others.Any(n => CrmAgent.Fold(n) == folded) || folded == FunnelAgent.NoType)
            {
                throw ApiError.BadRequest($"Já existe um tipo chamado \"{name}\". Use outro nome.");
            }

            type.Name = name;
        }

        type.Description = body.Description is null ? type.Description : Limit(AssistantEndpoints.Multiline(body.Description), 1_500, "a descrição");
        type.Examples = body.Examples is null ? type.Examples : Limit(AssistantEndpoints.Multiline(body.Examples), FunnelAgent.MaxExamples, "as frases de exemplo");
        type.Keywords = body.Keywords is null ? type.Keywords : Limit(AssistantEndpoints.Multiline(body.Keywords), FunnelAgent.MaxKeywords, "as palavras do convênio");
        type.Steps = body.Steps is null ? type.Steps : Limit(AssistantEndpoints.Multiline(body.Steps), FunnelAgent.MaxSteps, "o passo a passo");
        type.Greeting = body.Greeting is null ? type.Greeting : Limit(AssistantEndpoints.Multiline(body.Greeting), FunnelAgent.MaxGreeting, "a saudação geral");
        type.Enabled = body.Enabled ?? type.Enabled;
        type.Order = body.Order ?? type.Order;
        type.UpdatedBy = by;
        type.UpdatedAt = now;
    }

    private static string Limit(string text, int max, string what) =>
        text.Length <= max ? text : throw ApiError.BadRequest($"O campo de {what} aceita no máximo {max} caracteres.");

    private static async Task<IResult> DeleteTypeAsync(Guid id, HttpContext context, PontualDb db, AuditWriter audit, TimeProvider time, CancellationToken ct)
    {
        var admin = context.Admin();
        var type = await db.FunnelTypes.FirstOrDefaultAsync(t => t.Id == id, ct) ?? throw ApiError.NotFound("Tipo de cliente não encontrado.");
        db.FunnelTypes.Remove(type);
        db.FunnelGreetings.RemoveRange(await db.FunnelGreetings.Where(g => g.TypeId == id).ToListAsync(ct));
        await db.SaveChangesAsync(ct);
        if (await db.TextSettings.FirstOrDefaultAsync(s => s.Key == FunnelAgent.DefaultTypeKey && s.Value == id.ToString(), ct) is { } fallback)
        {
            fallback.Value = "";
            await db.SaveChangesAsync(ct);
        }

        await audit.SaveAsync(db, AuditInfo.By(admin, "funnel.type", $"{admin.Name} apagou o tipo de cliente \"{type.Name}\" do funil de atendimento"), cancellationToken: ct);
        return await OverviewAsync(context, db, time, ct);
    }

    // ------------------------------------------------------------------ saudações

    private static async Task<IResult> SaveGreetingAsync(Guid id, HttpContext context, PontualDb db, AuditWriter audit, TimeProvider time, CancellationToken ct)
    {
        var admin = context.Admin();
        var type = await db.FunnelTypes.FirstOrDefaultAsync(t => t.Id == id, ct) ?? throw ApiError.NotFound("Tipo de cliente não encontrado.");
        var body = await context.ReadBodyAsync<GreetingBody>();
        var attendant = Input.Truncated(body.Attendant, 120);
        var text = Limit(AssistantEndpoints.Multiline(body.Text), FunnelAgent.MaxGreeting, "a saudação");
        var now = time.GetUtcNow().UtcDateTime;
        if (attendant.Length == 0)
        {
            type.Greeting = text;
            type.UpdatedBy = admin.Name;
            type.UpdatedAt = now;
        }
        else
        {
            var row = await db.FunnelGreetings.FirstOrDefaultAsync(g => g.TypeId == id && g.Attendant == attendant, ct);
            if (text.Length == 0)
            {
                if (row is not null)
                {
                    db.FunnelGreetings.Remove(row);
                }
            }
            else
            {
                if (row is null)
                {
                    row = new FunnelGreeting { TypeId = id, Attendant = attendant };
                    db.FunnelGreetings.Add(row);
                }

                row.Text = text;
                row.Source = "pessoa";
                row.UpdatedBy = admin.Name;
                row.UpdatedAt = now;
            }
        }

        await db.SaveChangesAsync(ct);
        await audit.SaveAsync(db, AuditInfo.By(admin, "funnel.greeting",
            $"{admin.Name} alterou a saudação {(attendant.Length > 0 ? $"de {attendant}" : "geral")} do tipo \"{type.Name}\""), cancellationToken: ct);
        return await OverviewAsync(context, db, time, ct);
    }

    /// <summary>
    /// A IA monta a saudação do tipo no jeito de cada atendente (e a geral, se está vazia), com as conversas reais dela.
    /// Saudação editada à mão não é trocada, a não ser que peçam (overwrite).
    /// </summary>
    private static async Task<IResult> BuildGreetingsAsync(Guid id, HttpContext context, PontualDb db, IAssistantModel model, IConfiguration configuration,
        AuditWriter audit, TimeProvider time, CancellationToken ct)
    {
        var admin = context.Admin();
        var type = await db.FunnelTypes.FirstOrDefaultAsync(t => t.Id == id, ct) ?? throw ApiError.NotFound("Tipo de cliente não encontrado.");
        var body = context.Request.HasJsonContentType() ? await context.ReadBodyAsync<BuildBody>() : new BuildBody(null, null);
        var apiKey = await AssistantSecrets.ReadKeyAsync(db, configuration, ct) ?? throw ApiError.Conflict("A IA está sem chave: cadastre em Central do TI → Assistente.");
        var settings = await db.TextSettings.AsNoTracking().ToDictionaryAsync(s => s.Key, s => s.Value, ct);
        var now = time.GetUtcNow().UtcDateTime;

        var wanted = (body.Attendants ?? []).Select(a => Input.Truncated(a, 120)).Where(a => a.Length > 0).Distinct(StringComparer.Ordinal).ToList();
        if (wanted.Count == 0)
        {
            var recent = now.AddDays(-90);
            wanted = (await db.CommunicationExamples.AsNoTracking().Where(e => e.At > recent && e.Rating >= 0 && e.Attendant != "")
                    .GroupBy(e => e.Attendant).Select(g => new { g.Key, n = g.Count() }).ToListAsync(ct))
                .Where(g => g.n >= 5).OrderByDescending(g => g.n).Select(g => g.Key).ToList();
        }

        var existing = await db.FunnelGreetings.Where(g => g.TypeId == id).ToListAsync(ct);
        var overwrite = body.Overwrite == true;
        var targets = wanted.Where(a => overwrite || existing.FirstOrDefault(g => g.Attendant == a) is not { Source: "pessoa" }).Take(MaxBuild).ToList();
        var general = type.Greeting.Trim().Length == 0 || overwrite && body.Attendants is null;

        var made = 0;
        var failures = new List<string>();
        foreach (var attendant in (general ? [""] : Array.Empty<string>()).Concat(targets))
        {
            var speech = await SpeechAsync(db, attendant, ct);
            try
            {
                var request = new AssistantJsonRequest(apiKey, AssistantEndpoints.ModelOf(settings), "", FunnelAgent.GreetingInput(type, attendant, speech),
                    FunnelAgent.GreetingSchema, [FunnelAgent.GreetingRules], new AssistantUsageTag(UsageKind.Crm));
                var text = FunnelAgent.ParseGreeting(await model.AskJsonAsync(request, ct));
                if (text.Length == 0 || CrmAgent.MentionsHandoff(text, attendant))
                {
                    failures.Add(attendant.Length > 0 ? attendant : "geral");
                    continue;
                }

                if (attendant.Length == 0)
                {
                    type.Greeting = text;
                    type.UpdatedBy = $"IA ({admin.Name})";
                    type.UpdatedAt = now;
                }
                else
                {
                    var row = existing.FirstOrDefault(g => g.Attendant == attendant);
                    if (row is null)
                    {
                        row = new FunnelGreeting { TypeId = id, Attendant = attendant };
                        db.FunnelGreetings.Add(row);
                        existing.Add(row);
                    }

                    row.Text = text;
                    row.Source = "ia";
                    row.UpdatedBy = admin.Name;
                    row.UpdatedAt = now;
                }

                made++;
                await db.SaveChangesAsync(ct);
            }
            catch (AssistantFailure failure)
            {
                failures.Add($"{(attendant.Length > 0 ? attendant : "geral")} ({failure.Message})");
            }
        }

        await audit.SaveAsync(db, AuditInfo.By(admin, "funnel.greeting", $"{admin.Name} pediu à IA as saudações do tipo \"{type.Name}\" ({made} montada(s))"), cancellationToken: ct);
        return await ViewAsync(context, db, time,
            made == 0 && failures.Count == 0 ? "Nada para montar: as saudações editadas à mão foram mantidas."
            : $"{made} saudação(ões) montada(s) pela IA.{(failures.Count > 0 ? $" Não deu para: {string.Join(", ", failures)}." : "")}", ct);
    }

    /// <summary>As falas reais da atendente (ou da equipe toda): começo de conversa primeiro, as bem avaliadas e as mais novas.</summary>
    private static async Task<List<CommunicationExample>> SpeechAsync(PontualDb db, string attendant, CancellationToken ct)
    {
        var query = db.CommunicationExamples.AsNoTracking().Where(e => e.Rating >= 0 && e.ReplyText != "");
        if (attendant.Length > 0)
        {
            query = query.Where(e => e.Attendant == attendant);
        }

        var list = await query.OrderByDescending(e => e.Rating).ThenByDescending(e => e.At).Take(200).ToListAsync(ct);
        return [.. list.OrderBy(e => e.Context.Length == 0 ? 0 : 1).ThenByDescending(e => e.Rating).ThenByDescending(e => e.At).Take(12)];
    }

    // ------------------------------------------------------------------ clientes do funil

    /// <summary>
    /// Alguém escolheu o tipo do cliente que a Central não reconheceu (ou mandou de novo o que falhou): a saudação vai
    /// agora, se o cliente escreveu há pouco e ninguém da equipe respondeu. A mensagem vira frase de exemplo do tipo.
    /// </summary>
    private static async Task<IResult> SendAsync(Guid id, HttpContext context, PontualDb db, CrmClient crm, AuditWriter audit, TimeProvider time, CancellationToken ct)
    {
        var admin = context.Admin();
        var lead = await db.FunnelLeads.FirstOrDefaultAsync(l => l.Id == id, ct) ?? throw ApiError.NotFound("Cliente não encontrado no funil.");
        if (lead.Status is not (FunnelLeadStatus.Waiting or FunnelLeadStatus.Failed))
        {
            throw ApiError.Conflict("Este cliente não está esperando saudação.");
        }

        var now = time.GetUtcNow().UtcDateTime;
        if (now - lead.MessageAt > FunnelAgent.ManualWindow)
        {
            throw ApiError.Conflict($"O cliente escreveu há mais de {(int)FunnelAgent.ManualWindow.TotalHours} horas: a saudação do funil é só para quem acabou de chegar. Nada foi enviado.");
        }

        var body = await context.ReadBodyAsync<SendBody>();
        var typeId = Guid.TryParse(body.TypeId, out var chosen) ? chosen : lead.TypeId ?? throw ApiError.BadRequest("Escolha o tipo de cliente.");
        var type = await db.FunnelTypes.FirstOrDefaultAsync(t => t.Id == typeId, ct) ?? throw ApiError.BadRequest("Esse tipo de cliente não existe mais.");
        var access = await CrmClient.AccessAsync(db, ct) ?? throw ApiError.Conflict("A ligação com o CRM não está configurada (aba Clientes do CRM).");

        // A mensagem que a Central não reconheceu ensina o tipo (só frases com assunto, sem repetir).
        if (lead.TypeId is null && FunnelAgent.Normalize(lead.FirstMessage) is { Length: >= 8 and <= 200 } learned
            && !FunnelAgent.ExampleLines(type.Examples).Any(e => FunnelAgent.Normalize(e) == learned)
            && (type.Examples.Length + lead.FirstMessage.Length + 1) <= FunnelAgent.MaxExamples)
        {
            type.Examples = (type.Examples.TrimEnd() + "\n" + lead.FirstMessage.Replace('\n', ' ').Trim()).Trim();
            type.UpdatedAt = now;
        }

        if (lead.TypeId != type.Id)
        {
            lead.TypeHow = "pessoa";
        }

        lead.TypeId = type.Id;
        lead.TypeName = type.Name;
        try
        {
            await FunnelRun.GreetAsync(db, crm, access, lead, type, $"Tipo escolhido por {admin.Name}.", ct);
        }
        catch (CrmFailure failure)
        {
            lead.Status = FunnelLeadStatus.Failed;
            lead.Reason = $"O CRM recusou: {failure.Message}";
        }

        lead.UpdatedAt = now;
        await db.SaveChangesAsync(ct);
        await audit.SaveAsync(db, AuditInfo.By(admin, "funnel.send",
            $"{admin.Name} escolheu o tipo \"{type.Name}\" para um cliente do funil ({(lead.Contact.Length > 0 ? lead.Contact : lead.Phone)}): {(lead.Status == FunnelLeadStatus.Sent ? "saudação enviada" : "não enviada")}"), cancellationToken: ct);
        if (lead.Status != FunnelLeadStatus.Sent)
        {
            throw ApiError.Conflict($"A saudação não foi enviada. {lead.Reason}");
        }

        return await OverviewAsync(context, db, time, ct);
    }

    private static async Task<IResult> SaveStageAsync(Guid id, HttpContext context, PontualDb db, TimeProvider time, CancellationToken ct)
    {
        var lead = await db.FunnelLeads.FirstOrDefaultAsync(l => l.Id == id, ct) ?? throw ApiError.NotFound("Cliente não encontrado no funil.");
        var stage = (await context.ReadBodyAsync<StageBody>()).Stage ?? "";
        if (!FunnelAgent.IsStage(stage))
        {
            throw ApiError.BadRequest("Etapa desconhecida.");
        }

        var now = time.GetUtcNow().UtcDateTime;
        lead.Stage = stage;
        lead.StageAt = now;
        lead.UpdatedAt = now;
        await db.SaveChangesAsync(ct);
        return await OverviewAsync(context, db, time, ct);
    }

    private static async Task<IResult> RefreshStagesAsync(HttpContext context, PontualDb db, TimeProvider time, CancellationToken ct)
    {
        int changed;
        try
        {
            changed = await FunnelRun.RefreshStagesAsync(context.RequestServices, ct);
        }
        catch (CrmFailure failure)
        {
            throw ApiError.Conflict($"Não deu para ler as etapas no CRM. {failure.Message}");
        }

        return await ViewAsync(context, db, time, changed > 0 ? $"{changed} cliente(s) mudaram de etapa pelo CRM." : "Nenhuma etapa mudou no CRM.", ct);
    }
}
