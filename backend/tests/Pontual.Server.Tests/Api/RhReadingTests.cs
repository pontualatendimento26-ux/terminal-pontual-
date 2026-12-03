using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Pontual.Server.Data;

namespace Pontual.Server.Tests.Api;

/// <summary>
/// Central de RH, tarefa P2: leitura por atendente e por período dos atendimentos e da leitura de comportamento.
/// Todos os nomes, telefones e conversas daqui são FICTÍCIOS, inventados para o teste.
/// </summary>
public sealed class RhReadingTests
{
    private static void Seed(TestApp app, Action<PontualDb> seed)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PontualDb>();
        seed(db);
        db.SaveChanges();
    }

    [Fact]
    public async Task Leitura_por_atendente_e_por_periodo_sem_dado_de_cliente_e_sem_inventar_eficacia()
    {
        using var app = new TestApp();
        var owner = await app.OwnerAsync();
        var (maria, _) = await app.ApprovedDeviceAsync(owner, "PC-01", "Maria Souza");
        var (mariaPhone, _) = await app.ApprovedDeviceAsync(owner, "CEL-01", "maria souza");
        var (joana, _) = await app.ApprovedDeviceAsync(owner, "PC-02", "Joana Lima");

        // Meio-dia de Brasília (15h UTC), para o dia não mudar com o fuso.
        var today = DateTime.UtcNow.Date.AddHours(15);
        var old = today.AddDays(-20);
        var recent = today.AddDays(-2);
        Seed(app, db =>
        {
            db.AttendantInsightHistory.Add(new AttendantInsightSnapshot
            {
                DeviceId = maria, At = old, Model = "modelo-ficticio", CrmAnalyzed = 3,
                ProfileJson = """{"resumo":"Começando.","atendimento":"Responde curto.","estilo":"direto","experiencia":"iniciante","pontos_fortes":["agilidade"],"dificuldades":["portabilidade"],"recomendacoes":["treinar portabilidade"],"temas":["INSS"]}""",
            });
            db.AttendantInsightHistory.Add(new AttendantInsightSnapshot
            {
                DeviceId = mariaPhone, At = recent, Model = "modelo-ficticio", CrmAnalyzed = 9,
                ProfileJson = """{"resumo":"Evoluiu. Atendeu o cliente do CPF 529.982.247-25.","atendimento":"Conduz até o próximo passo.","estilo":"claro","experiencia":"intermediaria","pontos_fortes":["agilidade","pede o contracheque cedo"],"dificuldades":[],"recomendacoes":[],"temas":["INSS","SIAPE"]}""",
            });
            db.AttendantInsightHistory.Add(new AttendantInsightSnapshot
            {
                DeviceId = joana, At = recent, ProfileJson = """{"resumo":"Explica com calma.","pontos_fortes":["clareza"]}""",
            });

            void Line(string conversation, DateTime at, int minute, string author, string sender, string text) => db.CrmEvents.Add(new CrmEvent
            {
                At = at.AddMinutes(minute), ConversationId = conversation, Contact = "Antonio Pereira Gomes", Phone = "5561998765432",
                Author = author, Sender = sender, Text = text,
            });

            // Atendimento recente da Maria (no CRM o nome dela é mais comprido).
            Line("9001", recent, 0, CrmAuthor.Client, "", "Boa tarde, sou o Antonio Pereira, quero portar meu consignado");
            Line("9001", recent, 1, CrmAuthor.Team, "Maria Souza Ribeiro", "Oi Antonio! Me passa seu CPF?");
            Line("9001", recent, 2, CrmAuthor.Client, "", "meu telefone é (61) 99876-5432");
            Line("9001", recent, 3, CrmAuthor.Team, "Maria Souza Ribeiro", "Obrigada. Posso seguir?");
            // Atendimento antigo da Maria.
            Line("9002", old, 0, CrmAuthor.Client, "", "oi, tudo bem?");
            Line("9002", old, 1, CrmAuthor.Team, "Maria Souza Ribeiro", "Tudo sim! Como posso ajudar?");
            Line("9002", old, 2, CrmAuthor.Client, "", "quero simular");
            Line("9002", old, 3, CrmAuthor.Team, "Maria Souza Ribeiro", "Claro, me diga o convênio.");
            // Atendimento recente da Joana.
            Line("9003", recent, 0, CrmAuthor.Client, "", "bom dia");
            Line("9003", recent, 1, CrmAuthor.Team, "Joana Lima", "Bom dia! Em que posso ajudar?");
            Line("9003", recent, 2, CrmAuthor.Client, "", "refinanciamento");
            Line("9003", recent, 3, CrmAuthor.Team, "Joana Lima", "Vamos lá.");
        });

        // 1. Atendentes: computador e celular com o mesmo nome são uma pessoa; o código não é o número da máquina.
        var attendants = (await owner.GetAsync("/api/v1/rh/attendants").Json()).EnumerateArray().ToList();
        Assert.Equal(2, attendants.Count);
        var mariaRow = attendants.Single(a => a.GetProperty("name").GetString() == "Maria Souza");
        var mariaId = mariaRow.GetProperty("id").GetString()!;
        var joanaId = attendants.Single(a => a.GetProperty("name").GetString() == "Joana Lima").GetProperty("id").GetString()!;
        Assert.StartsWith("atd-", mariaId);
        Assert.DoesNotContain(maria.ToString("N")[..8], mariaId);
        Assert.Equal(2, mariaRow.GetProperty("profileVersions").GetInt32());

        string Day(DateTime utc) => utc.AddHours(-3).ToString("yyyy-MM-dd");

        // 2. Leitura de comportamento por período: as duas leituras da Maria, em ordem, com as dificuldades.
        var all = await owner.GetAsync($"/api/v1/rh/attendants/{mariaId}/behavior?from={Day(old)}&to={Day(today)}").Json();
        var readings = all.GetProperty("readings").EnumerateArray().ToList();
        Assert.Equal(2, readings.Count);
        Assert.Equal("iniciante", readings[0].GetProperty("experience").GetString());
        Assert.Equal(["portabilidade"], readings[0].GetProperty("difficulties").EnumerateArray().Select(d => d.GetString()));
        Assert.Equal("intermediaria", readings[1].GetProperty("experience").GetString());
        Assert.Equal(9, readings[1].GetProperty("crmAnalyzed").GetInt32());
        // Dado de cliente que escapou para o perfil sai pelo anonimizador.
        Assert.Contains("[CPF]", readings[1].GetProperty("summary").GetString());
        Assert.DoesNotContain("529.982.247-25", all.GetRawText());

        // O contrato vai escrito em cada resposta, e os nomes dos campos são os do contrato, não os do prompt da análise.
        Assert.Equal("rh-analise/1", all.GetProperty("contract").GetString());
        Assert.Equal("rh-analise/1", (await owner.GetAsync("/api/v1/rh").Json()).GetProperty("contract").GetString());
        Assert.Equal(
            ["at", "crmAnalyzed", "difficulties", "experience", "messagesAnalyzed", "model", "recommendations", "service", "strengths", "style", "summary", "topics", "whatsAppAnalyzed"],
            readings[0].EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        Assert.DoesNotContain("pontos_fortes", all.GetRawText());
        // A leitura da Joana foi gravada sem a maioria dos campos: eles vêm vazios, nunca faltando.
        var joanaReading = Assert.Single((await owner.GetAsync($"/api/v1/rh/attendants/{joanaId}/behavior").Json()).GetProperty("readings").EnumerateArray());
        Assert.Equal("", joanaReading.GetProperty("service").GetString());
        Assert.Equal(0, joanaReading.GetProperty("difficulties").GetArrayLength());

        // Só o período pedido: a leitura antiga fica de fora; sem datas valem os últimos 30 dias.
        var last7 = await owner.GetAsync($"/api/v1/rh/attendants/{mariaId}/behavior?from={Day(today.AddDays(-7))}&to={Day(today)}").Json();
        Assert.Equal("intermediaria", Assert.Single(last7.GetProperty("readings").EnumerateArray()).GetProperty("experience").GetString());
        Assert.Equal(2, (await owner.GetAsync($"/api/v1/rh/attendants/{mariaId}/behavior").Json()).GetProperty("readings").GetArrayLength());
        Assert.Equal(0, (await owner.GetAsync($"/api/v1/rh/attendants/{mariaId}/behavior?from=2020-01-01&to=2020-01-31").Json()).GetProperty("readings").GetArrayLength());

        // 3. Atendimentos por atendente e período.
        var services = await owner.GetAsync($"/api/v1/rh/attendants/{mariaId}/services?from={Day(today.AddDays(-7))}&to={Day(today)}").Json();
        var item = Assert.Single(services.GetProperty("items").EnumerateArray());
        Assert.Equal(1, services.GetProperty("total").GetInt32());
        Assert.Equal("rh-analise/1", services.GetProperty("contract").GetString());
        Assert.Equal(Day(recent), item.GetProperty("day").GetString());
        Assert.Equal(4, item.GetProperty("lines").GetInt32());
        Assert.Equal(2, item.GetProperty("attendantLines").GetInt32());
        Assert.Equal(2, (await owner.GetAsync($"/api/v1/rh/attendants/{mariaId}/services?from={Day(old)}&to={Day(today)}").Json()).GetProperty("total").GetInt32());
        Assert.Equal(1, (await owner.GetAsync($"/api/v1/rh/attendants/{joanaId}/services").Json()).GetProperty("total").GetInt32());

        // Marcação de eficácia: a Central não tem esse dado, e a resposta diz isso em vez de inventar.
        Assert.False(services.GetProperty("efficacyAvailable").GetBoolean());
        Assert.Contains("ainda não conferiu no CRM", services.GetProperty("efficacyNote").GetString());
        Assert.Equal(JsonValueKind.Null, item.GetProperty("effective").ValueKind);

        // Nada de cliente na lista; o código abre o caso anônimo na rota que já existia.
        foreach (var leaked in (string[])["Antonio", "Pereira", "99876", "9001", "5561"])
        {
            Assert.DoesNotContain(leaked, services.GetRawText());
        }

        var text = (await owner.GetAsync($"/api/v1/rh/cases/{item.GetProperty("caseId").GetString()}").Json()).GetProperty("text").GetString()!;
        Assert.Contains("Atendente: Oi [CLIENTE]! Me passa seu CPF?", text);

        // 4. Erros e acesso.
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync("/api/v1/rh/attendants/atd-000000000000/behavior")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync("/api/v1/rh/attendants/atd-000000000000/services")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync($"/api/v1/rh/attendants/{mariaId}/services?from=27/11/2026")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync($"/api/v1/rh/attendants/{mariaId}/behavior?from=2026-02-01&to=2026-01-01")).StatusCode);

        var admin = await app.AdminAsync(owner, "Paula", "admin");
        foreach (var path in (string[])["/api/v1/rh/attendants", $"/api/v1/rh/attendants/{mariaId}/behavior", $"/api/v1/rh/attendants/{mariaId}/services"])
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync(path)).StatusCode);
        }

        // Ler o comportamento de uma atendente fica na auditoria.
        Assert.Contains("leu a leitura de comportamento de uma atendente", (await owner.GetAsync("/api/v1/audit").Json()).GetRawText());
    }
}
