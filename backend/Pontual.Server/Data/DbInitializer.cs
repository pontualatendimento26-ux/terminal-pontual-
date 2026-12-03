using Microsoft.EntityFrameworkCore;
using Pontual.Domain.Audit;
using Pontual.Server.Api;
using Pontual.Server.Assistant;

namespace Pontual.Server.Data;

public static partial class DbInitializer
{
    private const string Banks = "Bancos e promotoras";
    private const string Communication = "Comunicação";
    private const string Tools = "Pontual e ferramentas";

    private sealed record Seed(string Name, string Url, string Group, params string[] ExtraHosts);

    // docs/APLICATIVOS-E-SITES.md, seção 2: domínio + página de entrada. O Excel fica de fora (é programa).
    private static readonly Seed[] InitialSites =
    [
        new("Safra", "https://epfweb.safra.com.br/Home/Login", Banks),
        new("Quero Mais Consignado", "https://portaldecredito.queromaisconsignado.com.br/login", Banks),
        new("Teddy Consig360", "https://teddy.consig360.com.br/", Banks),
        new("Nossa Fintech", "https://fintechdocorban.nossafintech.com.br/home/overview", Banks),
        new("Digio", "https://funcaoconsig.digio.com.br/FIMENU/Login/AC.UI.LOGIN.aspx", Banks),
        new("C6 Consig", "https://c6.c6consig.com.br/WebAutorizador/Login/AC.UI.LOGIN.aspx", Banks),
        new("Parceiro Santander", "https://www.parceirosantander.com.br/spa-base/landing-page", Banks),
        new("Red Consig", "https://esteira.redconsig.com.br/solicitacao-saldo-aprovadas", Banks),
        new("Bem Promotora", "https://bemweb.bempromotora.com.br/autenticacao/login", Banks),
        new("Meu CashCard", "https://front.meucashcard.com.br/WebAppBPOCartao/", Banks),
        new("Aki Promotora", "https://akipromotora.app/WebFIMenuMVC/Login/AC.UI.LOGIN.aspx", Banks),
        new("Pan Consig", "https://panconsig.pansolucoes.com.br/WebAutorizador/", Banks),
        new("Banco do Brasil Correspondente", "https://correspondente.bb.com.br/cbo-portal-acesso/", Banks),
        new("Paraná Banco", "https://front.paranabanco.b.br/login", Banks),
        new("Finanto JoinBank", "https://finanto.joinbank.com.br/", Banks),
        new("Daycoval Consignado", "https://consignado.daycoval.com.br/Autorizador/", Banks),
        new("Daycoval Portal de Crédito", "https://portaldecredito.daycoval.com.br/login", Banks),
        new("WhatsApp Web", "https://web.whatsapp.com/", Communication),
        new("Gmail", "https://mail.google.com/", Communication, "accounts.google.com"),
        new("Sistema interno", "http://192.168.0.243:3000/html/login.html", Tools),
        new("Site da Pontual", "https://www.pontualconsig.com.br/index.html", Tools),
    ];

    /// <summary>
    /// O banco é criado por <c>EnsureCreated</c>, que não mexe num banco que já existe. As tabelas que
    /// entraram depois da primeira instalação (as da assistente) são criadas aqui, com o mesmo comando
    /// que o EF geraria, só que com "IF NOT EXISTS". Nada é alterado nas tabelas antigas.
    /// </summary>
    private static async Task CreateMissingTablesAsync(PontualDb db)
    {
        string[] added =
        [
            "TextSettings", "AssistantScripts", "AssistantProfiles", "AssistantMessages",
            "KnowledgeLinks", "KnowledgeSuggestions", "AssistantFeedback", "AttendantInsights", "WhatsAppCaptures", "CoverageReplies",
            "ChromeSites", "ChromeDeviceSites", "AppDecisions", "DeviceApps", "AssistantUsage", "ScreenRecordings", "CrmEvents", "CrmReplies",
            "NexusConsultas", "SavedTexts", "StickyNotes", "AttendantInsightHistory", "ManualVersions", "RhApiKeys", "CrmOutcomes", "AgreementSales", "CommunicationExamples", "FunnelTypes", "FunnelGreetings", "FunnelLeads", "RhQuestions", "RhPersonas", "RhPersonaVersions", "RhTokens",
        ];

        foreach (var statement in Statements(db))
        {
            string? sql = null;
            if (added.Any(table => statement.StartsWith($"CREATE TABLE \"{table}\"", StringComparison.Ordinal)))
            {
                sql = "CREATE TABLE IF NOT EXISTS" + statement["CREATE TABLE".Length..];
            }
            else if (added.Any(table => statement.Contains($" ON \"{table}\"", StringComparison.Ordinal)))
            {
                foreach (var start in (string[])["CREATE UNIQUE INDEX", "CREATE INDEX"])
                {
                    if (statement.StartsWith(start + " ", StringComparison.Ordinal))
                    {
                        sql = start + " IF NOT EXISTS" + statement[start.Length..];
                        break;
                    }
                }
            }

            if (sql is not null)
            {
                await RunAsync(db, sql);
            }
        }
    }

    private static string[] Statements(PontualDb db) =>
        db.Database.GenerateCreateScript().Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    // Texto gerado pelo próprio EF a partir do modelo, ou fixo deste arquivo; não contém dado de fora.
    private static Task RunAsync(PontualDb db, string sql)
    {
#pragma warning disable EF1002
        return db.Database.ExecuteSqlRawAsync(sql.Replace("{", "{{").Replace("}", "}}"));
#pragma warning restore EF1002
    }

    /// <summary>
    /// A tabela dos roteiros ganhou colunas quando virou a base de conhecimento (tipo, banco, categoria,
    /// arquivo…). Num banco criado antes, cada coluna que falta é acrescentada com um valor padrão; as linhas
    /// e as colunas antigas não são tocadas.
    /// </summary>
    private static async Task AddMissingColumnsAsync(PontualDb db, string table)
    {
        var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var connection = db.Database.GetDbConnection();
        await db.Database.OpenConnectionAsync();
        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = db.Database.IsNpgsql()
                ? $"SELECT column_name FROM information_schema.columns WHERE table_schema = current_schema() AND table_name = '{table}'"
                : $"PRAGMA table_info(\"{table}\")";
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                existing.Add(reader.GetString(db.Database.IsNpgsql() ? 0 : 1));
            }
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }

        var create = Statements(db).First(s => s.StartsWith($"CREATE TABLE \"{table}\"", StringComparison.Ordinal));
        var addedNow = new List<string>();
        foreach (var raw in create.Split('\n'))
        {
            var line = raw.Trim().TrimEnd(',');
            if (!line.StartsWith('"'))
            {
                continue;
            }

            var name = line[1..line.IndexOf('"', 1)];
            if (existing.Contains(name))
            {
                continue;
            }

            // Coluna obrigatória acrescentada numa tabela com linhas precisa de um valor padrão.
            if (line.Contains("NOT NULL", StringComparison.Ordinal) && !line.Contains("DEFAULT", StringComparison.Ordinal))
            {
                line += DefaultFor(line, db.Database.IsNpgsql());
            }

            await RunAsync(db, $"ALTER TABLE \"{table}\" ADD COLUMN {line}");
            addedNow.Add(name);
        }

        // Os acertos abaixo são de bancos SQLite antigos; o Postgres já nasce com todas as colunas.
        if (table != "AssistantScripts" || addedNow.Count == 0 || db.Database.IsNpgsql())
        {
            return;
        }

        if (addedNow.Contains("StaffOnly"))
        {
            // Planilha enviada antes da marca existir (a de senhas): nunca pode chegar à IA que fala com cliente.
            await RunAsync(db, "UPDATE \"AssistantScripts\" SET \"StaffOnly\" = 1 WHERE lower(\"FileName\") LIKE '%.xlsx' OR lower(\"FileName\") LIKE '%.csv'");
        }

        await RunAsync(db, "UPDATE \"AssistantScripts\" SET \"Kind\" = 'script' WHERE \"Kind\" = ''");
        await RunAsync(db, "UPDATE \"AssistantScripts\" SET \"CreatedAt\" = \"UpdatedAt\" WHERE \"CreatedAt\" = ''");
        await RunAsync(db, "UPDATE \"AssistantScripts\" SET \"Source\" = CASE WHEN \"UpdatedByName\" = 'Sistema' THEN 'sistema' ELSE 'manual' END WHERE \"Source\" = ''");
        if (addedNow.Contains("Bank"))
        {
            // Os roteiros que já existiam têm o banco no título ("Finanto - INSS"): só organiza o que já está escrito.
            var scripts = await db.AssistantScripts.Where(s => s.Bank == "" && s.Category == "").ToListAsync();
            foreach (var script in scripts)
            {
                (script.Bank, script.Category) = BankAndCategory(script.Title);
            }

            await db.SaveChangesAsync();
        }
    }

    private static string DefaultFor(string line, bool postgres)
    {
        if (!postgres)
        {
            return line.Contains(" INTEGER", StringComparison.Ordinal) ? " DEFAULT 0" : " DEFAULT ''";
        }

        var type = line[(line.IndexOf('"', 1) + 1)..].Trim().Split(' ')[0];
        return type switch
        {
            "integer" or "bigint" or "smallint" or "numeric" or "double" or "real" => " DEFAULT 0",
            "boolean" => " DEFAULT FALSE",
            "uuid" => " DEFAULT '00000000-0000-0000-0000-000000000000'",
            "timestamp" => " DEFAULT '0001-01-01 00:00:00'",
            "bytea" => " DEFAULT ''::bytea",
            _ => " DEFAULT ''",
        };
    }

    /// <summary>
    /// O histórico do perfil começou depois dos perfis: quem já tem perfil e ainda não tem nenhuma linha no
    /// histórico ganha a primeira, com o perfil atual e a data em que ele foi escrito (dado real, não estimado).
    /// </summary>
    private static async Task StartInsightHistoryAsync(PontualDb db)
    {
        var have = await db.AttendantInsightHistory.Select(s => s.DeviceId).Distinct().ToListAsync();
        var missing = await db.AttendantInsights.AsNoTracking().Where(i => i.ProfileJson != "" && !have.Contains(i.DeviceId)).ToListAsync();
        if (missing.Count == 0)
        {
            return;
        }

        db.AttendantInsightHistory.AddRange(missing.Select(i => new AttendantInsightSnapshot
        {
            DeviceId = i.DeviceId, At = i.UpdatedAt, ProfileJson = i.ProfileJson, Model = i.Model,
            MessagesAnalyzed = i.MessagesAnalyzed, WhatsAppAnalyzed = i.WhatsAppAnalyzed, CrmAnalyzed = i.CrmAnalyzed,
        }));
        await db.SaveChangesAsync();
    }

    /// <summary>"Finanto - INSS" → ("Finanto", "INSS"). Sem o separador, nada é deduzido.</summary>
    private static (string Bank, string Category) BankAndCategory(string title)
    {
        var cut = title.LastIndexOf(" - ", StringComparison.Ordinal);
        return cut <= 0 ? ("", "") : (title[..cut].Trim(), title[(cut + 3)..].Trim());
    }

    /// <summary>
    /// Carrega uma única vez os roteiros da pasta <c>roteiros-iniciais</c> (ao lado do executável): cada arquivo
    /// .txt vira um roteiro da assistente, com o nome do arquivo como título. Depois disso quem manda é a Central.
    /// </summary>
    private static async Task SeedScriptsAsync(PontualDb db, IServiceProvider services)
    {
        if (await db.TextSettings.AnyAsync(s => s.Key == TextSetting.AssistantScriptsSeeded))
        {
            return;
        }

        var folder = Path.Combine(AppContext.BaseDirectory, "roteiros-iniciais");
        var files = Directory.Exists(folder) ? Directory.GetFiles(folder, "*.txt").Order(StringComparer.Ordinal).ToArray() : [];
        var now = services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;
        var added = 0;
        foreach (var file in files)
        {
            var title = Input.Truncated(Path.GetFileNameWithoutExtension(file), 80);
            var content = AssistantEndpoints.Multiline(await File.ReadAllTextAsync(file));
            if (title.Length == 0 || content.Length == 0)
            {
                continue;
            }

            var (bank, category) = BankAndCategory(title);
            db.AssistantScripts.Add(new AssistantScript
            {
                Id = Guid.NewGuid(), Title = title, Content = content, Bank = bank, Category = category,
                CreatedAt = now, UpdatedAt = now, UpdatedByName = "Sistema", Source = "sistema",
            });
            added++;
        }

        db.TextSettings.Add(new TextSetting { Key = TextSetting.AssistantScriptsSeeded, Value = "1" });
        if (added == 0)
        {
            await db.SaveChangesAsync();
            return;
        }

        await services.GetRequiredService<AuditWriter>().SaveAsync(
            db,
            new AuditInfo(ActorType.System, null, "Sistema", "assistant.script.seed",
                $"Sistema cadastrou os {added} roteiros iniciais da assistente"));
    }

    /// <summary>
    /// Aplica as respostas que o Claude escreveu para as sugestões pendentes (pasta <c>respostas-aprendizado</c>,
    /// um .json com id, resposta e detalhe). Só mexe em sugestão ainda pendente e cada arquivo entra uma vez;
    /// a sugestão continua pendente e só vira conhecimento quando alguém aprova.
    /// </summary>
    private static async Task ApplyAnswersAsync(PontualDb db, IServiceProvider services)
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "respostas-aprendizado");
        if (!Directory.Exists(folder))
        {
            return;
        }

        var mark = await db.TextSettings.FirstOrDefaultAsync(s => s.Key == TextSetting.AssistantAnswersApplied);
        var applied = new HashSet<string>((mark?.Value ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries), StringComparer.OrdinalIgnoreCase);
        var now = services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;
        var changed = 0;
        foreach (var file in Directory.GetFiles(folder, "*.json").Order(StringComparer.Ordinal))
        {
            if (!applied.Add(Path.GetFileName(file)))
            {
                continue;
            }

            using var json = System.Text.Json.JsonDocument.Parse(await File.ReadAllTextAsync(file));
            foreach (var answer in json.RootElement.EnumerateArray())
            {
                if (!Guid.TryParse(answer.GetProperty("id").GetString(), out var id))
                {
                    continue;
                }

                var suggestion = await db.KnowledgeSuggestions.FirstOrDefaultAsync(s => s.Id == id);
                if (suggestion is { Status: SuggestionStatus.Approved, ItemId: { } doneId }
                    && answer.TryGetProperty("categoria", out var doneCategory) && (doneCategory.GetString() ?? "").Length > 0)
                {
                    // Já aprovada por alguém na tela: só completa a categoria do conhecimento, se ficou vazia.
                    var done = await db.AssistantScripts.FirstOrDefaultAsync(s => s.Id == doneId && s.Category == "");
                    if (done is not null)
                    {
                        done.Category = Input.Truncated(doneCategory.GetString()!, 60);
                        changed++;
                    }

                    continue;
                }

                if (suggestion is not { Status: SuggestionStatus.Pending })
                {
                    continue;
                }

                var text = answer.GetProperty("resposta").GetString() ?? "";
                if (text.Length > 0)
                {
                    suggestion.ProposedContent = text.Length > 20_000 ? text[..20_000] : text;
                }

                var detail = answer.GetProperty("detalhe").GetString() ?? "";
                if (detail.Length > 0)
                {
                    suggestion.Detail = detail.Length > 4000 ? detail[..4000] : detail;
                }

                suggestion.UpdatedAt = now;
                changed++;

                // "aprovar": o dono mandou aprovar; vira conhecimento como no botão Aprovar da Central Neural.
                if (answer.TryGetProperty("aprovar", out var approve) && approve.ValueKind == System.Text.Json.JsonValueKind.True
                    && suggestion.ProposedContent.Length > 0 && await db.AssistantScripts.CountAsync() < KnowledgeLimits.Items)
                {
                    var newTitle = answer.TryGetProperty("titulo", out var t) ? t.GetString() ?? "" : "";
                    if (newTitle.Length > 0)
                    {
                        suggestion.Title = Input.Truncated(newTitle, 120);
                    }

                    var newCategory = answer.TryGetProperty("categoria", out var cat) ? cat.GetString() ?? "" : "";
                    if (newCategory.Length > 0)
                    {
                        suggestion.Category = Input.Truncated(newCategory, 60);
                    }

                    var item = new AssistantScript
                    {
                        Id = Guid.NewGuid(), Kind = KnowledgeKind.Knowledge, Title = Input.Truncated(suggestion.Title, 120),
                        Content = suggestion.ProposedContent.Length > KnowledgeLimits.Item ? suggestion.ProposedContent[..KnowledgeLimits.Item] : suggestion.ProposedContent,
                        Bank = Input.Truncated(suggestion.Bank, 80), Category = Input.Truncated(suggestion.Category, 60),
                        CreatedAt = now, UpdatedAt = now, UpdatedByName = "Claude (a pedido do Paulo)", Source = "atendentes",
                    };
                    db.AssistantScripts.Add(item);
                    suggestion.Status = SuggestionStatus.Approved;
                    suggestion.ItemId = item.Id;
                    suggestion.ReviewedAt = now;
                    suggestion.ReviewedByName = "Claude (a pedido do Paulo)";
                }
            }
        }

        var value = string.Join('\n', applied.Order(StringComparer.Ordinal));
        if (mark is null)
        {
            db.TextSettings.Add(new TextSetting { Key = TextSetting.AssistantAnswersApplied, Value = value });
        }
        else
        {
            mark.Value = value;
        }

        if (changed == 0)
        {
            await db.SaveChangesAsync();
            return;
        }

        await services.GetRequiredService<AuditWriter>().SaveAsync(
            db,
            new AuditInfo(ActorType.System, null, "Sistema", "assistant.suggestion.answers",
                $"Sistema aplicou {changed} resposta(s) do Claude às sugestões pendentes"));
    }

    /// <summary>
    /// Carrega os aprendizados sobre os sistemas da Pontual da pasta <c>sistemas-iniciais</c>: cada arquivo .txt
    /// vira um item do ramo "Sistemas da Pontual", com o nome do arquivo como título. Cada arquivo entra uma única
    /// vez (o nome fica guardado); um arquivo novo colocado depois entra na próxima vez que a Central iniciar.
    /// </summary>
    private static async Task SeedSystemsAsync(PontualDb db, IServiceProvider services)
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "sistemas-iniciais");
        if (!Directory.Exists(folder))
        {
            return;
        }

        var mark = await db.TextSettings.FirstOrDefaultAsync(s => s.Key == TextSetting.AssistantSystemsSeeded);
        var loaded = new HashSet<string>((mark?.Value ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries), StringComparer.OrdinalIgnoreCase);
        var now = services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;
        var added = 0;
        foreach (var file in Directory.GetFiles(folder, "*.txt").Order(StringComparer.Ordinal))
        {
            var name = Path.GetFileName(file);
            if (!loaded.Add(name) || await db.AssistantScripts.CountAsync() >= KnowledgeLimits.Items)
            {
                continue;
            }

            var title = Input.Truncated(Path.GetFileNameWithoutExtension(file), 80);
            var content = AssistantEndpoints.Multiline(await File.ReadAllTextAsync(file));
            if (title.Length == 0 || content.Length == 0 || content.Length > KnowledgeLimits.Item)
            {
                continue;
            }

            db.AssistantScripts.Add(new AssistantScript
            {
                Id = Guid.NewGuid(), Kind = KnowledgeKind.System, Title = title, Content = content,
                Bank = title.StartsWith("Nexus", StringComparison.OrdinalIgnoreCase) ? "Nexus" : "",
                Category = "Sistemas da Pontual",
                AiInstructions = "Resumo de um sistema interno da Pontual. Para a operação, explique sem jargão e diga em que tela fica cada coisa. Não invente taxa, prazo, regra de banco nem comissão: isso muda e deve ser confirmado na tela ou no roteiro do banco.",
                CreatedAt = now, UpdatedAt = now, UpdatedByName = "Sistema", Source = "sistema",
            });
            added++;
        }

        var value = string.Join('\n', loaded.Order(StringComparer.Ordinal));
        if (mark is null)
        {
            db.TextSettings.Add(new TextSetting { Key = TextSetting.AssistantSystemsSeeded, Value = value });
        }
        else
        {
            mark.Value = value;
        }

        if (added == 0)
        {
            await db.SaveChangesAsync();
            return;
        }

        await services.GetRequiredService<AuditWriter>().SaveAsync(
            db,
            new AuditInfo(ActorType.System, null, "Sistema", "assistant.system.seed",
                $"Sistema cadastrou {added} aprendizado(s) sobre os sistemas da Pontual"));
    }

    /// <summary>
    /// Pedido do dono (23/11/2026): o site "Teams" (teams.microsoft.com) duplicava o aplicativo Microsoft Teams. Sai uma vez só;
    /// se o TI cadastrar de novo depois, fica.
    /// </summary>
    private static async Task RemoveTeamsSiteOnceAsync(PontualDb db, IServiceProvider services)
    {
        if (await db.TextSettings.AnyAsync(s => s.Key == TextSetting.TeamsSiteRemoved))
        {
            return;
        }

        db.TextSettings.Add(new TextSetting { Key = TextSetting.TeamsSiteRemoved, Value = "1" });
        var sites = await db.Items.Where(i => i.Kind == ItemKind.Site && i.Name == "Teams" && i.Target == "https://teams.microsoft.com/").ToListAsync();
        if (sites.Count == 0)
        {
            await db.SaveChangesAsync();
            return;
        }

        var ids = sites.Select(s => (Guid?)s.Id).ToList();
        foreach (var observed in await db.ObservedHosts.Where(o => ids.Contains(o.ItemId)).ToListAsync())
        {
            observed.ItemId = null;
        }

        db.Items.RemoveRange(sites);
        await services.GetRequiredService<AuditWriter>().SaveAsync(
            db,
            new AuditInfo(ActorType.System, null, "Sistema", "item.delete",
                "Sistema excluiu o site Teams (https://teams.microsoft.com/): fica só o aplicativo Microsoft Teams"),
            bumpConfig: true);
    }

    /// <summary>
    /// No boot do Windows o Postgres pode ainda estar subindo quando a Central liga (02/12/2026 ela caiu por isso e não voltou).
    /// Espera o banco aceitar conexão por até 5 minutos antes de seguir.
    /// </summary>
    private static async Task WaitForPostgresAsync(PontualDb db, ILogger logger)
    {
        var until = DateTime.UtcNow.AddMinutes(5);
        while (true)
        {
            try
            {
                if (await db.Database.CanConnectAsync())
                {
                    return;
                }
            }
            catch (Exception ex) when (DateTime.UtcNow < until)
            {
                logger.LogWarning("O Postgres ainda não respondeu ({Message}). Tentando de novo em 5 segundos.", ex.Message);
            }

            if (DateTime.UtcNow >= until)
            {
                return; // Segue e deixa o erro real aparecer.
            }

            await Task.Delay(TimeSpan.FromSeconds(5));
        }
    }

    public static async Task InitializeAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PontualDb>();

        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        Directory.CreateDirectory(DataFolder.From(configuration).Path);

        if (db.Database.IsNpgsql())
        {
            await WaitForPostgresAsync(db, scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Pontual.Postgres"));

            // Primeira vez no Postgres: copia tudo do pontual.db antigo (que fica guardado como estava).
            await SqliteImport.RunIfNeededAsync(db, DataFolder.SqlitePath(configuration),
                scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Pontual.Postgres"));
        }
        else
        {
            await db.Database.EnsureCreatedAsync();
            await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;");
        }

        await CreateMissingTablesAsync(db);
        await AddMissingColumnsAsync(db, "AssistantScripts");
        await AddMissingColumnsAsync(db, "AssistantMessages");
        await AddMissingColumnsAsync(db, "AttendantInsights");
        await AddMissingColumnsAsync(db, "AssistantProfiles");
        await AddMissingColumnsAsync(db, "Devices");
        await AddMissingColumnsAsync(db, "ScreenRecordings");
        await AddMissingColumnsAsync(db, "CrmEvents");
        await AddMissingColumnsAsync(db, "CrmReplies");
        await AddMissingColumnsAsync(db, "FunnelTypes");
        await AddMissingColumnsAsync(db, "FunnelLeads");
        await StartInsightHistoryAsync(db);
        await Pontual.Server.Rh.ManualHistory.StartAsync(db, scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime);
        await SeedScriptsAsync(db, scope.ServiceProvider);
        await SeedSystemsAsync(db, scope.ServiceProvider);
        await ApplyAnswersAsync(db, scope.ServiceProvider);
        await ManualUpdates.ApplyAsync(db, scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime,
            scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Pontual.Manual"));
        await SeedAgreementsAsync(db, scope.ServiceProvider);

        if (!await db.Settings.AnyAsync(s => s.Key == Setting.ConfigVersion))
        {
            db.Settings.Add(new Setting { Key = Setting.ConfigVersion, Value = 1 });
            await db.SaveChangesAsync();
        }

        // A marca "seeded" impede recadastrar os sites se o TI apagar todos de propósito.
        if (await db.Settings.AnyAsync(s => s.Key == Setting.Seeded))
        {
            await RemoveTeamsSiteOnceAsync(db, scope.ServiceProvider);
            return;
        }

        var now = scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;
        var order = 0;
        foreach (var site in InitialSites)
        {
            db.Items.Add(new Item
            {
                Id = Guid.NewGuid(),
                Name = site.Name,
                Kind = ItemKind.Site,
                Target = site.Url,
                Group = site.Group,
                ExtraHosts = [.. site.ExtraHosts],
                Order = ++order,
                CreatedAt = now,
            });
        }

        db.Settings.Add(new Setting { Key = Setting.Seeded, Value = 1 });

        await scope.ServiceProvider.GetRequiredService<AuditWriter>().SaveAsync(
            db,
            new AuditInfo(ActorType.System, null, "Sistema", "items.seed",
                $"Sistema cadastrou os {InitialSites.Length} sites iniciais, liberados para todas as máquinas"),
            bumpConfig: true);
    }
}
