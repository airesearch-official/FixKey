using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using FixKey.Core;
using FixKey.Providers;
using FixKey.Settings;
using FixKey.Themes;
using FixKey.Views;
using FixKey.Windows;
using Shortcut = FixKey.Settings.Shortcut;

namespace FixKey;

public partial class App : System.Windows.Application
{
    private readonly SettingsStore store = new(SettingsStore.DefaultFolder);
    private AppSettings current = new();
    private SettingsWindow? settings;
    private Mutex? instance;
    private TrayService? tray;
    private HotkeyService? engine;
    private string[] args = [];
    private bool stopping;
    private string? startupWarning;

    private RuntimeProvider Resolve(AppSettings saved) =>
        ProviderFactory.Create(args, Environment.GetEnvironmentVariable, saved);

    internal static string Describe(Exception error) => error switch
    {
        SessionError or AiException => error.Message,
        _ => "FixKey couldn't complete that operation. Check permissions and try again."
    };

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        args = e.Args;
        bool probe = args.Contains("--test-connection");
        if (probe || args.Contains("--debug")) Diagnostics.Enable();
        if (!probe)
        {
            instance = new Mutex(false, @"Local\FixKey." + System.Security.Principal.WindowsIdentity.GetCurrent().User, out var first);
            if (!first) { Diagnostics.Log("CANCEL", "already running"); Shutdown(); return; }
        }
        var clock = Stopwatch.StartNew();
        current = store.Load();
        startupWarning = store.Warning;
        RuntimeProvider runtime;
        try
        {
            runtime = Resolve(current);
            Diagnostics.Log("START", runtime.Name);
            if (probe)
            {
                if (runtime.Provider == null) throw new SessionError("Choose a provider in FixKey Settings.");
                await runtime.Provider.TestConnectionAsync(CancellationToken.None);
                Diagnostics.Log("CONNECTION", $"OK provider={runtime.Name} ms={clock.ElapsedMilliseconds}");
                Shutdown(0);
                return;
            }
        }
        catch (Exception ex)
        {
            startupWarning ??= Describe(ex);
            Diagnostics.Log(probe ? "CONNECTION" : "START", $"FAILED ms={clock.ElapsedMilliseconds} {Describe(ex)}");
            if (probe) { Shutdown(1); return; }
            runtime = RuntimeProvider.Missing;
        }

        try { StartupService.Current().RefreshPath(current.Startup); }
        catch (Exception)
        {
            startupWarning ??= "Couldn't update Start with Windows. Check permissions and save Settings again.";
        }

        ThemeService.Select(current.Theme);
        tray = new TrayService(() => OpenSettings(), Stop);
        tray.Update(runtime.Summary);
        var thread = new Thread(() =>
        {
            try
            {
                var service = new HotkeyService(runtime, current, Notify,
                    chord => Dispatcher.InvokeAsync(() => OpenSettings(chord)),
                    () => Dispatcher.InvokeAsync(() => { if (!stopping) tray?.Restore(); }));
                Dispatcher.InvokeAsync(() =>
                {
                    engine = service;
                    if (stopping) service.Stop();
                    else if (runtime.Provider == null || startupWarning != null)
                    {
                        if (startupWarning != null) Notify(startupWarning);
                        OpenSettings();
                    }
                });
                Dispatcher.Run();
            }
            catch (Exception ex)
            {
                Diagnostics.Log("CANCEL", "engine startup");
                Notify(Describe(ex));
                Thread.Sleep(3500);
            }
            finally { Dispatcher.InvokeAsync(() => Shutdown()); }
        }) { IsBackground = true, Name = "FixKey clipboard STA" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }

    private void OpenSettings(Shortcut? chord = null)
    {
        if (stopping) return;
        if (settings == null)
        {
            bool overridden = args.Contains("--mock") || Environment.GetEnvironmentVariables().Keys
                .Cast<string>().Any(k => k.StartsWith("FIXKEY_", StringComparison.OrdinalIgnoreCase));
            settings = new SettingsWindow(current, SaveAsync, startupWarning, overridden, Stop);
            settings.Closed += (_, _) =>
            {
                settings = null;
                ThemeService.Select(current.Theme);
            };
            settings.Show();
        }
        if (settings.WindowState == WindowState.Minimized) settings.WindowState = WindowState.Normal;
        settings.Activate();
        if (chord != null) settings.AcceptShortcut(chord.Value);
    }

    private async Task SaveAsync(AppSettings next)
    {
        if (engine == null || stopping) throw new SessionError("FixKey is starting. Try again in a moment.");
        var runtime = Resolve(next);
        await engine.ApplyAsync(runtime, next, () =>
            StartupService.Current().Apply(next.Startup, () => store.Save(next)));
        current = next;
        startupWarning = null;
        ThemeService.Select(current.Theme);
        tray?.Update(runtime.Summary);
    }

    private void Notify(string message) => Dispatcher.InvokeAsync(() => tray?.Notify(message));

    private void Stop()
    {
        stopping = true;
        settings?.Close();
        engine?.Stop();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        stopping = true;
        tray?.Dispose();
        instance?.Dispose();
        base.OnExit(e);
    }
}
