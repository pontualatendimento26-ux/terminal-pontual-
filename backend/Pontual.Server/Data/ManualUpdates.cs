using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;

namespace Pontual.Server.Data;

/// <summary>
/// Melhorias do manual de comunicação escritas pelo Claude a pedido do dono (pasta <c>manual-comunicacao</c>):
/// cada <c>aaaa-mm-dd.txt</c> é o manual inteiro novo e o <c>aaaa-mm-dd.base</c> traz o SHA-256 do texto que estava no
/// ar quando ele foi escrito. Só é aplicado se o manual no ar ainda for aquele texto, para nunca passar por cima de
/// uma edição feita no painel depois; cada arquivo entra uma vez e vira uma versão do manual, com nota.
/// </summary>
public static class ManualUpdates
{
    public const string AppliedKey = "assistant.manualUpdatesApplied";
    public const string Author = "Claude (pedido do dono)";

    public static async Task ApplyAsync(PontualDb db, DateTime now, ILogger logger)
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "manual-comunicacao");
        if (!Directory.Exists(folder))
        {
            return;
        }

        var mark = await db.TextSettings.FirstOrDefaultAsync(s => s.Key == AppliedKey);
        var applied = new HashSet<string>((mark?.Value ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries), StringComparer.OrdinalIgnoreCase);
        foreach (var file in Directory.GetFiles(folder, "*.txt").Order(StringComparer.Ordinal))
        {
            var name = Path.GetFileName(file);
            if (applied.Contains(name))
            {
                continue;
            }

            applied.Add(name);
            var setting = await db.TextSettings.FirstOrDefaultAsync(s => s.Key == TextSetting.AssistantInstructions);
            var live = Normal(setting?.Value ?? "");
            var basePath = Path.ChangeExtension(file, ".base");
            var expected = File.Exists(basePath) ? (await File.ReadAllTextAsync(basePath)).Trim().ToLowerInvariant() : "";
            var text = Normal(await File.ReadAllTextAsync(file));
            if (expected.Length > 0 && Hash(live) != expected)
            {
                logger.LogWarning("A melhoria do manual {File} não foi aplicada: o manual foi editado no painel depois que ela foi escrita.", name);
            }
            else if (text.Length > 0 && text != live)
            {
                if (setting is null)
                {
                    db.TextSettings.Add(new TextSetting { Key = TextSetting.AssistantInstructions, Value = text });
                }
                else
                {
                    setting.Value = text;
                }

                var notePath = Path.ChangeExtension(file, ".nota");
                var note = File.Exists(notePath) ? (await File.ReadAllTextAsync(notePath)).Trim() : "Melhoria do manual de comunicação.";
                db.ManualVersions.Add(new ManualVersion { At = now, Text = text, Note = note.Length > 500 ? note[..500] : note, ApprovedBy = Author });
                logger.LogInformation("Manual de comunicação atualizado pelo arquivo {File}.", name);
            }

            var value = string.Join('\n', applied.Order(StringComparer.Ordinal));
            if (mark is null)
            {
                mark = new TextSetting { Key = AppliedKey, Value = value };
                db.TextSettings.Add(mark);
            }
            else
            {
                mark.Value = value;
            }

            await db.SaveChangesAsync();
        }
    }

    public static string Normal(string text) => text.Replace("\r\n", "\n").Trim();

    public static string Hash(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Normal(text)))).ToLowerInvariant();
}
