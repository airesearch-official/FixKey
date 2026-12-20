namespace FixKey.Windows;

internal sealed class TrayService : IDisposable
{
    private readonly NotifyIcon icon;
    private readonly ToolStripMenuItem header = new() { Enabled = false };

    internal TrayService(Action settings, Action exit)
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add(header);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Settings...", null, (_, _) => settings());
        menu.Items.Add("Exit", null, (_, _) => exit());
        icon = new NotifyIcon
        {
            Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!),
            ContextMenuStrip = menu,
            Visible = true
        };
        icon.DoubleClick += (_, _) => settings();
    }

    internal void Restore()
    {
        // Reuse this NotifyIcon and its ID even if WinForms also saw the broadcast.
        icon.Visible = false;
        icon.Visible = true;
        Core.Diagnostics.Log("TRAY", "TaskbarCreated handled");
    }

    internal void Update(string summary)
    {
        header.Text = summary.Replace("&", "&&");
        string title = "FixKey • " + summary;
        icon.Text = title[..Math.Min(title.Length, 63)];
    }

    internal void Notify(string message) => icon.ShowBalloonTip(3500, "FixKey", message, ToolTipIcon.Info);

    public void Dispose()
    {
        icon.Visible = false;
        icon.ContextMenuStrip?.Dispose();
        icon.Icon?.Dispose();
        icon.Dispose();
    }
}
