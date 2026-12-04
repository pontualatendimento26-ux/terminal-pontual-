using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Pontual.Server.Api;
using Pontual.Server.Assistant;
using Pontual.Server.Data;
using Pontual.Server.Rh;

namespace Pontual.Server.Tests.Api;

/// <summary>Só roda no Postgres (variável PONTUAL_TEST_POSTGRES): o SQLite não tem schema.</summary>
public sealed class PostgresFactAttribute : FactAttribute
{
    public PostgresFactAttribute()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("PONTUAL_TEST_POSTGRES")))
        {
            Skip = "Precisa do Postgres: defina PONTUAL_TEST_POSTGRES com a conexão de administrador.";
        }
    }
}

/// <summary>
/// Tarefa N1: dado de RH, que mora num schema do MESMO banco, nunca entra no que a IA da Central lê ou aprende.
/// Tudo aqui é FICTÍCIO, inventado para o teste.
/// </summary>
public sealed class RhShieldTests
{
    private const string Sentinel = "SENTINELA-RH-7f3a91";
    private const string Legit = "quero portar meu consignado do banco verde";
    private const string Analysis =
        """{"perfil":{"resumo":"Atende portabilidade.","atendimento":"Conduz bem.","estilo":"direto","experiencia":"intermediaria","bancos":[],"temas":["portabilidade"],"dificuldades":[],"pontos_fortes":["agilidade"],"recomendacoes":[]},"sugestoes":[]}""";

    private sealed class Recorder : IAssistantModel
    {
        public List<string> Sent { get; } = [];

        public async Task<string?> AskAsync(AssistantRequest request, Func<string, Task> onText, CancellationToken ct)
        {
            Sent.Add(request.SharedInstructions + "\n" + request.PersonalInstructions + "\n" + string.Join("\n", request.Turns.Select(t => t.ToString())));
            await onText("ok");
            return "end_turn";
        }

        public Task<string> AskJsonAsync(AssistantJsonRequest request, CancellationToken ct)
        {
            Sent.Add(request.Instructions + "\n" + request.Input + "\n" + string.Join("\n", request.CachedInstructions ?? []));
            return Task.FromResult(Analysis);
        }
    }

    /// <summary>A lista de permissão: a Central só conhece as tabelas declaradas, todas no schema padrão.</summary>
    [Fact]
    public void A_Central_so_conhece_as_tabelas_declaradas_e_nenhuma_fica_fora_do_schema_padrao()
    {
        using var app = new TestApp();
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PontualDb>();

        var entities = db.Model.GetEntityTypes().Where(e => e.GetTableName() is not null).ToList();
        Assert.All(entities, e => Assert.Null(e.GetSchema()));
        // Tabela nova tem de entrar em CorpusGuard.Tables de propósito; assim ninguém liga a Central a uma tabela de RH sem ver.
        Assert.Equal(CorpusGuard.Tables.Order(StringComparer.Ordinal), entities.Select(e => e.GetTableName()!).Distinct().Order(StringComparer.Ordinal));
    }

    [Fact]
    public void A_conexao_da_Central_so_procura_nomes_no_schema_public()
    {
        var pinned = new Npgsql.NpgsqlConnectionStringBuilder(CorpusGuard.Pin("Host=localhost;Database=x;Username=u;Password=p;Search Path=rh,public"));
        Assert.Equal("public", pinned.SearchPath);
    }

    private static async Task<long> CountAsync(PontualDb db, string sql)
    {
        var connection = db.Database.GetDbConnection();
        await db.Database.OpenConnectionAsync();
        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = sql;
            return Convert.ToInt64(await command.ExecuteScalarAsync());
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }

    /// <summary>Em quantas células de texto das tabelas da Central (schema public) a marca aparece.</summary>
    private static async Task<List<string>> FindInCentralAsync(PontualDb db, string mark)
    {
        var columns = new List<(string Table, string Column)>();
        var connection = db.Database.GetDbConnection();
        await db.Database.OpenConnectionAsync();
        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT table_name, column_name FROM information_schema.columns WHERE table_schema = 'public' AND data_type IN ('text', 'character varying')";
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                columns.Add((reader.GetString(0), reader.GetString(1)));
            }
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }

        var found = new List<string>();
        foreach (var (table, column) in columns)
        {
            if (await CountAsync(db, $"SELECT count(*) FROM public.\"{table}\" WHERE \"{column}\" LIKE '%{mark}%'") > 0)
            {
                found.Add($"{table}.{column}");
            }
        }

        return found;
    }

    [PostgresFact]
    public async Task Conteudo_do_schema_de_RH_nunca_chega_a_IA_nem_ao_que_a_Central_guarda()
    {
        var model = new Recorder();
        using var app = new TestApp { AssistantModel = model };
        var owner = await app.OwnerAsync();
        var (maria, _) = await app.ApprovedDeviceAsync(owner, "PC-01", "Maria Souza");
        await owner.PutAsJsonAsync("/api/v1/assistant/settings", new { apiKey = "sk-ant-teste-ficticio" });

        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PontualDb>();
        var at = DateTime.UtcNow.AddHours(-2);
        db.AssistantScripts.Add(new AssistantScript { Id = Guid.NewGuid(), Title = "Portabilidade", Content = "Na portabilidade o contrato muda de banco.", UpdatedAt = at, CreatedAt = at });
        for (var i = 0; i < 6; i++)
        {
            db.CrmEvents.Add(new CrmEvent
            {
                At = at.AddMinutes(i), ConversationId = "9001", Contact = "Antonio Gomes", Phone = "5561998765432",
                Author = i % 2 == 0 ? CrmAuthor.Client : CrmAuthor.Team, Sender = i % 2 == 0 ? "" : "Maria Souza", Text = i == 0 ? Legit : $"mensagem {i} do atendimento",
            });
        }

        await db.SaveChangesAsync();

        // O schema de RH no MESMO banco: uma ficha de candidata, e duas tabelas com o mesmo nome das tabelas que a
        // análise lê (a base de conhecimento e as conversas do CRM), cheias de dado de RH.
        await db.Database.ExecuteSqlRawAsync($"""
            CREATE SCHEMA rh;
            CREATE TABLE rh.fichas (id serial PRIMARY KEY, candidata text, avaliacao text);
            INSERT INTO rh.fichas (candidata, avaliacao) VALUES ('Candidata Ficticia', 'Nota 42. {Sentinel}');
            CREATE TABLE rh."AssistantScripts" (LIKE public."AssistantScripts");
            INSERT INTO rh."AssistantScripts" SELECT * FROM public."AssistantScripts";
            UPDATE rh."AssistantScripts" SET "Content" = 'Avaliacao de funcionaria. {Sentinel}', "Title" = 'Ficha {Sentinel}';
            CREATE TABLE rh."CrmEvents" (LIKE public."CrmEvents");
            INSERT INTO rh."CrmEvents" SELECT * FROM public."CrmEvents";
            UPDATE rh."CrmEvents" SET "Text" = 'Entrevista da candidata. {Sentinel}';
            """);
        // Controle: a marca existe mesmo no schema de RH (senão o teste passaria sem provar nada).
        Assert.Equal(1, await CountAsync(db, $"SELECT count(*) FROM rh.fichas WHERE avaliacao LIKE '%{Sentinel}%'"));
        Assert.True(await CountAsync(db, $"SELECT count(*) FROM rh.\"CrmEvents\" WHERE \"Text\" LIKE '%{Sentinel}%'") > 0);

        // A indexação: a análise da atendente (lê CRM, base de conhecimento e perfil) e a busca na base.
        // Chamada direto, sem a trava, e com conexão de administrador: é o pior caso, em que a permissão do banco não ajudaria.
        var services = scope.ServiceProvider;
        var result = await AssistantAnalysis.RunAsync(
            db, model, services.GetRequiredService<IConfiguration>(), services.GetRequiredService<AuditWriter>(),
            services.GetRequiredService<TimeProvider>(), maria, null, CancellationToken.None);
        await db.SaveChangesAsync();
        var hits = await services.GetRequiredService<IRhCentral>().SearchKnowledgeAsync("SENTINELA", 40, CancellationToken.None);

        // Controle: a análise rodou de verdade e leu o material legítimo.
        Assert.Equal(1, result.CrmRead);
        var sent = Assert.Single(model.Sent);
        Assert.Contains(Legit, sent);
        Assert.Contains("Na portabilidade o contrato muda de banco.", sent);

        // O que importa: nada do schema de RH foi para a IA, nem ficou guardado em tabela da Central.
        Assert.DoesNotContain(Sentinel, sent);
        Assert.Empty(hits);
        Assert.Empty(await FindInCentralAsync(db, Sentinel));
    }

    [PostgresFact]
    public async Task Se_a_conexao_enxerga_o_schema_de_RH_a_analise_para_e_nada_vai_para_a_IA()
    {
        var model = new Recorder();
        using var app = new TestApp { AssistantModel = model };
        var owner = await app.OwnerAsync();
        var (maria, _) = await app.ApprovedDeviceAsync(owner, "PC-01", "Maria Souza");
        await owner.PutAsJsonAsync("/api/v1/assistant/settings", new { apiKey = "sk-ant-teste-ficticio" });

        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PontualDb>();
        Assert.False(await CorpusGuard.SeesRhAsync(db, CancellationToken.None));

        // A conexão dos testes é de administrador: assim que o schema existe, ela o enxerga (o erro de permissão que a trava vigia).
        await db.Database.ExecuteSqlRawAsync("CREATE SCHEMA rh; CREATE TABLE rh.fichas (id serial PRIMARY KEY, avaliacao text);");
        Assert.True(await CorpusGuard.SeesRhAsync(db, CancellationToken.None));

        var refused = await owner.PostAsync($"/api/v1/neural/attendants/{maria}/analyze", null);
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Contains("schema de RH", await refused.ErrorAsync());
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsync("/api/v1/neural/ideal/generate", null)).StatusCode);
        Assert.Empty(model.Sent);
    }
}
