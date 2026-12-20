using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Windows;
using System.Windows.Input;
using FixKey.Core;
using FixKey.Settings;
using FixKey.Themes;
using FixKey.ViewModels;
using Shortcut = FixKey.Settings.Shortcut;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace FixKey.Views;

internal partial class SettingsWindow : Window
{
    private readonly SettingsViewModel vm;
    private readonly Func<AppSettings, Task> save;
    private readonly CancellationTokenSource closed = new();
    private bool? recording;
    private bool saving;
    private readonly Action quit;
    private readonly DispatcherTimer confirmation = new() { Interval = TimeSpan.FromSeconds(3) };

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint hwnd, int attribute, ref int value, int size);

    private void ApplyTitleBar(bool dark)
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        int enabled = dark ? 1 : 0;
        if (DwmSetWindowAttribute(hwnd, 20, ref enabled, sizeof(int)) < 0)
            DwmSetWindowAttribute(hwnd, 19, ref enabled, sizeof(int));
    }

    internal SettingsWindow(AppSettings saved, Func<AppSettings, Task> save, string? warning, bool overridden, Action quit)
    {
        this.quit = quit;
        this.save = save;
        vm = new(saved);
        InitializeComponent();
        ThemeService.Attach(this, ApplyTitleBar);
        confirmation.Tick += (_, _) => ClearConfirmation();
        Tabs.PreviewMouseDown += (_, _) => ClearConfirmation();
        Tabs.PreviewKeyDown += (_, _) => ClearConfirmation();
        DataContext = vm;
        Height = Math.Min(Height, SystemParameters.WorkArea.Height - 30);
        SessionNote.Visibility = overridden ? Visibility.Visible : Visibility.Collapsed;
        if (warning != null) vm.Report(warning, true);
        Closed += (_, _) =>
        {
            confirmation.Stop();
            closed.Cancel();
            StudioKey.Clear();
            ChatKey.Clear();
            closed.Dispose();
        };
        Closing += (_, e) => e.Cancel = saving;
        Deactivated += (_, _) => EndCapture();
        Tabs.SelectionChanged += (_, e) => { if (e.Source == Tabs) EndCapture(); };
        Loaded += (_, _) => Provider.Focus();
    }

    private void ClearConfirmation()
    {
        confirmation.Stop();
        vm.ClearConfirmation();
    }

    private void HandleKeys(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key == Key.Escape)
        {
            if (recording != null) EndCapture();
            else if (!saving) Close();
            e.Handled = true;
            return;
        }
        if (recording == null) return;
        e.Handled = true;
        if (key is Key.LeftAlt or Key.RightAlt or Key.LeftCtrl or Key.RightCtrl or Key.LeftShift
            or Key.RightShift or Key.LWin or Key.RWin) return;
        AcceptShortcut(new Shortcut((uint)Keyboard.Modifiers, KeyInterop.VirtualKeyFromKey(key)));
    }

    private void Record(object sender, RoutedEventArgs e)
    {
        recording = sender == InstantCapture;
        vm.Report("Press the new shortcut now. Escape stops recording.");
    }

    internal void AcceptShortcut(Shortcut shortcut)
    {
        if (recording == null) return;
        try
        {
            vm.SetShortcut(recording.Value, shortcut);
            EndCapture();
        }
        catch (SessionError ex) { vm.Report(ex.Message, true); }
    }

    private void EndCapture()
    {
        if (recording == null) return;
        recording = null;
        vm.Report("");
    }

    private void Reset(object sender, RoutedEventArgs e) { EndCapture(); vm.Reset(); }
    private void Add(object sender, RoutedEventArgs e) { vm.Add(); PresetName.Focus(); }
    private void Delete(object sender, RoutedEventArgs e) => vm.Remove();
    private void Up(object sender, RoutedEventArgs e) => vm.Move(-1);
    private void Down(object sender, RoutedEventArgs e) => vm.Move(1);

    private void KeyChanged(object sender, RoutedEventArgs e)
    {
        using var secret = ((System.Windows.Controls.PasswordBox)sender).SecurePassword;
        if (secret.Length == 0) return;
        if (sender == StudioKey) StudioClear.IsChecked = false;
        if (sender == ChatKey) ChatClear.IsChecked = false;
    }

    private void Browse(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "Google service account (*.json)|*.json", CheckFileExists = true,
            Title = "Choose your service account JSON file"
        };
        if (dialog.ShowDialog(this) != true) return;
        try { vm.Browse(dialog.FileName); vm.Report("Project ID loaded. You can override it here."); }
        catch (AiException) { vm.Report("Select a valid Google service account JSON file with a project ID.", true); }
    }

    private void OpenFolder(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(SettingsStore.DefaultFolder);
            Process.Start(new ProcessStartInfo(SettingsStore.DefaultFolder) { UseShellExecute = true });
        }
        catch { vm.Report("Couldn't open the settings folder. Check folder permissions.", true); }
    }

    private void SetBusy(bool value)
    {
        Tabs.IsEnabled = SaveButton.IsEnabled = !value;
    }

    private async void Probe(object sender, RoutedEventArgs e)
    {
        SetBusy(true);
        vm.Report("Testing connection…");
        try { vm.Report(await vm.ProbeAsync(StudioKey.Password, ChatKey.Password, closed.Token)); }
        catch (OperationCanceledException) { vm.Report("Test cancelled."); }
        catch (Exception ex) { vm.Report(App.Describe(ex), true); }
        finally { SetBusy(false); }
    }

    private async void Save(object sender, RoutedEventArgs e)
    {
        EndCapture();
        try
        {
            var next = vm.Build(StudioKey.Password, ChatKey.Password);
            saving = true;
            SetBusy(true);
            CloseButton.IsEnabled = QuitButton.IsEnabled = false;
            await save(next);
            StudioKey.Clear();
            ChatKey.Clear();
            vm.AcceptSaved(next);
            confirmation.Stop();
            confirmation.Start();
        }
        catch (Exception ex)
        {
            vm.Report(App.Describe(ex), true);
            return;
        }
        finally
        {
            saving = false;
            CloseButton.IsEnabled = QuitButton.IsEnabled = true;
            SetBusy(false);
        }
    }

    private void Quit(object sender, RoutedEventArgs e) => quit();

    private void CloseSettings(object sender, RoutedEventArgs e)
    {
        if (!saving) Close();
    }
}
