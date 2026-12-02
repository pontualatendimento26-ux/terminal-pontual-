using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace Pontual.Terminal.Shell;

/// <summary>
/// Janela de escolher arquivo (02/12/2026). Quando a atendente anexa um arquivo num site, o navegador interno abre a
/// janela de arquivos do Windows. Na conta bloqueada ela abria maximizada, cobrindo a tela, e a atendente não conseguia
/// mudar o tamanho. Aqui o Windows avisa quando ela aparece: se veio maximizada, ela volta ao tamanho normal, no meio da
/// tela, com borda para arrastar. Só a primeira vez de cada janela: se a atendente maximizar depois, fica como ela quis.
/// </summary>
public partial class MainWindow
{
    private IntPtr _dialogHook;
    private NativeMethods.WinEventProc? _dialogProc;
    private readonly HashSet<IntPtr> _dialogsSeen = new();

    private void WatchFileDialogs()
    {
        if (_dialogHook != IntPtr.Zero)
        {
            return;
        }

        _dialogProc = (_, _, handle, idObject, idChild, _, _) =>
        {
            if (idObject != 0 || idChild != 0 || handle == IntPtr.Zero || ClassName(handle) != "#32770")
            {
                return;
            }

            if (!_dialogsSeen.Add(handle) || !FromTerminalOrBrowser(handle))
            {
                return;
            }

            // A janela pode maximizar logo depois de aparecer: confere num instante.
            var timer = new DispatcherTimer(DispatcherPriority.Normal, Dispatcher) { Interval = TimeSpan.FromMilliseconds(150) };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                FitFileDialog(handle);
            };
            timer.Start();
        };
        _dialogHook = NativeMethods.SetWinEventHook(NativeMethods.EventObjectShow, NativeMethods.EventObjectShow, IntPtr.Zero, _dialogProc,
            0, 0, NativeMethods.WinEventOutOfContext);
        if (_dialogHook == IntPtr.Zero)
        {
            Log.Info("Não deu para receber o aviso da janela de escolher arquivo.");
        }
    }

    private static bool FromTerminalOrBrowser(IntPtr handle)
    {
        NativeMethods.GetWindowThreadProcessId(handle, out var pid);
        if (pid == (uint)Environment.ProcessId)
        {
            return true;
        }

        try
        {
            using var process = Process.GetProcessById((int)pid);
            return process.ProcessName.Equals("msedgewebview2", StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }

    private static void FitFileDialog(IntPtr handle)
    {
        if (!NativeMethods.IsWindow(handle) || !NativeMethods.IsWindowVisible(handle))
        {
            return;
        }

        var monitor = NativeMethods.MonitorFromWindow(handle, NativeMethods.MonitorDefaultToNearest);
        var info = new NativeMethods.MonitorInfo { Size = Marshal.SizeOf<NativeMethods.MonitorInfo>() };
        if (monitor == IntPtr.Zero || !NativeMethods.GetMonitorInfo(monitor, ref info) || !NativeMethods.GetWindowRect(handle, out var rect))
        {
            return;
        }

        var work = info.Work;
        var workWidth = work.Right - work.Left;
        var workHeight = work.Bottom - work.Top;
        var covers = rect.Right - rect.Left >= workWidth - 8 && rect.Bottom - rect.Top >= workHeight - 8;
        if (!NativeMethods.IsZoomed(handle) && !covers)
        {
            return;
        }

        // Borda de arrastar e botões de maximizar/restaurar, caso tenham sumido.
        var style = NativeMethods.GetWindowLong(handle, NativeMethods.GwlStyle);
        NativeMethods.SetWindowLong(handle, NativeMethods.GwlStyle, style | NativeMethods.WsThickFrame | NativeMethods.WsMaximizeBox);
        if (NativeMethods.IsZoomed(handle))
        {
            NativeMethods.ShowWindow(handle, NativeMethods.SwRestore);
        }

        var width = Math.Min(workWidth, Math.Max(800, workWidth * 7 / 10));
        var height = Math.Min(workHeight, Math.Max(520, workHeight * 3 / 4));
        NativeMethods.SetWindowPos(handle, IntPtr.Zero, work.Left + (workWidth - width) / 2, work.Top + (workHeight - height) / 2, width, height,
            NativeMethods.SwpNoZOrder | NativeMethods.SwpFrameChanged);
        Log.Info("Janela de escolher arquivo veio maximizada; voltou ao tamanho normal.");
    }

    private void StopFileDialogWatch()
    {
        if (_dialogHook != IntPtr.Zero)
        {
            NativeMethods.UnhookWinEvent(_dialogHook);
            _dialogHook = IntPtr.Zero;
        }
    }
}

internal static partial class NativeMethods
{
    public const int GwlStyle = -16;
    public const int WsThickFrame = 0x00040000;
    public const int WsMaximizeBox = 0x00010000;
    public const uint SwpFrameChanged = 0x0020;

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool IsZoomed(IntPtr hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll", EntryPoint = "GetWindowRect")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetWindowRect(IntPtr hWnd, out Rect rect);
}
