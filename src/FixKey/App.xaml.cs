using System.Windows;
using System.Diagnostics;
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

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        bool probe = e.Args.Contains("--test-connection");
        if (probe || e.Args.Contains("--debug")) Diagnostics.Enable();
        IAiProvider provider;
        string name;
        var clock = Stopwatch.StartNew();
        try
        {
            (name, provider) = ProviderFactory.Create(e.Args, Environment.GetEnvironmentVariable);
            Diagnostics.Log("START", name);
            if (probe)
            {
                await provider.TestConnectionAsync(CancellationToken.None);
                Diagnostics.Log("CONNECTION", $"OK provider={name} ms={clock.ElapsedMilliseconds}");
                Shutdown(0);
                return;
            }
        }
        catch (Exception ex)
        {
            string message = ex switch
            {
                AiException ai => $"{ai.Kind} - {ai.Message}",
                SessionError mock => mock.Message,
                _ => "Could not initialize or contact the provider."
            };
            Diagnostics.Log(probe ? "CONNECTION" : "START", $"FAILED ms={clock.ElapsedMilliseconds} {message}");
            if (!probe) System.Windows.MessageBox.Show(message, "FixKey", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }
        instance = new Mutex(false, @"Local\FixKey." + System.Security.Principal.WindowsIdentity.GetCurrent().User, out var first);
        if (!first) { Diagnostics.Log("CANCEL", "already running"); Shutdown(); return; }
        var menu = new ContextMenuStrip();
        menu.Items.Add(name).Enabled = false;
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => Stop());
        tray = new NotifyIcon
        {
            Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!),
            Text = $"FixKey • {name} • Alt+Q menu • Ctrl+Alt+F instant",
            ContextMenuStrip = menu,
            Visible = true
        };
        var thread = new Thread(() =>
        {
            try
            {
                var service = new HotkeyService(new RewriteCoordinator(provider), Notify);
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
