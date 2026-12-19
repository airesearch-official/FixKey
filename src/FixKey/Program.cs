namespace FixKey;

internal static class Program
{
    [STAThread]
    public static void Main()
    {
        // Set the process context before WPF or NotifyIcon creates the first HWND.
        System.Windows.Forms.Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        App.Main();
    }
}
