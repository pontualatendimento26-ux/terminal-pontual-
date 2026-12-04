using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Pontual.Domain.Authorization;
using Pontual.Server.Api;
using Pontual.Server.Data;

// Vigia: o executável publicado não roda a Central direto; abre uma cópia e a reabre sempre que ela fechar.
if (Pontual.Server.Supervisor.ShouldSupervise(Environment.ProcessPath, Environment.GetEnvironmentVariable, OperatingSystem.IsWindows()))
{
    Environment.ExitCode = await Pontual.Server.Supervisor.RunAsync(args);
    return;
}

// Versão publicada iniciada de outra pasta: as telas (wwwroot) estão ao lado do executável, não na pasta atual.
var besideExecutable = !Directory.Exists(Path.Combine(Directory.GetCurrentDirectory(), "wwwroot"))
    && Directory.Exists(Path.Combine(AppContext.BaseDirectory, "wwwroot"));

// Pelo código-fonte (dotnet run, testes) não há wwwroot: as telas ficam em frontend/web, na raiz do repositório.
string? webRoot = null;
if (!Directory.Exists(Path.Combine(AppContext.BaseDirectory, "wwwroot")))
{
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null && webRoot is null; dir = dir.Parent)
    {
        var web = Path.Combine(dir.FullName, "frontend", "web");
        webRoot = Directory.Exists(web) ? web : null;
    }
}

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = besideExecutable ? AppContext.BaseDirectory : null,
    WebRootPath = webRoot,
});

// Porta: padrão 5080 (appsettings.json, Kestrel:Endpoints:Http:Url). PONTUAL_PORT troca só a porta.
if (int.TryParse(Environment.GetEnvironmentVariable("PONTUAL_PORT"), out var port) && port is > 0 and < 65536)
{
    builder.Configuration["Kestrel:Endpoints:Http:Url"] = $"http://0.0.0.0:{port}";
}

// Nenhuma rota precisa de corpo grande; o maior é um lote de 100 eventos.
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 256 * 1024);

// Conexão com o Postgres (fora do Git): banco.json ao lado do executável, gerado pelo gerar-pacote-central.ps1.
builder.Configuration.AddJsonFile(Path.Combine(AppContext.BaseDirectory, "banco.json"), optional: true, reloadOnChange: false);

// As datas continuam DateTime em UTC, gravadas como "timestamp" (sem fuso), igual ao que o SQLite guardava.
AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

builder.Services.AddSingleton(services => DataFolder.From(services.GetRequiredService<IConfiguration>()));
builder.Services.AddDbContext<PontualDb>((services, options) =>
{
    // Lido aqui, e não antes, para valer também a configuração injetada pelos testes.
    var configuration = services.GetRequiredService<IConfiguration>();
    if (DatabaseProvider.IsPostgres(configuration))
    {
        options.UseNpgsql(DatabaseProvider.PostgresConnection(configuration));
    }
    else
    {
        options.UseSqlite($"Data Source={DataFolder.SqlitePath(configuration)}");
    }
});

builder.Services.AddSingleton(TimeProvider.System);
// Homologação (cópia dos dados reais): sem as tarefas de fundo, para não mandar mensagem a cliente, gastar IA nem apagar nada.
var backgroundWork = !builder.Configuration.GetValue<bool>("Homologacao:SemTarefas");
builder.Services.AddSingleton<AuditWriter>();
builder.Services.AddSingleton<StepUp>();
builder.Services.AddHttpContextAccessor();
if (backgroundWork) { builder.Services.AddHostedService<Pontual.Server.Data.RetentionWorker>(); }
builder.Services.AddSingleton<ScreenWatch>();
// Gravação da tela das atendentes: vídeos cifrados fora da pasta da Central, apagados depois de 3 meses.
builder.Services.AddSingleton<RecordingStore>();
if (backgroundWork) { builder.Services.AddHostedService<RecordingCleanup>(); }
builder.Services.AddSingleton<Pontual.Server.Assistant.AssistantUsageLog>();
builder.Services.AddSingleton<Pontual.Server.Assistant.IAssistantModel, Pontual.Server.Assistant.ClaudeAssistantModel>();
// Lê as conversas novas das atendentes de tempos em tempos (perfil de atendimento e sugestões para a base).
if (backgroundWork) { builder.Services.AddHostedService<Pontual.Server.Assistant.AnalysisWorker>(); }
// Agente RH: a porta por onde ele lê a Central Neural (pontos fortes, conhecimento e casos anônimos).
builder.Services.AddScoped<Pontual.Server.Rh.IRhCentral, Pontual.Server.Rh.RhCentral>();
// O que a Central empresta à Central de RH chamando a IA (conferir resposta, reação de cliente, personas), com prazo.
builder.Services.AddSingleton(Pontual.Server.Rh.RhAiOptions.Default);
builder.Services.AddScoped<Pontual.Server.Rh.RhAi>();
builder.Services.AddScoped<Pontual.Server.Rh.IRhAi>(services => services.GetRequiredService<Pontual.Server.Rh.RhAi>());
// Motor de persona, avaliadores das três fases e recalibração (P6 a P12); o que demora roda em segundo plano.
builder.Services.AddScoped<Pontual.Server.Rh.RhPersonaEngine>();
builder.Services.AddScoped<Pontual.Server.Rh.RhEvaluators>();
builder.Services.AddSingleton<Pontual.Server.Rh.RhJobs>();
// Clientes do CRM: o webhook recebe as mensagens, o worker pede a resposta à IA, a Central Neural aprova e envia.
builder.Services.AddSingleton<CrmQueue>();
builder.Services.AddSingleton(services => new Pontual.Server.Assistant.CrmClient(services.GetRequiredService<TimeProvider>()));
if (backgroundWork) { builder.Services.AddHostedService<CrmWorker>(); }
if (backgroundWork) { builder.Services.AddHostedService<Pontual.Server.Assistant.CrmLostWorker>(); }
// Funil de atendimento: cliente de tráfego que acabou de escrever ganha na hora a saudação do tipo dele, no jeito da atendente.
builder.Services.AddSingleton<Pontual.Server.Assistant.FunnelQueue>();
if (backgroundWork) { builder.Services.AddHostedService<Pontual.Server.Assistant.FunnelWorker>(); }
// Desfecho dos atendimentos: a etapa do cartão de cada cliente no CRM (Ganho, Perdido…), conferida aos poucos.
if (backgroundWork) { builder.Services.AddHostedService<Pontual.Server.Assistant.CrmOutcomeWorker>(); }
// Ranking automático dos roteiros: a IA lê cada venda fechada uma vez e o ranking sai das vendas dos últimos 90 dias.
if (backgroundWork) { builder.Services.AddHostedService<Pontual.Server.Assistant.AgreementSalesWorker>(); }
// Exemplos reais de comunicação (2ª etapa do manual): pares cliente → atendente do CRM e o vetor da busca por semelhança, sem a IA paga.
if (backgroundWork) { builder.Services.AddHostedService<Pontual.Server.Assistant.CommunicationExamplesWorker>(); }
// Valor liberado do SIAPE: todo mês a Central lê a base no SQL da Kamila, a IA escreve e a mensagem sai pelo CRM.
builder.Services.AddSingleton<Pontual.Server.Assistant.ISiapeSource, Pontual.Server.Assistant.SqlSiapeSource>();
if (backgroundWork) { builder.Services.AddHostedService<Pontual.Server.Assistant.SiapeMarginWorker>(); }
// Consulta de CPF no Nexus pelo chat da IA (a Central chama a API de integração do Nexus).
builder.Services.AddSingleton(services => new Pontual.Server.Assistant.NexusClient(services.GetRequiredService<TimeProvider>()));
builder.Services.AddSingleton<IPasswordHasher<Admin>, PasswordHasher<Admin>>();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
        await context.HttpContext.Response.WriteAsJsonAsync(
            new ErrorBody("Muitas tentativas em pouco tempo. Aguarde um minuto e tente de novo."), cancellationToken);

    static string Client(HttpContext context) => context.Connection.RemoteIpAddress?.ToString() ?? "local";

    // Senha e código de cadastro: poucas tentativas por minuto por endereço, contra adivinhação.
    options.AddPolicy(AccountEndpoints.LoginRateLimit, context => RateLimitPartition.GetFixedWindowLimiter(
        "login:" + Client(context), _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1) }));
    options.AddPolicy(TerminalEndpoints.EnrollRateLimit, context => RateLimitPartition.GetFixedWindowLimiter(
        "enroll:" + Client(context), _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1) }));

    // Um terminal normal faz umas 10 chamadas por minuto; o teto contém um terminal defeituoso ou malicioso.
    options.AddPolicy(TerminalEndpoints.DeviceRateLimit, context => RateLimitPartition.GetFixedWindowLimiter(
        "device:" + Secrets.Sha256(context.Request.Headers.Authorization.ToString()),
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 300, Window = TimeSpan.FromMinutes(1) }));

    // Tela ao vivo e controle: as imagens rápidas e a busca contínua de comandos passam do teto da máquina.
    // O teto é bem mais alto, mas só vale enquanto um administrador está olhando (fora disso as rotas respondem na hora).
    options.AddPolicy(ScreenEndpoints.ScreenRateLimit, context => RateLimitPartition.GetFixedWindowLimiter(
        "screen:" + Secrets.Sha256(context.Request.Headers.Authorization.ToString()),
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 2000, Window = TimeSpan.FromMinutes(1) }));

    // O CRM avisa cada mensagem de cliente; o teto só segura um envio em laço.
    options.AddPolicy(CrmEndpoints.WebhookRateLimit, context => RateLimitPartition.GetFixedWindowLimiter(
        "crm:" + Client(context), _ => new FixedWindowRateLimiterOptions { PermitLimit = 600, Window = TimeSpan.FromMinutes(1) }));

    // Rotas do RH que chamam a IA: teto por chave (ou por sessão do painel), para um laço não gastar o saldo.
    options.AddPolicy(RhEndpoints.AiRateLimit, context => RateLimitPartition.GetFixedWindowLimiter(
        // Com o cofre, cada pedido traz um token diferente: conta pela chave dona do token, não pelo cabeçalho.
        "rh-ai:" + (context.Items[Pontual.Server.Rh.RhKeys.ItemKey] is RhApiKey rhKey ? rhKey.Id.ToString()
            : Secrets.Sha256(context.Request.Headers.Authorization.ToString() + context.Request.Cookies[AccountEndpoints.CookieName])),
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1) }));

    // O cofre: tokens de uso único da Central de RH, até 300 por minuto por chave.
    options.AddPolicy(RhEndpoints.TokenRateLimit, context => RateLimitPartition.GetFixedWindowLimiter(
        "rh-token:" + (context.Items[Pontual.Server.Rh.RhKeys.ItemKey] is RhApiKey tokenKey ? tokenKey.Id.ToString() : "?"),
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 300, Window = TimeSpan.FromMinutes(1) }));

    // Cada pergunta à assistente custa uma chamada paga à IA: o teto por máquina é bem mais baixo.
    // Conversa da Central Neural com a IA: cada mensagem é uma chamada paga; teto por computador do painel.
    options.AddPolicy(NeuralChatEndpoints.RateLimit, context => RateLimitPartition.GetFixedWindowLimiter(
        "neural-chat:" + (context.Connection.RemoteIpAddress?.ToString() ?? "?"),
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1) }));
    options.AddPolicy(AssistantEndpoints.RateLimit, context => RateLimitPartition.GetFixedWindowLimiter(
        "assistant:" + Secrets.Sha256(context.Request.Headers.Authorization.ToString()),
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 15, Window = TimeSpan.FromMinutes(1) }));
});

var app = builder.Build();
// O modelo da busca por semelhança (fora do pacote; sem ele, a busca dos exemplos usa as palavras).
Pontual.Server.Assistant.TextEmbedder.Start(
    Pontual.Server.Assistant.TextEmbedder.Folders(app.Configuration["Embeddings:Folder"], app.Services.GetRequiredService<DataFolder>().Path),
    app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Pontual.Busca"));

await DbInitializer.InitializeAsync(app.Services);

// Erros previstos (ApiError) e imprevistos saem sempre como { "error": "…" }.
app.Use(async (context, next) =>
{
    try
    {
        await next(context);
    }
    catch (Exception exception) when (!context.Response.HasStarted && exception is not OperationCanceledException)
    {
        var need = (exception as ApiError)?.Need;
        var (status, message) = exception switch
        {
            ApiError api => (api.Status, api.Message),
            BadHttpRequestException { StatusCode: StatusCodes.Status413PayloadTooLarge } => (StatusCodes.Status413PayloadTooLarge, "Os dados enviados são grandes demais."),
            BadHttpRequestException bad => (bad.StatusCode, "Requisição inválida."),
            _ => (StatusCodes.Status500InternalServerError, "Erro interno do servidor."),
        };

        if (status >= 500)
        {
            app.Logger.LogError(exception, "Erro não tratado em {Method} {Path}", context.Request.Method, context.Request.Path);
        }

        context.Response.Clear();
        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(new ErrorBody(message, need));
    }
});

app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers.XContentTypeOptions = "nosniff";
    headers["Referrer-Policy"] = "no-referrer";
    headers.XFrameOptions = "SAMEORIGIN";
    if (context.Request.Path.StartsWithSegments("/api"))
    {
        headers.CacheControl = "no-store";
    }

    await next(context);
});

// Atualização do Terminal só para um computador (DevicePackage).
app.Use((context, next) =>
{
    if (DevicePackage.PathFor(context, app.Environment.WebRootPath) is { } path)
    {
        context.Request.Path = path;
    }

    return next(context);
});

// Telas (frontend/web; wwwroot na versão publicada): central, terminal, baixar…, com index.html como padrão de cada pasta.
app.UseDefaultFiles();
var tiposDeArquivo = new Microsoft.AspNetCore.StaticFiles.FileExtensionContentTypeProvider();
// O app do celular (.apk) é baixado pela página /baixar; sem este mapa o servidor recusaria o arquivo.
tiposDeArquivo.Mappings[".apk"] = "application/vnd.android.package-archive";
app.UseStaticFiles(new StaticFileOptions
{
    ContentTypeProvider = tiposDeArquivo,
    // Sem build nem nomes com hash: o navegador deve sempre conferir se o arquivo mudou.
    OnPrepareResponse = context => context.Context.Response.Headers.CacheControl = "no-cache",
});

app.UseRouting();

// Autenticação e autorização, antes do limitador e antes de qualquer leitura do corpo.
app.Use(async (context, next) =>
{
    var endpoint = context.GetEndpoint();

    // A Central de RH entra com a chave de API, e só nas rotas do RH marcadas para isso.
    if (endpoint?.Metadata.GetMetadata<Pontual.Server.Rh.RhKeyRoute>() is not null && Pontual.Server.Rh.RhKeys.Token(context) is { } rhToken)
    {
        // O cofre confere o IP, gasta o token de uso único ou, com a chave fixa, só deixa pedir token quando o token é exigido.
        context.Items[Pontual.Server.Rh.RhKeys.ItemKey] = await Pontual.Server.Rh.RhVault.AuthenticateAsync(context, endpoint, rhToken, context.RequestAborted);
    }
    else if (endpoint?.Metadata.GetMetadata<PanelRoute>() is { } panel)
    {
        if (!HttpMethods.IsGet(context.Request.Method) && context.Request.Headers["X-Pontual"] != "1")
        {
            throw ApiError.BadRequest("Requisição recusada: falta o cabeçalho X-Pontual.");
        }

        var db = context.RequestServices.GetRequiredService<PontualDb>();
        Admin? admin = null;
        var hash = "";
        if (context.Request.Cookies.TryGetValue(AccountEndpoints.CookieName, out var cookie) && cookie is { Length: > 0 and <= 128 })
        {
            hash = Secrets.Sha256(cookie);
            var now = context.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;
            var session = await db.Sessions.AsNoTracking().FirstOrDefaultAsync(s => s.TokenHash == hash && s.ExpiresAt > now);
            if (session is not null)
            {
                admin = await db.Admins.FirstOrDefaultAsync(a => a.Id == session.AdminId && a.Active);
            }
        }

        if (admin is not null)
        {
            context.Items[HttpContextExtensions.AdminKey] = admin;
        }
        else if (panel.RequireAuth)
        {
            throw new ApiError(StatusCodes.Status401Unauthorized, "Entre no painel para continuar.");
        }

        if (panel.Permission is { } permission)
        {
            if (!PermissionMatrix.IsAllowed(admin!.Role, permission))
            {
                throw ApiError.Forbidden();
            }

            // Reautenticação e justificativa, como manda a matriz.
            context.RequestServices.GetRequiredService<StepUp>().Enforce(context, admin, hash, permission);
        }
    }
    else if (endpoint?.Metadata.GetMetadata<TerminalRoute>() is not null)
    {
        const string scheme = "Bearer ";
        var header = context.Request.Headers.Authorization.ToString();
        Device? device = null;
        if (header.StartsWith(scheme, StringComparison.OrdinalIgnoreCase) && header.Length <= scheme.Length + 128)
        {
            var hash = Secrets.Sha256(header[scheme.Length..].Trim());
            device = await context.RequestServices.GetRequiredService<PontualDb>().Devices.FirstOrDefaultAsync(d => d.TokenHash == hash);
        }

        // Token desconhecido ou de máquina removida.
        context.Items[HttpContextExtensions.DeviceKey] = device
            ?? throw new ApiError(StatusCodes.Status401Unauthorized, "Máquina não reconhecida. Cadastre-a de novo.");
        if (device.Approved)
        {
            DevicePackage.Remember(context, device.Hostname);
        }
    }

    await next(context);
});

app.UseRateLimiter();

app.MapGet("/", () => Results.Redirect("/central/"));
// IPs de rede deste PC: o QR code da Central precisa do endereço que o celular alcança (não "localhost").
app.MapGet("/baixar/endereco", () => Results.Json(
    System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()
        .Where(n => n.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Up
                 && n.NetworkInterfaceType != System.Net.NetworkInformation.NetworkInterfaceType.Loopback
                 && n.GetIPProperties().GatewayAddresses.Count > 0)
        .SelectMany(n => n.GetIPProperties().UnicastAddresses)
        .Where(u => u.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
        .Select(u => u.Address.ToString()).Distinct().ToArray()));

var api = app.MapGroup("/api/v1");
api.MapGet("/health", () => Results.Ok(new { ok = true, version = "1.0.0" }));
AccountEndpoints.Map(api);
DeviceEndpoints.Map(api);
WallpaperEndpoints.Map(api);
ItemEndpoints.Map(api);
MonitorEndpoints.Map(api);
TerminalEndpoints.Map(api);
ScreenEndpoints.Map(api);
NoteEndpoints.Map(api);
RecordingEndpoints.Map(api);
SharedPhoneEndpoints.Map(api);
AssistantEndpoints.Map(api);
NeuralEndpoints.Map(api);
NeuralChatEndpoints.Map(api);
NeuralExamplesEndpoints.Map(api);
RhEndpoints.Map(api);
CoverageEndpoints.Map(api);
CrmEndpoints.Map(api);
FunnelEndpoints.Map(api);
CrmReasonsEndpoints.Map(api);
NexusEndpoints.Map(api);
SiapeEndpoints.Map(api);
ChromeEndpoints.Map(api);
AppEndpoints.Map(api);

app.Map("/api/{**rest}", () => Results.Json(new ErrorBody("Rota não encontrada."), statusCode: StatusCodes.Status404NotFound));

app.Run();

/// <summary>Exposto para os testes de integração (WebApplicationFactory).</summary>
public partial class Program;
