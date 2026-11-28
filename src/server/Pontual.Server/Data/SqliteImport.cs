using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore;

namespace Pontual.Server.Data;

/// <summary>
/// Passagem única do SQLite para o Postgres. Roda quando a Central inicia no Postgres pela primeira vez
/// (sem a marca <see cref="Mark"/>): o pontual.db antigo é copiado inteiro, tabela por tabela, numa única
/// transação. Se qualquer contagem não bater, nada fica gravado e a Central não sobe (o pontual.db continua
/// intacto, só é lido). Como roda com a Central antiga já parada, nenhum dado gravado no meio se perde.
/// </summary>
public static class SqliteImport
{
    public const string Mark = "_pontual_importado_do_sqlite";

    public static async Task RunIfNeededAsync(PontualDb pg, string sqlitePath, ILogger logger)
    {
        if (await MarkExistsAsync(pg))
        {
            return;
        }

        if (!File.Exists(sqlitePath))
        {
            // Instalação nova, sem banco antigo: só cria as tabelas e a marca.
            await using var fresh = await pg.Database.BeginTransactionAsync();
            await CreateSchemaAsync(pg);
            await WriteMarkAsync(pg, "instalacao nova", 0);
            await fresh.CommitAsync();
            return;
        }

        // Cópia consistente do SQLite (inclui o que ainda está no -wal); o original não é tocado.
        var snapshot = Path.Combine(Path.GetDirectoryName(sqlitePath)!, $"pontual-copia-para-postgres-{DateTime.UtcNow:yyyyMMddHHmmss}.db");
        using (var source = new SqliteConnection($"Data Source={sqlitePath};Mode=ReadOnly"))
        using (var target = new SqliteConnection($"Data Source={snapshot}"))
        {
            source.Open();
            target.Open();
            source.BackupDatabase(target);
        }

        SqliteConnection.ClearAllPools();
        try
        {
            await using var from = new PontualDb(new DbContextOptionsBuilder<PontualDb>().UseSqlite($"Data Source={snapshot};Mode=ReadOnly").Options);
            await using var transaction = await pg.Database.BeginTransactionAsync();
            await CreateSchemaAsync(pg);

            var expected = new List<(string Table, int Count)>();
            foreach (var entity in from.Model.GetEntityTypes().Where(e => !e.IsOwned() && e.GetTableName() is not null))
            {
                var set = (IQueryable<object>)typeof(DbContext).GetMethod(nameof(DbContext.Set), Type.EmptyTypes)!
                    .MakeGenericMethod(entity.ClrType).Invoke(from, null)!;
                var rows = await set.AsNoTracking().ToListAsync();
                pg.AddRange(rows);
                expected.Add((entity.GetTableName()!, rows.Count));
            }

            // Um SaveChanges só: o EF põe os INSERT na ordem das chaves estrangeiras.
            await pg.SaveChangesAsync();
            pg.ChangeTracker.Clear();

            var total = 0;
            foreach (var (table, count) in expected)
            {
                var copied = await CountAsync(pg, table);
                if (copied != count)
                {
                    throw new InvalidOperationException($"Passagem para o Postgres: a tabela {table} tem {count} linha(s) no SQLite e {copied} no Postgres. Nada foi gravado.");
                }

                total += count;
                logger.LogInformation("Postgres: {Table} = {Count} linha(s) copiadas do SQLite", table, count);
            }

            await FixIdentitySequencesAsync(pg);
            await WriteMarkAsync(pg, Path.GetFileName(sqlitePath), total);
            await transaction.CommitAsync();
            logger.LogWarning("Postgres: {Total} linha(s) copiadas de {Path}. O pontual.db antigo foi mantido como estava.", total, sqlitePath);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            try
            {
                File.Delete(snapshot);
            }
            catch (IOException)
            {
                // Cópia temporária; se ficar presa, sobra na pasta data e pode ser apagada à mão.
            }
        }
    }

    private static async Task CreateSchemaAsync(PontualDb pg)
    {
        foreach (var statement in pg.Database.GenerateCreateScript().Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            await Exec(pg, statement);
        }
    }

    /// <summary>As chaves numéricas vieram prontas do SQLite; o contador do Postgres precisa continuar depois da maior.</summary>
    private static async Task FixIdentitySequencesAsync(PontualDb pg)
    {
        foreach (var entity in pg.Model.GetEntityTypes().Where(e => !e.IsOwned() && e.GetTableName() is not null))
        {
            var key = entity.FindPrimaryKey();
            if (key is not { Properties: [{ ClrType: var type, ValueGenerated: Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.OnAdd } property] }
                || (type != typeof(long) && type != typeof(int)))
            {
                continue;
            }

            var table = entity.GetTableName()!;
            var column = property.GetColumnName();
            await Exec(pg, $"SELECT setval(pg_get_serial_sequence('\"{table}\"', '{column}'), COALESCE((SELECT MAX(\"{column}\") FROM \"{table}\"), 0) + 1, false)");
        }
    }

    private static async Task<bool> MarkExistsAsync(PontualDb pg)
    {
        var connection = pg.Database.GetDbConnection();
        await pg.Database.OpenConnectionAsync();
        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = $"SELECT to_regclass('\"{Mark}\"') IS NOT NULL";
            return (bool)(await command.ExecuteScalarAsync())!;
        }
        finally
        {
            await pg.Database.CloseConnectionAsync();
        }
    }

    private static async Task<long> CountAsync(PontualDb pg, string table)
    {
        var connection = pg.Database.GetDbConnection();
        await using var command = connection.CreateCommand();
        command.Transaction = pg.Database.CurrentTransaction?.GetDbTransaction();
        command.CommandText = $"SELECT COUNT(*) FROM \"{table}\"";
        return (long)(await command.ExecuteScalarAsync())!;
    }

    private static async Task WriteMarkAsync(PontualDb pg, string origin, int rows)
    {
        await Exec(pg, $"CREATE TABLE \"{Mark}\" (\"Em\" timestamp NOT NULL, \"Origem\" text NOT NULL, \"Linhas\" integer NOT NULL)");
        await pg.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO \"_pontual_importado_do_sqlite\" (\"Em\", \"Origem\", \"Linhas\") VALUES ({DateTime.UtcNow}, {origin}, {rows})");
    }

    // Texto gerado pelo EF a partir do modelo, ou fixo deste arquivo; não contém dado de fora.
    private static Task Exec(PontualDb pg, string sql)
    {
#pragma warning disable EF1002
        return pg.Database.ExecuteSqlRawAsync(sql.Replace("{", "{{").Replace("}", "}}"));
#pragma warning restore EF1002
    }
}
