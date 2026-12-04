using Microsoft.EntityFrameworkCore;
using Npgsql;
using Pontual.Server.Api;

namespace Pontual.Server.Data;

/// <summary>
/// A blindagem do aprendizado da Central contra o schema de RH, que mora no MESMO banco (tarefa N1).
/// Dado de RH (candidata, ficha, nota, avaliação de funcionária) nunca entra no que a IA lê ou aprende.
/// São três camadas, e cada uma vale sozinha:
/// 1. Lista de permissão: a Central só conhece as tabelas de <see cref="Tables"/>. Tabela nova tem de ser
///    declarada aqui, senão o teste da lista falha. Nada na Central varre o banco atrás de tabelas.
/// 2. Caminho fixo: a conexão só procura nomes no schema <c>public</c> (<see cref="Pin"/>). Uma tabela de RH
///    com o mesmo nome de uma tabela da operação nunca é lida no lugar dela.
/// 3. Trava: se a conexão da Central enxergar o schema de RH (<see cref="SeesRhAsync"/>), o aprendizado para
///    até a permissão do banco ser corrigida. No banco, o usuário da Central não tem acesso a esse schema.
/// </summary>
public static class CorpusGuard
{
    public const string RhSchema = "rh";

    public const string Refusal =
        "A análise está parada: a conexão da Central está enxergando o schema de RH do banco. Tire essa permissão do usuário da Central antes de analisar.";

    /// <summary>As tabelas da Central, todas no schema padrão. É a lista de permissão.</summary>
    public static readonly IReadOnlyList<string> Tables =
    [
        "Admins", "Alerts", "AppDecisions", "AssistantFeedback", "AssistantMessages", "AssistantProfiles", "AssistantScripts",
        "AssistantUsage", "AttendantInsightHistory", "AttendantInsights", "Audit", "ChromeDeviceSites", "ChromeSites",
        "CoverageReplies", "AgreementSales", "CommunicationExamples", "CrmEvents", "CrmOutcomes", "CrmReplies", "DeviceApps", "Devices", "EnrollmentCodes", "FunnelGreetings", "FunnelLeads", "FunnelTypes", "History", "Items",
        "KnowledgeLinks", "KnowledgeSuggestions", "ManualVersions", "NexusConsultas", "Notifications", "ObservedHosts", "RhApiKeys", "RhTokens", "RhPersonas", "RhPersonaVersions", "RhQuestions", "SavedTexts",
        "ScreenRecordings", "Sessions", "Settings", "StickyNotes", "TextSettings", "WhatsAppCaptures",
    ];

    /// <summary>A mesma conexão, procurando nomes só no schema <c>public</c>.</summary>
    public static string Pin(string connection) =>
        new NpgsqlConnectionStringBuilder(connection) { SearchPath = "public" }.ConnectionString;

    /// <summary>Verdadeiro se o schema de RH existe neste banco e a conexão da Central consegue entrar nele.</summary>
    public static async Task<bool> SeesRhAsync(PontualDb db, CancellationToken ct)
    {
        if (!db.Database.IsNpgsql())
        {
            return false;
        }

        var connection = db.Database.GetDbConnection();
        await db.Database.OpenConnectionAsync(ct);
        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText =
                $"SELECT COALESCE((SELECT has_schema_privilege(current_user, n.oid, 'USAGE') FROM pg_namespace n WHERE n.nspname = '{RhSchema}'), false)";
            return await command.ExecuteScalarAsync(ct) is true;
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }

    /// <summary>Recusa o pedido de análise feito no painel enquanto a trava estiver acionada.</summary>
    public static async Task DemandAsync(PontualDb db, CancellationToken ct)
    {
        if (await SeesRhAsync(db, ct))
        {
            throw ApiError.Conflict(Refusal);
        }
    }
}
