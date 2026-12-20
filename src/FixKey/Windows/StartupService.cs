using Microsoft.Win32;

namespace FixKey.Windows;

internal sealed class StartupService(Func<string?> read, Action<string?> write, string executable)
{
    private const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
    internal static StartupService Current() => new(
        () =>
        {
            using var key = Registry.CurrentUser.OpenSubKey(Run);
            return key?.GetValue("FixKey") as string;
        },
        value =>
        {
            using var key = Registry.CurrentUser.CreateSubKey(Run);
            if (value == null) key.DeleteValue("FixKey", false);
            else key.SetValue("FixKey", value, RegistryValueKind.String);
        }, Environment.ProcessPath!);

    internal void RefreshPath(bool enabled)
    {
        if (enabled) Apply(true, () => { });
    }

    internal void Apply(bool enabled, Action persist)
    {
        string? previous = read();
        string? next = enabled ? $"\"{executable}\"" : null;
        if (next != previous) write(next);
        try { persist(); }
        catch
        {
            if (next != previous) write(previous);
            throw;
        }
    }
}
