using System.Windows;
using System.Windows.Interop;
using FixKey.Core;
using FixKey.ViewModels;
using FixKey.Windows;
using static FixKey.Windows.NativeMethods;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using Point = System.Drawing.Point;

namespace FixKey.Views;

internal partial class ActionMenu : Window
{
    internal const int MenuStyles = 0x08000000 | 0x80 | 0x8; // NOACTIVATE | TOOLWINDOW | TOPMOST
    private readonly ActionMenuViewModel model = new();
    private readonly TaskCompletionSource<ActionChoice?> result = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Point anchor;
    internal nint Handle => new WindowInteropHelper(this).EnsureHandle();
    internal Task<ActionChoice?> Result => result.Task;

    internal ActionMenu(Point anchor)
    {
        this.anchor = anchor;
        InitializeComponent();
        DataContext = model;
        Closed += (_, _) => result.TrySetResult(null);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        SetWindowLong(hwnd, -20, GetWindowLong(hwnd, -20) | MenuStyles);
        HwndSource.FromHwnd(hwnd)!.AddHook(WindowMessage);
    }

    private static nint WindowMessage(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message != 0x21) return 0; // WM_MOUSEACTIVATE
        handled = true;
        return 3; // MA_NOACTIVATE still delivers the click.
    }

    internal void Place()
    {
        PopupPlacement.Position(this, anchor, 338, model.Expanded ? 386 : 302);
        if ((GetWindowLong(Handle, -20) & MenuStyles) != MenuStyles)
            throw new SessionError("Cannot display the menu without taking focus.");
    }

    private void Dismiss(object sender, RoutedEventArgs e) => Finish(null);

    private void Finish(ActionChoice? choice)
    {
        if (!result.TrySetResult(choice)) return;
        Hide();
    }

    private void Hover(object sender, MouseEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is MenuItemViewModel row) model.Select(row.Number - 1);
    }

    private void Pick(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is MenuItemViewModel row) Choose(row.Number - 1);
    }

    private void Choose(int index)
    {
        if (index < 0 || index >= model.Count) return;
        if (model.Choose(index) is { } action) Finish(action);
        else
        {
            try { Place(); }
            catch (SessionError ex) { result.TrySetException(ex); }
        }
    }

    internal void Navigate(MenuCommand command)
    {
        if (result.Task.IsCompleted) return;
        switch (command)
        {
            case MenuCommand.Cancel: Finish(null); break;
            case MenuCommand.Accept: Choose(model.Index); break;
            case MenuCommand.Up: model.Move(-1); break;
            case MenuCommand.Down: model.Move(1); break;
            case >= MenuCommand.First and <= MenuCommand.Last: Choose(command - MenuCommand.First); break;
        }
    }
}
