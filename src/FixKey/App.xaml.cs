using System.Windows;
using System.Windows.Threading;
using FixKey.Core;
using FixKey.Providers;
using FixKey.Windows;

namespace FixKey;

public partial class App : System.Windows.Application
{
    private Mutex? instance;
    private NotifyIcon? tray;
    private HotkeyService? engine;
    private bool stopping;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args.Contains("--debug")) Diagnostics.Enable();
        instance = new Mutex(false, @"Local\FixKey." + System.Security.Principal.WindowsIdentity.GetCurrent().User, out var first);
        if (!first) { Diagnostics.Log("CANCEL", "already running"); Shutdown(); return; }
        var delayArg = e.Args.FirstOrDefault(a => a.StartsWith("--delay-ms="));
        int delay = int.TryParse(delayArg?[11..], out int ms) ? Math.Clamp(ms, 0, 60000) : 100;
        var mock = new MockProvider(delay, e.Args.Contains("--fail"));
        var menu = new ContextMenuStrip();
        menu.Items.Add("Test Mock Mode").Enabled = false;
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => Stop());
        tray = new NotifyIcon
        {
            Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!),
            Text = "FixKey • Test Mock Mode • Alt+Q",
            ContextMenuStrip = menu,
            Visible = true
        };
        var thread = new Thread(() =>
        {
            try
            {
                var service = new HotkeyService(new RewriteCoordinator(mock), Notify);
                Dispatcher.InvokeAsync(() => { engine = service; if (stopping) service.Stop(); });
                Dispatcher.Run();
            }
            catch (Exception ex)
            {
                Diagnostics.Log("CANCEL", ex is SessionError ? ex.Message : "startup error");
                Notify(ex is SessionError ? ex.Message : "Could not start FixKey.");
                Thread.Sleep(3500);
            }
            finally { Dispatcher.InvokeAsync(() => Shutdown()); }
        }) { IsBackground = true, Name = "FixKey clipboard STA" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }

    private void Notify(string message) => Dispatcher.InvokeAsync(() =>
        tray?.ShowBalloonTip(2500, "FixKey", message, ToolTipIcon.Info));

    private void Stop()
    {
        stopping = true;
        engine?.Stop();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (tray != null)
        {
            tray.Visible = false;
            tray.ContextMenuStrip?.Dispose();
            tray.Icon?.Dispose();
            tray.Dispose();
        }
        instance?.Dispose();
        base.OnExit(e);
    }
}
