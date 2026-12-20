using System.Windows;
using System.Windows.Interop;
using FixKey.Core;
using FixKey.ViewModels;
using FixKey.Windows;
using static FixKey.Windows.NativeMethods;

namespace FixKey.Views;

internal partial class StatusPill : Window, IDisposable
{
    internal const int PassiveStyles = 0x08000000 | 0x20 | 0x80 | 0x8; // NOACTIVATE, TRANSPARENT, TOOLWINDOW, TOPMOST

    internal StatusPill(ActionChoice choice)
    {
        InitializeComponent();
        Themes.ThemeService.Attach(this);
        DataContext = new StatusViewModel(choice);
    }

    internal void ShowAt(System.Drawing.Point anchor)
    {
        var handle = new WindowInteropHelper(this).EnsureHandle();
        SetWindowLong(handle, -20, GetWindowLong(handle, -20) | PassiveStyles);
        PopupPlacement.Position(this, anchor, 150, 54);
        VerifyStyles(handle);
        Show();
        PopupPlacement.Position(this, anchor, 150, 54);
        VerifyStyles(handle);
    }

    private static void VerifyStyles(nint handle)
    {
        if ((GetWindowLong(handle, -20) & PassiveStyles) != PassiveStyles)
            throw new SessionError("Cannot display status without intercepting input.");
    }

    public void Dispose() => Close();
}
