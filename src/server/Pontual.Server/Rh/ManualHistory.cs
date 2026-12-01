using Microsoft.EntityFrameworkCore;
using Pontual.Server.Data;

namespace Pontual.Server.Rh;

/// <summary>Uma linha da diferença entre duas versões: "=" igual, "-" saiu, "+" entrou.</summary>
public sealed record ManualDiffLine(string Op, string Text);

/// <summary>
/// O histórico do manual de comportamento (tarefa N5). O manual é o texto das orientações gerais da IA
/// (<see cref="TextSetting.AssistantInstructions"/>); cada vez que ele é salvo diferente nasce uma versão, com a
/// data, quem salvou e o que mudou. Nada aqui chama a IA.
/// </summary>
public static class ManualHistory
{
    public const string FirstNote = "Versão que abriu o histórico. O texto já valia antes desta data; as versões anteriores não foram guardadas.";

    /// <summary>Abre o histórico com o texto que já está valendo, se ainda não houver nenhuma versão.</summary>
    public static async Task StartAsync(PontualDb db, DateTime now)
    {
        if (await db.ManualVersions.AnyAsync())
        {
            return;
        }

        var current = await db.TextSettings.AsNoTracking().Where(s => s.Key == TextSetting.AssistantInstructions).Select(s => s.Value).FirstOrDefaultAsync();
        if (string.IsNullOrEmpty(current))
        {
            return;
        }

        db.ManualVersions.Add(new ManualVersion { At = now, Text = current, Note = FirstNote });
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Registra o texto que está sendo salvo como versão nova, se for diferente da última. Não grava: entra no mesmo
    /// <c>SaveChanges</c> de quem chamou, junto com o texto e a auditoria.
    /// </summary>
    public static async Task RecordAsync(PontualDb db, string text, Admin admin, string? note, DateTime now, CancellationToken ct)
    {
        var last = await db.ManualVersions.AsNoTracking().OrderByDescending(v => v.Id).Select(v => v.Text).FirstOrDefaultAsync(ct);
        if (last == text || (last is null && text.Length == 0))
        {
            return;
        }

        var clean = (note ?? "").Trim();
        db.ManualVersions.Add(new ManualVersion
        {
            At = now, Text = text, Note = clean.Length > 500 ? clean[..500] : clean, AdminId = admin.Id, ApprovedBy = admin.Name,
        });
    }

    /// <summary>A versão que valia no instante dado: a última que começou até ali.</summary>
    public static Task<ManualVersion?> AtAsync(PontualDb db, DateTime until, CancellationToken ct) =>
        db.ManualVersions.AsNoTracking().Where(v => v.At < until).OrderByDescending(v => v.At).ThenByDescending(v => v.Id).FirstOrDefaultAsync(ct);

    /// <summary>A diferença linha a linha entre dois textos (maior sequência comum de linhas).</summary>
    public static List<ManualDiffLine> Diff(string before, string after)
    {
        var a = before.Replace("\r\n", "\n").Split('\n');
        var b = after.Replace("\r\n", "\n").Split('\n');
        var common = new int[a.Length + 1, b.Length + 1];
        for (var i = a.Length - 1; i >= 0; i--)
        {
            for (var j = b.Length - 1; j >= 0; j--)
            {
                common[i, j] = a[i] == b[j] ? common[i + 1, j + 1] + 1 : Math.Max(common[i + 1, j], common[i, j + 1]);
            }
        }

        var lines = new List<ManualDiffLine>();
        int x = 0, y = 0;
        while (x < a.Length && y < b.Length)
        {
            if (a[x] == b[y])
            {
                lines.Add(new ManualDiffLine("=", a[x]));
                x++;
                y++;
            }
            else if (common[x + 1, y] >= common[x, y + 1])
            {
                lines.Add(new ManualDiffLine("-", a[x++]));
            }
            else
            {
                lines.Add(new ManualDiffLine("+", b[y++]));
            }
        }

        while (x < a.Length)
        {
            lines.Add(new ManualDiffLine("-", a[x++]));
        }

        while (y < b.Length)
        {
            lines.Add(new ManualDiffLine("+", b[y++]));
        }

        return lines;
    }
}
