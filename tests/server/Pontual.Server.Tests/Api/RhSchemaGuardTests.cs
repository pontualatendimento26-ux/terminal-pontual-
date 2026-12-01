using System.Diagnostics;
using Npgsql;

namespace Pontual.Server.Tests.Api;

/// <summary>
/// Central de RH, tarefas P3 e P4: as travas do schema rh (docs/central-rh/migrations/003_guardas.sql).
/// Aplica as migrations de verdade num banco só deste teste e confere que o banco recusa atributo pessoal
/// e dado que identifica cliente. Só roda no Postgres. Tudo aqui é FICTÍCIO.
/// </summary>
public sealed class RhSchemaGuardTests : IDisposable
{
    private static readonly string? Admin = Environment.GetEnvironmentVariable("PONTUAL_TEST_POSTGRES") is { Length: > 0 } admin ? admin : null;
    // O prefixo é o mesmo dos outros testes: banco que sobrar é apagado na execução seguinte.
    private readonly string _database = $"pontual_teste_rh_{Guid.NewGuid():N}";
    private NpgsqlConnection? _connection;

    private static string Migrations()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !Directory.Exists(Path.Combine(folder.FullName, "docs", "central-rh", "migrations")))
        {
            folder = folder.Parent;
        }

        return Path.Combine(folder?.FullName ?? throw new InvalidOperationException("Pasta docs/central-rh/migrations não encontrada."), "docs", "central-rh", "migrations");
    }

    private static string Psql()
    {
        if (Environment.GetEnvironmentVariable("PONTUAL_PSQL") is { Length: > 0 } configured)
        {
            return configured;
        }

        var installed = Directory.Exists(@"F:\Program Files\PostgreSQL")
            ? Directory.GetFiles(@"F:\Program Files\PostgreSQL", "psql.exe", SearchOption.AllDirectories).FirstOrDefault()
            : null;
        return installed ?? "psql";
    }

    private void Run(string file)
    {
        var builder = new NpgsqlConnectionStringBuilder(Admin);
        var start = new ProcessStartInfo(Psql())
        {
            RedirectStandardError = true, RedirectStandardOutput = true, UseShellExecute = false,
        };
        foreach (var argument in (string[])["-h", builder.Host ?? "localhost", "-p", builder.Port.ToString(), "-U", builder.Username ?? "postgres", "-d", _database, "-v", "ON_ERROR_STOP=1", "-q", "-f", Path.Combine(Migrations(), file)])
        {
            start.ArgumentList.Add(argument);
        }

        start.Environment["PGPASSWORD"] = builder.Password;
        start.Environment["PGCLIENTENCODING"] = "UTF8";
        using var process = Process.Start(start)!;
        var error = process.StandardError.ReadToEnd();
        process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        Assert.True(process.ExitCode == 0, $"{file}: {error}");
    }

    /// <summary>O banco do teste com o schema rh como na produção: 001 (tabelas), 002 (permissões) e 003 (travas).</summary>
    private NpgsqlConnection Open()
    {
        if (_connection is not null)
        {
            return _connection;
        }

        using (var admin = new NpgsqlConnection(Admin))
        {
            admin.Open();
            using var create = admin.CreateCommand();
            create.CommandText = $"CREATE DATABASE \"{_database}\"";
            create.ExecuteNonQuery();
        }

        _connection = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(Admin) { Database = _database }.ConnectionString);
        _connection.Open();
        // O 000 não roda aqui: ele troca a senha dos usuários do RH, que valem para o Postgres inteiro.
        Exec("CREATE SCHEMA rh; ALTER SCHEMA rh OWNER TO rh_dono; GRANT USAGE ON SCHEMA rh TO rh_app, rh_avaliador");
        Run("001_tabelas.sql");
        Run("004_usuarios_e_sessoes.sql");
        Run("002_permissoes.sql");
        Run("003_guardas.sql");
        return _connection;
    }

    private void Exec(string sql)
    {
        using var command = Open().CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private string Refused(string sql)
    {
        var error = Assert.Throws<PostgresException>(() => Exec(sql));
        return error.MessageText + " " + error.ConstraintName;
    }

    private List<string> Columns(string condition)
    {
        using var command = Open().CreateCommand();
        command.CommandText =
            "SELECT c.relname || '.' || a.attname FROM pg_attribute a JOIN pg_class c ON c.oid = a.attrelid JOIN pg_namespace n ON n.oid = c.relnamespace "
            + $"WHERE n.nspname = 'rh' AND c.relkind IN ('r', 'p', 'v', 'm') AND a.attnum > 0 AND NOT a.attisdropped AND {condition} ORDER BY 1";
        using var reader = command.ExecuteReader();
        var found = new List<string>();
        while (reader.Read())
        {
            found.Add(reader.GetString(0));
        }

        return found;
    }

    private const string Persona = "INSERT INTO rh.persona_versoes (id, numero, ficticio) VALUES ('00000000-0000-0000-0000-000000000001', 1, true)";

    private static string Competence(string ancoras, string evidencias) =>
        "INSERT INTO rh.persona_competencias (persona_versao_id, codigo, nome, peso, ancoras, evidencias) "
        + $"VALUES ('00000000-0000-0000-0000-000000000001', 'c' || gen_random_uuid(), 'Condução', 20, '{ancoras}'::jsonb, '{evidencias}'::jsonb)";

    [PostgresFact]
    public void P4_nao_existe_lugar_para_atributo_pessoal_na_persona_nem_na_nota()
    {
        // O teste que falha se alguém criar um campo desses: nenhuma coluna do schema rh tem nome de atributo pessoal.
        Assert.Empty(Columns("rh.nome_de_atributo_pessoal(a.attname)"));

        // E o banco recusa quem tentar criar.
        Assert.Contains("atributo pessoal", Refused("ALTER TABLE rh.candidatas ADD COLUMN idade integer"));
        Assert.Contains("atributo pessoal", Refused("ALTER TABLE rh.avaliacoes ADD COLUMN \"Gênero\" text"));
        Assert.Contains("atributo pessoal", Refused("CREATE TABLE rh.perfil_extra (id integer, estado_civil text)"));
        Assert.Contains("atributo pessoal", Refused("ALTER TABLE rh.candidatas RENAME COLUMN contato TO sotaque"));
        Assert.Contains("atributo pessoal", Refused("CREATE VIEW rh.visao AS SELECT 1 AS faixa_etaria"));
        // Coluna comum continua podendo ser criada.
        Exec("ALTER TABLE rh.candidatas ADD COLUMN observacao_do_processo text");

        // Nem como chave dentro do JSON da persona, da nota ou do questionário.
        Exec(Persona);
        Assert.Contains("p4_sem_atributo_pessoal", Refused(Competence("""{"1": "ruim", "idade": "jovem"}""", "[]")));
        Assert.Contains("p4_sem_atributo_pessoal", Refused(Competence("{}", """[{"trecho": "ok", "detalhe": {"Estado Civil": "casada"}}]""")));
        Assert.Contains("p4_sem_atributo_pessoal", Refused("""INSERT INTO rh.questionario_equipe (atendente_codigo, respostas) VALUES ('atd-000000000001', '{"conducao": 4, "sotaque": "forte"}')"""));
        Assert.Contains("p4_sem_atributo_pessoal", Refused("""UPDATE rh.persona_versoes SET candidatas_novas = '[{"codigo": "x", "genero": "f"}]' WHERE numero = 1"""));
        // O que é comportamento entra.
        Exec(Competence("""{"1": "não conduz", "5": "conduz até o próximo passo"}""", """[{"caso": "caso-8c1e04a7b9f2", "trecho": "Posso seguir com a simulação?"}]"""));

        // A exceção escrita: o perfil do cliente SINTÉTICO tem faixa etária, e só existe como sintético.
        Exec("""INSERT INTO rh.personas_cliente (codigo, perfil, temperamento) VALUES ('PC-01', '{"faixa_etaria": "60 a 69 anos", "tipo_beneficio": "aposentadoria do INSS"}', 'desconfiado')""");
        Refused("""INSERT INTO rh.personas_cliente (codigo, sintetica) VALUES ('PC-02', false)""");
    }

    [PostgresFact]
    public void P3_nenhum_campo_identificavel_de_cliente_cabe_no_schema_de_RH()
    {
        // O teste que falha se um campo identificável de cliente aparecer: nenhuma coluna para documento, telefone, contrato…
        Assert.Empty(Columns("rh.nome_de_dado_de_cliente(a.attname)"));

        Assert.Contains("identifica cliente", Refused("ALTER TABLE rh.simulacoes ADD COLUMN cpf_cliente text"));
        Assert.Contains("identifica cliente", Refused("ALTER TABLE rh.persona_competencias ADD COLUMN telefone text"));
        Assert.Contains("identifica cliente", Refused("CREATE TABLE rh.atendimentos (id integer, nome_cliente text, numero_contrato text)"));

        // Nem como chave de JSON, inclusive no perfil do cliente sintético.
        Exec(Persona);
        Assert.Contains("p3_sem_chave_de_cliente", Refused(Competence("{}", """[{"trecho": "ok", "cpf": "x"}]""")));
        Assert.Contains("p3_sem_chave_de_cliente", Refused("""INSERT INTO rh.personas_cliente (codigo, perfil) VALUES ('PC-01', '{"telefone": "x"}')"""));

        // Nem no conteúdo de onde trecho de atendimento pode ser copiado.
        foreach (var leaked in (string[])["CPF 529.982.247-25", "liga no (61) 99876-5432", "52998224725", "fulano@exemplo.com.br", "CNPJ 12.345.678/0001-95"])
        {
            Assert.Contains("p3_sem_dado_identificavel", Refused(Competence("{}", $$"""[{"caso": "caso-8c1e04a7b9f2", "trecho": "{{leaked}}"}]""")));
        }

        Assert.Contains("p3_sem_dado_identificavel", Refused("""INSERT INTO rh.personas_cliente (codigo, texto) VALUES ('PC-01', 'Cliente do telefone 61 3333-4444.')"""));
        Assert.Contains("p3_sem_dado_identificavel", Refused("""UPDATE rh.persona_versoes SET base_descricao = 'conversa de 529.982.247-25' WHERE numero = 1"""));

        // O trecho já anônimo, com valor em dinheiro, data e os marcadores do anonimizador, entra.
        Exec(Competence("{}", """[{"caso": "caso-8c1e04a7b9f2", "trecho": "Oi [CLIENTE]! Sua parcela fica R$ 1.250,00 em 84 vezes, a partir de 05/12/2026. Me passa o [CPF]?"}]"""));
        // O contato e o nome da CANDIDATA não são dado de cliente.
        Exec("INSERT INTO rh.vagas (id, titulo, persona_versao_id) VALUES ('00000000-0000-0000-0000-000000000002', 'Atendente', '00000000-0000-0000-0000-000000000001')");
        Exec("INSERT INTO rh.candidatas (vaga_id, nome, contato, ficticio) VALUES ('00000000-0000-0000-0000-000000000002', 'Candidata Fictícia', '(61) 99876-5432', true)");
    }

    [PostgresFact]
    public void As_travas_nao_atrapalham_quem_cria_tabela_fora_do_schema_de_RH()
    {
        // A Central do TI cria tabelas no schema public com um usuário que não enxerga o rh: tem de continuar podendo.
        Exec("GRANT CREATE, USAGE ON SCHEMA public TO central_ti");
        Exec("SET ROLE central_ti");
        try
        {
            Exec("CREATE TABLE public.tabela_da_central (id integer, idade integer, cpf text)");
            Exec("ALTER TABLE public.tabela_da_central ADD COLUMN telefone text");
        }
        finally
        {
            Exec("RESET ROLE");
        }
    }

    [PostgresFact]
    public void Usuarios_e_sessoes_so_o_servico_do_RH_le_grava_e_apaga()
    {
        Exec("SET ROLE rh_app");
        try
        {
            Exec("INSERT INTO rh.usuarios (id, tipo, login, nome, senha_hash, ativo, criado_por, criado_em) VALUES ('00000000-0000-0000-0000-00000000000a', 'rh', 'ana.rh', 'Ana Fictícia', 'resumo', true, 'ti', now())");
            Exec("INSERT INTO rh.sessoes (token_hash, usuario_id, tipo, nome, login, expira_em, criada_em) VALUES ('h1', '00000000-0000-0000-0000-00000000000a', 'rh', 'Ana Fictícia', 'ana.rh', now() + interval '8 hours', now())");
            // Sessão de TI: sem linha em rh.usuarios (a senha é conferida na Central do TI).
            Exec("INSERT INTO rh.sessoes (token_hash, tipo, nome, login, expira_em, criada_em) VALUES ('h2', 'ti', 'Paulo', 'paulo@pontual.test', now() + interval '8 hours', now())");
            Exec("UPDATE rh.usuarios SET ativo = false WHERE login = 'ana.rh'");
            Exec("DELETE FROM rh.sessoes WHERE token_hash = 'h1'");
            // Candidato exige a candidata; RH não pode ter uma; TI não é tipo de usuário guardado.
            Refused("INSERT INTO rh.usuarios (id, tipo, login, nome, senha_hash, ativo, criado_por, criado_em) VALUES (gen_random_uuid(), 'candidato', 'c1', 'C', 'r', true, 'ti', now())");
            Refused("INSERT INTO rh.usuarios (id, tipo, login, nome, senha_hash, ativo, criado_por, criado_em) VALUES (gen_random_uuid(), 'ti', 't1', 'T', 'r', true, 'ti', now())");
            Refused("INSERT INTO rh.usuarios (id, tipo, login, nome, senha_hash, ativo, criado_por, criado_em) VALUES (gen_random_uuid(), 'rh', 'ana.rh', 'Outra', 'r', true, 'ti', now())");
        }
        finally
        {
            Exec("RESET ROLE");
        }

        // O outro usuário do RH não lê resumo de senha nem de token; o usuário da Central do TI não enxerga nada.
        foreach (var role in (string[])["rh_avaliador", "central_ti"])
        {
            Exec($"SET ROLE {role}");
            try
            {
                Assert.Equal("42501", Assert.Throws<PostgresException>(() => Exec("SELECT count(*) FROM rh.usuarios")).SqlState);
                Assert.Equal("42501", Assert.Throws<PostgresException>(() => Exec("SELECT count(*) FROM rh.sessoes")).SqlState);
            }
            finally
            {
                Exec("RESET ROLE");
            }
        }
    }

    public void Dispose()
    {
        if (_connection is null || Admin is null)
        {
            return;
        }

        _connection.Dispose();
        NpgsqlConnection.ClearAllPools();
        using var admin = new NpgsqlConnection(Admin);
        admin.Open();
        using var drop = admin.CreateCommand();
        drop.CommandText = $"DROP DATABASE IF EXISTS \"{_database}\" WITH (FORCE)";
        drop.ExecuteNonQuery();
    }
}
