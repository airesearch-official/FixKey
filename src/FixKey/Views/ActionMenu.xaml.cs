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
    private readonly ActionMenuViewModel model;
    private readonly TaskCompletionSource<ActionChoice?> result = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Point anchor;
    internal nint Handle => new WindowInteropHelper(this).EnsureHandle();
    internal Task<ActionChoice?> Result => result.Task;

    internal ActionMenu(Point anchor, Settings.Preset[]? presets = null)
    {
        this.anchor = anchor;
        InitializeComponent();
        Themes.ThemeService.Attach(this);
        DataContext = model = new(presets);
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
        PopupPlacement.Position(this, anchor, 338, 302 + 42 * Math.Min(5, model.Count - 5));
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
        try
        {
            if (model.Choose(index) is { } action) Finish(action);
            else { Place(); ScrollToSelection(); }
        }
        catch (SessionError ex) { result.TrySetException(ex); }
    }

    private void ScrollToSelection()
    {
        MenuScroll.UpdateLayout();
        if (MenuRows.ItemContainerGenerator.ContainerFromIndex(model.Index) is FrameworkElement item)
            item.BringIntoView();
    }

    internal void Navigate(MenuCommand command)
    {
        if (result.Task.IsCompleted) return;
        switch (command)
        {
            case MenuCommand.Cancel: Finish(null); break;
            case MenuCommand.Accept: Choose(model.Index); break;
            case MenuCommand.Up: model.Move(-1); ScrollToSelection(); break;
            case MenuCommand.Down: model.Move(1); ScrollToSelection(); break;
            case >= MenuCommand.First and <= MenuCommand.Last: Choose(command - MenuCommand.First); break;
        }
    }
}
