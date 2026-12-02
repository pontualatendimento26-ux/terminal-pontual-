using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace Pontual.Server;

/// <summary>
/// Vigia da Central: o Pontual.Server.exe publicado abre uma cópia de si mesmo e a reabre sempre que ela fechar.
/// Em 02/12/2026 a Central caiu depois de reiniciar o PC e nada a religou: a tarefa do Windows só religa quando
/// não consegue ABRIR o programa, não quando ele abre e fecha com erro. O vigia chega pelo pacote assinado,
/// sem mexer na tarefa (que só um administrador muda).
/// A cópia fica presa ao vigia num "job" do Windows: se o vigia for fechado (atualizador, schtasks /End),
/// ela fecha junto e libera a porta.
/// </summary>
public static class Supervisor
{
    /// <summary>Marca a cópia aberta pelo vigia (ela roda a Central de verdade).</summary>
    public const string ChildVariable = "PONTUAL_VIGIA_FILHO";

    /// <summary>Com 1, a Central roda sem vigia (para testar à mão).</summary>
    public const string DisableVariable = "PONTUAL_SEM_VIGIA";

    private const string LogSource = ".NET Runtime";

    /// <summary>Decide se este processo deve ser o vigia. Só o executável publicado, fora do modo de desenvolvimento.</summary>
    public static bool ShouldSupervise(string? processPath, Func<string, string?> environment, bool isWindows)
    {
        if (!isWindows || string.IsNullOrEmpty(processPath))
        {
            return false;
        }

        // Testes (testhost.exe) e "dotnet Pontual.Server.dll" não passam daqui.
        if (!string.Equals(Path.GetFileName(processPath), "Pontual.Server.exe", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (environment(ChildVariable) == "1" || environment(DisableVariable) == "1")
        {
            return false;
        }

        foreach (var name in new[] { "ASPNETCORE_ENVIRONMENT", "DOTNET_ENVIRONMENT" })
        {
            if (string.Equals(environment(name), "Development", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Espera antes de reabrir: 5 s; se a cópia caiu de novo em menos de 2 minutos, dobra, até 60 s.
    /// </summary>
    public static TimeSpan NextDelay(TimeSpan ranFor, TimeSpan previousDelay)
    {
        var first = TimeSpan.FromSeconds(5);
        if (ranFor >= TimeSpan.FromMinutes(2) || previousDelay <= TimeSpan.Zero)
        {
            return first;
        }

        var doubled = previousDelay * 2;
        return doubled > TimeSpan.FromSeconds(60) ? TimeSpan.FromSeconds(60) : doubled;
    }

    public static async Task<int> RunAsync(string[] args)
    {
        var exe = Environment.ProcessPath!;

        // Um vigia por pasta e porta: se a tarefa rodar duas vezes, o segundo sai sem abrir nada.
        using var mutex = new Mutex(false, MutexName(exe), out _);
        bool owned;
        try
        {
            owned = mutex.WaitOne(0);
        }
        catch (AbandonedMutexException)
        {
            owned = true;
        }

        if (!owned)
        {
            Write(EventLogEntryKind.Warning, "Já existe um vigia da Central rodando nesta pasta. Este saiu sem abrir outra cópia.");
            return 0;
        }

        using var job = KillOnCloseJob.TryCreate();
        using var stopping = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            // Ctrl+C chega também à cópia (mesmo console); o vigia só espera ela terminar.
            e.Cancel = true;
            stopping.Cancel();
        };
        AppDomain.CurrentDomain.ProcessExit += (_, _) => stopping.Cancel();

        var delay = TimeSpan.Zero;
        var starts = 0;
        while (!stopping.IsCancellationRequested)
        {
            Process child;
            try
            {
                child = StartChild(exe, args);
            }
            catch (Exception ex)
            {
                delay = NextDelay(TimeSpan.Zero, delay);
                Write(EventLogEntryKind.Error, $"O vigia não conseguiu abrir a Central: {ex.Message}. Nova tentativa em {delay.TotalSeconds:0} s.");
                await Pause(delay, stopping.Token);
                continue;
            }

            starts++;
            job?.Add(child);
            if (starts > 1)
            {
                Write(EventLogEntryKind.Information, $"Vigia da Central: Central reaberta (processo {child.Id}).");
            }

            var startedAt = DateTime.UtcNow;
            try
            {
                await child.WaitForExitAsync(stopping.Token);
            }
            catch (OperationCanceledException)
            {
                await StopChild(child);
                child.Dispose();
                break;
            }

            var ranFor = DateTime.UtcNow - startedAt;
            var code = child.ExitCode;
            child.Dispose();
            if (stopping.IsCancellationRequested)
            {
                break;
            }

            delay = NextDelay(ranFor, delay);
            Write(EventLogEntryKind.Error,
                $"Vigia da Central: a Central fechou (código {code}) depois de {Format(ranFor)} no ar. Reabrindo em {delay.TotalSeconds:0} s.");
            await Pause(delay, stopping.Token);
        }

        return 0;
    }

    private static Process StartChild(string exe, string[] args)
    {
        var info = new ProcessStartInfo(exe)
        {
            UseShellExecute = false,
            WorkingDirectory = Environment.CurrentDirectory,
        };
        foreach (var arg in args)
        {
            info.ArgumentList.Add(arg);
        }

        info.Environment[ChildVariable] = "1";
        return Process.Start(info) ?? throw new InvalidOperationException("Process.Start devolveu vazio.");
    }

    private static async Task StopChild(Process child)
    {
        try
        {
            using var wait = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            await child.WaitForExitAsync(wait.Token);
        }
        catch (OperationCanceledException)
        {
            try { child.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
        }
    }

    private static async Task Pause(TimeSpan delay, CancellationToken token)
    {
        try
        {
            await Task.Delay(delay, token);
        }
        catch (OperationCanceledException)
        {
        }
    }

    private static string MutexName(string exe)
    {
        var key = Path.GetDirectoryName(exe)!.ToUpperInvariant() + "|" + Environment.GetEnvironmentVariable("PONTUAL_PORT");
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)))[..16];
        return @"Global\PontualCentralVigia-" + hash;
    }

    private static string Format(TimeSpan span) =>
        span.TotalHours >= 1 ? $"{(int)span.TotalHours} h {span.Minutes} min"
        : span.TotalMinutes >= 1 ? $"{(int)span.TotalMinutes} min {span.Seconds} s"
        : $"{span.Seconds} s";

    private enum EventLogEntryKind { Information, Warning, Error }

    private static void Write(EventLogEntryKind kind, string message)
    {
        Console.WriteLine(message);
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        try
        {
            var type = kind switch
            {
                EventLogEntryKind.Error => EventLogEntryType.Error,
                EventLogEntryKind.Warning => EventLogEntryType.Warning,
                _ => EventLogEntryType.Information,
            };
            EventLog.WriteEntry(LogSource, "Category: Pontual.Vigia\r\n\r\n" + message, type, 1000);
        }
        catch (Exception)
        {
            // Sem permissão no log do Windows: segue só com o console.
        }
    }

    /// <summary>Job do Windows que fecha a cópia quando o vigia fecha (mesmo se o vigia for morto à força).</summary>
    private sealed class KillOnCloseJob : IDisposable
    {
        private const int JobObjectExtendedLimitInformation = 9;
        private const uint KillOnJobClose = 0x2000;

        private readonly IntPtr handle;

        private KillOnCloseJob(IntPtr handle) => this.handle = handle;

        public static KillOnCloseJob? TryCreate()
        {
            var handle = CreateJobObject(IntPtr.Zero, null);
            if (handle == IntPtr.Zero)
            {
                return null;
            }

            var info = new ExtendedLimitInformation();
            info.Basic.LimitFlags = KillOnJobClose;
            var size = Marshal.SizeOf<ExtendedLimitInformation>();
            var buffer = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(info, buffer, false);
                if (!SetInformationJobObject(handle, JobObjectExtendedLimitInformation, buffer, (uint)size))
                {
                    CloseHandle(handle);
                    return null;
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }

            return new KillOnCloseJob(handle);
        }

        public void Add(Process process)
        {
            if (!AssignProcessToJobObject(handle, process.Handle))
            {
                Write(EventLogEntryKind.Warning, "Vigia da Central: não consegui prender a cópia ao vigia (erro " + Marshal.GetLastWin32Error() + ").");
            }
        }

        public void Dispose() => CloseHandle(handle);

        [StructLayout(LayoutKind.Sequential)]
        private struct BasicLimitInformation
        {
            public long PerProcessUserTimeLimit;
            public long PerJobUserTimeLimit;
            public uint LimitFlags;
            public UIntPtr MinimumWorkingSetSize;
            public UIntPtr MaximumWorkingSetSize;
            public uint ActiveProcessLimit;
            public UIntPtr Affinity;
            public uint PriorityClass;
            public uint SchedulingClass;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct IoCounters
        {
            public ulong ReadOperationCount;
            public ulong WriteOperationCount;
            public ulong OtherOperationCount;
            public ulong ReadTransferCount;
            public ulong WriteTransferCount;
            public ulong OtherTransferCount;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ExtendedLimitInformation
        {
            public BasicLimitInformation Basic;
            public IoCounters Io;
            public UIntPtr ProcessMemoryLimit;
            public UIntPtr JobMemoryLimit;
            public UIntPtr PeakProcessMemoryUsed;
            public UIntPtr PeakJobMemoryUsed;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateJobObject(IntPtr attributes, string? name);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetInformationJobObject(IntPtr job, int infoClass, IntPtr info, uint length);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr handle);
    }
}
