namespace Pontual.Server.Rh;

/// <summary>
/// O que o Agente RH faz em segundo plano porque demora mais que um pedido HTTP: recalcular a persona (P6) e gerar
/// as personas de cliente (P11). Um trabalho de cada tipo por vez; quem pediu acompanha pela rota de situação.
/// Se a Central reiniciar no meio, o trabalho para e fica marcado como falho na próxima vez que alguém olhar.
/// </summary>
public sealed class RhJobs(IServiceScopeFactory scopes, IHostApplicationLifetime lifetime, ILogger<RhJobs> log)
{
    public const string PersonaBuild = "persona-build";
    public const string PersonaSeed = "persona-seed";

    public sealed record State(string Kind, bool Running, DateTime? StartedAt, DateTime? FinishedAt, string Progress, string Error, string StartedBy);

    private readonly Lock gate = new();
    private readonly Dictionary<string, State> states = [];
    private readonly Dictionary<string, Task> running = [];

    public State Status(string kind)
    {
        lock (gate)
        {
            return states.GetValueOrDefault(kind) ?? new State(kind, false, null, null, "", "", "");
        }
    }

    /// <summary>Falso se já há um trabalho deste tipo rodando.</summary>
    public bool TryStart(string kind, string startedBy, Func<IServiceProvider, Action<string>, CancellationToken, Task> work)
    {
        lock (gate)
        {
            if (running.TryGetValue(kind, out var current) && !current.IsCompleted)
            {
                return false;
            }

            states[kind] = new State(kind, true, DateTime.UtcNow, null, "Começando…", "", startedBy);
            running[kind] = Task.Run(() => RunAsync(kind, work));
            return true;
        }
    }

    private void Update(string kind, Func<State, State> change)
    {
        lock (gate)
        {
            states[kind] = change(states[kind]);
        }
    }

    private async Task RunAsync(string kind, Func<IServiceProvider, Action<string>, CancellationToken, Task> work)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await work(scope.ServiceProvider, progress => Update(kind, s => s with { Progress = progress }), lifetime.ApplicationStopping);
            Update(kind, s => s with { Running = false, FinishedAt = DateTime.UtcNow, Progress = s.Progress.Length > 0 ? s.Progress : "Pronto." });
        }
        catch (Exception error)
        {
            log.LogWarning(error, "Trabalho do Agente RH {Kind} falhou", kind);
            var message = error is Api.ApiError api ? api.Message : error is OperationCanceledException ? "A Central foi desligada no meio do trabalho." : "Erro inesperado: " + error.Message;
            Update(kind, s => s with { Running = false, FinishedAt = DateTime.UtcNow, Error = message });
        }
    }

    /// <summary>Para os testes: espera o trabalho em andamento deste tipo terminar.</summary>
    public Task WaitAsync(string kind)
    {
        lock (gate)
        {
            return running.GetValueOrDefault(kind) ?? Task.CompletedTask;
        }
    }
}
