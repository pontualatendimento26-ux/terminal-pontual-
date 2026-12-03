using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pontual.Server.Assistant;
using Pontual.Server.Data;

namespace Pontual.Server.Tests.Api;

/// <summary>
/// Exemplos reais de comunicação (2ª etapa do manual): pares cliente → atendente colhidos do CRM e achados pela busca.
/// Clientes e conversas são FICTÍCIOS.
/// </summary>
public sealed class CommunicationExamplesTests
{
    private static CrmEvent Event(long id, string conversation, string author, string sender, string text, DateTime at) => new()
    {
        Id = id, ConversationId = conversation, Author = author, Sender = sender, Text = text, At = at, Contact = "Cliente Fictício", Funnel = "4",
    };

    [Fact]
    public async Task Colhe_os_pares_e_deixa_de_fora_robo_cumprimento_e_resposta_aberta()
    {
        await using var app = new TestApp();
        var owner = await app.OwnerAsync();
        var now = DateTime.UtcNow;
        var old = now.AddDays(-1);
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PontualDb>();
            db.CrmEvents.AddRange(
                // Conversa 1: pergunta de prazo, robô no meio, resposta em duas mensagens da Kamila.
                Event(1, "c1", CrmAuthor.Client, "", "Bom dia", old),
                Event(2, "c1", CrmAuthor.Client, "", "Quando cai o dinheiro na minha conta?", old),
                Event(3, "c1", CrmAuthor.Team, "FLUXO: WhatsApp | Chegada do cliente", "Olá! Recebemos sua mensagem.", old),
                Event(4, "c1", CrmAuthor.Team, "Kamila Oliveira Borges", "Bom dia! O prazo da portabilidade é de 10 dias úteis.", old),
                Event(5, "c1", CrmAuthor.Team, "Kamila Oliveira Borges", "Assim que o banco liberar eu te aviso por aqui.", old),
                // "ok" e resposta só com link não viram exemplo.
                Event(6, "c1", CrmAuthor.Client, "", "ok", old),
                Event(7, "c1", CrmAuthor.Team, "Kamila Oliveira Borges", "👍", old),
                Event(8, "c1", CrmAuthor.Client, "", "Me manda o link de novo por favor?", old),
                Event(9, "c1", CrmAuthor.Team, "Kamila Oliveira Borges", "https://p.banco.test/abc", old),
                // Conversa 2: a atendente ainda está respondendo (há poucos minutos): espera a próxima colheita.
                Event(10, "c2", CrmAuthor.Client, "", "Isso é golpe? Por que precisa do meu documento?", now.AddMinutes(-10)),
                Event(11, "c2", CrmAuthor.Team, "Sarah Nathalie", "Entendo a sua preocupação. O documento é pedido pelo banco para confirmar que é você mesmo.", now.AddMinutes(-5)));
            await db.SaveChangesAsync();

            Assert.Equal(1, await CommunicationExamples.HarvestAsync(db, now, default));
            var pair = await db.CommunicationExamples.SingleAsync();
            Assert.Equal("Kamila Oliveira Borges", pair.Attendant);
            Assert.Equal(4, pair.ReplyFromEventId);
            Assert.Equal(5, pair.ReplyToEventId);
            Assert.Equal("Bom dia\nQuando cai o dinheiro na minha conta?", pair.ClientText);
            Assert.Equal("Bom dia! O prazo da portabilidade é de 10 dias úteis.\nAssim que o banco liberar eu te aviso por aqui.", pair.ReplyText);
            Assert.Equal("Cliente Fictício", pair.Contact);

            // Três horas depois a resposta da Sarah terminou e entra; nada é colhido duas vezes.
            Assert.Equal(1, await CommunicationExamples.HarvestAsync(db, now.AddHours(3), default));
            Assert.Equal(0, await CommunicationExamples.HarvestAsync(db, now.AddHours(3), default));
            Assert.Equal(2, await db.CommunicationExamples.CountAsync());
            if (TextEmbedder.Shared is { } embedder)
            {
                Assert.Equal(2, await CommunicationExamples.EmbedAsync(db, embedder, 100, default));
            }
        }

        // A busca da Central Neural acha o par pelo assunto; tirar um exemplo o tira da busca e da IA.
        var found = await owner.GetAsync("/api/v1/neural/examples/search?q=" + Uri.EscapeDataString("quando cai o dinheiro na minha conta?") + "&attendant=Kamila").Json();
        var hits = found.GetProperty("hits");
        Assert.Equal("Kamila Oliveira Borges", hits[0].GetProperty("attendant").GetString());
        Assert.True(hits[0].GetProperty("sameAttendant").GetBoolean());
        var id = hits[0].GetProperty("id").GetInt64();

        await using (var scope = app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PontualDb>();
            var prompt = await CommunicationExamples.PromptAsync(db, "Kamila", "Quando cai o dinheiro na minha conta?", default);
            Assert.Contains("<exemplos_reais>", prompt);
            Assert.Contains("O prazo da portabilidade é de 10 dias úteis.", prompt);
            Assert.Contains("(desta atendente)", prompt);
            // A conversa que a IA está respondendo não aparece como exemplo dela mesma.
            Assert.DoesNotContain("10 dias úteis", await CommunicationExamples.PromptAsync(db, "Kamila", "Quando cai o dinheiro na minha conta?", default, "c1"));
        }

        Assert.Equal(HttpStatusCode.OK, (await owner.PutAsJsonAsync($"/api/v1/neural/examples/{id}", new { rating = -1 })).StatusCode);
        var summary = await owner.GetAsync("/api/v1/neural/examples").Json();
        Assert.Equal(1, summary.GetProperty("removed").GetInt32());
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PontualDb>();
            Assert.DoesNotContain("10 dias úteis", await CommunicationExamples.PromptAsync(db, "Kamila", "Quando cai o dinheiro na minha conta?", default));

            // A análise diária não desfaz o que uma pessoa decidiu na Central.
            await CommunicationExamples.RateFromAnalysisAsync(db, [(4, CommunicationExamples.Good, "Explicou o prazo.")], default);
            await db.SaveChangesAsync();
            Assert.Equal(CommunicationExamples.Removed, (await db.CommunicationExamples.AsNoTracking().SingleAsync(x => x.Id == id)).Rating);
        }
    }

    [Fact]
    public void A_busca_ignora_cumprimentos_soltos()
    {
        Assert.Equal("Quando cai o dinheiro?", CommunicationExamples.QueryText("Bom dia\nOlá, boa tarde!\nQuando cai o dinheiro?\nok"));
        Assert.False(CommunicationExamples.Worth("Bom dia\nok", "Bom dia, tudo bem com a senhora hoje?"));
        Assert.False(CommunicationExamples.Worth("Me manda o link de novo?", "https://p.banco.test/abc"));
        Assert.True(CommunicationExamples.Worth("Me manda o link de novo?", "Claro! Segue o link para assinar: https://p.banco.test/abc"));
    }

    [Fact]
    public async Task Melhoria_do_manual_so_entra_se_o_texto_no_ar_for_o_esperado()
    {
        await using var app = new TestApp();
        _ = await app.OwnerAsync();
        var folder = Path.Combine(AppContext.BaseDirectory, "manual-comunicacao");
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PontualDb>();
        var logger = Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;

        // O arquivo do repositório foi escrito para o manual de produção: aqui o texto é outro e nada muda.
        var antes = await db.TextSettings.AsNoTracking().Where(s => s.Key == TextSetting.AssistantInstructions).Select(s => s.Value).FirstOrDefaultAsync() ?? "";
        Assert.True(Directory.Exists(folder));
        Assert.DoesNotContain("6. Use os exemplos reais da Pontual", antes);
        Assert.Contains("6. Use os exemplos reais da Pontual", await File.ReadAllTextAsync(Path.Combine(folder, "2026-12-03.txt")));
        Assert.Equal(64, (await File.ReadAllTextAsync(Path.Combine(folder, "2026-12-03.base"))).Trim().Length);

        // Já marcado como aplicado na subida: rodar de novo não troca nada.
        await ManualUpdates.ApplyAsync(db, DateTime.UtcNow, logger);
        var depois = await db.TextSettings.AsNoTracking().Where(s => s.Key == TextSetting.AssistantInstructions).Select(s => s.Value).FirstOrDefaultAsync() ?? "";
        Assert.Equal(antes, depois);
        Assert.Contains("2026-12-03.txt", await db.TextSettings.AsNoTracking().Where(s => s.Key == ManualUpdates.AppliedKey).Select(s => s.Value).SingleAsync());
    }
}
