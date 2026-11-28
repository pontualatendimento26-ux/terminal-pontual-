namespace Pontual.Server.Data;

/// <summary>
/// Qual banco a Central usa. "Database:Provider" = "postgres" liga o Postgres (conexão em "Database:Postgres");
/// qualquer outro valor, ou nada, mantém o SQLite em data\pontual.db. Voltar ao SQLite é só tirar o banco.json.
/// </summary>
public static class DatabaseProvider
{
    public static bool IsPostgres(IConfiguration configuration) =>
        string.Equals(configuration["Database:Provider"], "postgres", StringComparison.OrdinalIgnoreCase);

    public static string PostgresConnection(IConfiguration configuration) =>
        configuration["Database:Postgres"] is { Length: > 0 } connection
            ? CorpusGuard.Pin(connection)
            : throw new InvalidOperationException("Database:Provider é postgres, mas Database:Postgres (a conexão) está vazio.");
}
