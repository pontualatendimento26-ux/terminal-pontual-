using Microsoft.AspNetCore.Http.Features;
using Pontual.Domain.Authorization;
using Pontual.Server.Assistant;
using Pontual.Server.Data;

namespace Pontual.Server.Api;

/// <summary>Motivo de não fechar: sobe a planilha, acompanha, para e baixa (ver <see cref="CrmReasons"/>).</summary>
public static class CrmReasonsEndpoints
{
    private static readonly Permission Access = Permission.ConfigEdit;

    public static void Map(RouteGroupBuilder api)
    {
        api.MapGet("/neural/crm/reasons", Status).Panel(Access);
        api.MapPost("/neural/crm/reasons", StartAsync).Panel(Access);
        api.MapPost("/neural/crm/reasons/stop", Stop).Panel(Access);
        api.MapGet("/neural/crm/reasons/file", Download).Panel(Access);
    }

    private static IResult Status()
    {
        var job = CrmReasons.Current;
        if (job is null)
        {
            return Results.Ok(new { job = (object?)null, reasons = CrmReasons.Reasons });
        }

        return Results.Ok(new
        {
            job = new
            {
                id = job.Id, fileName = job.FileName, by = job.By, startedAt = job.StartedAt, finishedAt = job.FinishedAt, state = job.State, note = job.Note,
                total = job.Phones.Count, done = job.Results.Count, asked = job.Asked, rows = job.Sheet.RowCount, invalid = job.Sheet.Invalid,
                sheet = job.Sheet.SheetName, phoneColumn = job.Sheet.PhoneHeader,
                counts = CrmReasons.Counts(job).Select(c => new { reason = c.Reason, count = c.Count }),
                agreements = job.Results.Values.GroupBy(o => o.Agreement.Length > 0 ? o.Agreement : "Não identificado").OrderByDescending(g => g.Count()).Select(g => new { reason = g.Key, count = g.Count() }),
            },
            reasons = CrmReasons.Reasons,
        });
    }

    private static async Task<IResult> StartAsync(HttpContext context, PontualDb db, IServiceScopeFactory scopes, ILogger<CrmReasonsLog> logger,
        AuditWriter audit, TimeProvider time, CancellationToken ct)
    {
        var admin = context.Admin();
        if (context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
        {
            limit.MaxRequestBodySize = CrmReasons.MaxBytes + 64 * 1024;
        }

        string name;
        try
        {
            name = Path.GetFileName(Input.Truncated(Uri.UnescapeDataString(context.Request.Headers["X-File-Name"].ToString()), 150));
        }
        catch (UriFormatException)
        {
            name = "";
        }

        if (!name.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            throw ApiError.BadRequest("Envie a planilha no formato do Excel (.xlsx).");
        }

        if (CrmReasons.Current is { State: "rodando" })
        {
            throw ApiError.Conflict("Já há uma análise rodando. Espere terminar ou clique em Parar.");
        }

        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await context.Request.Body.ReadAsync(chunk, ct)) > 0)
        {
            if (buffer.Length + read > CrmReasons.MaxBytes)
            {
                throw ApiError.BadRequest($"A planilha passa de {CrmReasons.MaxBytes / (1024 * 1024)} MB.");
            }

            buffer.Write(chunk, 0, read);
        }

        ReasonSheet sheet;
        try
        {
            sheet = ReasonSheet.Open(buffer.ToArray());
        }
        catch (Exception ex) when (ex is InvalidDataException or System.Xml.XmlException)
        {
            throw ApiError.BadRequest(ex is InvalidDataException ? ex.Message : "Não deu para ler a planilha. Abra no Excel, salve de novo como .xlsx e tente outra vez.");
        }

        var phones = sheet.Phones().Count;
        if (phones == 0)
        {
            throw ApiError.BadRequest($"A coluna \"{sheet.PhoneHeader}\" não tem nenhum telefone que dê para ler.");
        }

        var job = CrmReasons.Start(scopes, logger, sheet, name, admin.Name, time.GetUtcNow().UtcDateTime)
            ?? throw ApiError.Conflict("Já há uma análise rodando. Espere terminar ou clique em Parar.");
        await audit.SaveAsync(db, AuditInfo.By(admin, "crm.reasons", $"{admin.Name} mandou a IA analisar o motivo de não fechar de {phones} cliente(s) da planilha {name}"), cancellationToken: ct);
        return Results.Ok(new { message = $"Começou: {phones} telefone(s) da aba \"{sheet.SheetName}\", coluna \"{sheet.PhoneHeader}\". O andamento aparece aqui." });
    }

    private static IResult Stop()
    {
        if (CrmReasons.Current is not { State: "rodando" } job)
        {
            return Results.Ok(new { message = "Nenhuma análise rodando." });
        }

        job.Stop.Cancel();
        return Results.Ok(new { message = "Parando… a planilha vai trazer o que já foi analisado." });
    }

    private static IResult Download()
    {
        if (CrmReasons.Current is not { } job)
        {
            throw ApiError.NotFound("Nenhuma análise para baixar. Suba uma planilha primeiro.");
        }

        var bytes = job.Sheet.Write(job.Results);
        var name = Path.GetFileNameWithoutExtension(job.FileName) + (job.State == "pronto" ? " - motivos.xlsx" : " - motivos (parcial).xlsx");
        return Results.File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", name);
    }
}

/// <summary>Só o nome da categoria do registro.</summary>
public sealed class CrmReasonsLog;
