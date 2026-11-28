using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Pontual.Server.Data;

/// <summary>
/// Pasta "data" da Central: onde ficam os arquivos dos documentos, os papéis de parede e o pontual.db antigo.
/// Com o SQLite era a pasta do arquivo do banco; com o Postgres o banco não é arquivo, então ela vem daqui.
/// </summary>
public sealed record DataFolder(string Path)
{
    /// <summary>Pasta "data" configurada (Database:Path aponta para o pontual.db; a pasta é a dele).</summary>
    public static DataFolder From(IConfiguration configuration) => new(System.IO.Path.GetDirectoryName(SqlitePath(configuration))!);

    public static string SqlitePath(IConfiguration configuration)
    {
        var configured = configuration["Database:Path"];
        return string.IsNullOrWhiteSpace(configured)
            ? System.IO.Path.Combine(AppContext.BaseDirectory, "data", "pontual.db")
            : System.IO.Path.GetFullPath(configured);
    }

    /// <summary>A pasta "data" vista a partir de um contexto do banco (rotas que só recebem o <c>db</c>).</summary>
    public static string Of(PontualDb db)
    {
        var services = db.GetService<IDbContextOptions>().FindExtension<CoreOptionsExtension>()?.ApplicationServiceProvider;
        if (services?.GetService<DataFolder>() is { } folder)
        {
            return folder.Path;
        }

        var source = System.IO.Path.GetFullPath(db.Database.GetDbConnection().DataSource);
        return System.IO.Path.GetDirectoryName(source) ?? AppContext.BaseDirectory;
    }
}
