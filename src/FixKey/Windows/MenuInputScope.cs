using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using FixKey.Core;
using FixKey.Views;
using static FixKey.Windows.NativeMethods;

namespace FixKey.Windows;

internal enum MenuCommand { None, Cancel, Up, Down, Accept, First = 10, Last = 16 }

// Installed on the menu's STA only while visible. Callbacks queue UI work and
// retain only a pending menu command. Unrelated input always reaches the editor.
internal sealed class MenuInputScope : IDisposable
{
    private readonly ActionMenu menu;
    private readonly nint target, hwnd;
    private readonly InputHook keyboardCallback, mouseCallback;
    private nint keyboard, mouse;
    private MenuCommand pending;
    private bool disposed, dismissing;

    internal MenuInputScope(ActionMenu menu, nint target)
    {
        this.menu = menu;
        this.target = target;
        hwnd = menu.Handle;
        keyboardCallback = Keyboard;
        mouseCallback = Mouse;
        var module = GetModuleHandle(0);
        keyboard = SetWindowsHookEx(13, keyboardCallback, module, 0); // WH_KEYBOARD_LL
        mouse = SetWindowsHookEx(14, mouseCallback, module, 0); // WH_MOUSE_LL
        if (keyboard == 0 || mouse == 0)
        {
            Dispose();
            throw new SessionError("Cannot enable menu navigation. Try Instant Fix.");
        }
        menu.IsVisibleChanged += VisibilityChanged;
    }

    private void VisibilityChanged(object sender, DependencyPropertyChangedEventArgs args)
    {
        if (!menu.IsVisible) Dispose();
    }

    internal static MenuCommand Map(int vk) => vk switch
    {
        >= 0x31 and <= 0x37 => MenuCommand.First + (vk - 0x31),
        >= 0x61 and <= 0x67 => MenuCommand.First + (vk - 0x61),
        0x26 => MenuCommand.Up,
        0x28 or 0x09 => MenuCommand.Down,
        0x0D => MenuCommand.Accept,
        0x1B => MenuCommand.Cancel,
        _ => MenuCommand.None
    };

    private void Queue(MenuCommand command)
    {
        if (dismissing || disposed) return;
        dismissing = command == MenuCommand.Cancel;
        menu.Dispatcher.InvokeAsync(() =>
        {
            if (!disposed)
                menu.Navigate(dismissing || GetForegroundWindow() != target ? MenuCommand.Cancel : command);
        }, DispatcherPriority.Input);
    }

    private nint Keyboard(int code, nint message, nint data)
    {
        if (code == 0 && !disposed && !dismissing && GetForegroundWindow() == target)
        {
            var (consume, command) = RouteKey(ref pending, Map(Marshal.ReadInt32(data)), message is 0x100 or 0x104);
            if (command != MenuCommand.None) Queue(command);
            if (consume) return 1;
        }
        return CallNextHookEx(0, code, message, data);
    }

    internal static (bool Consume, MenuCommand Dispatch) RouteKey(ref MenuCommand held, MenuCommand key, bool down)
    {
        if (key == MenuCommand.None) return (false, down ? MenuCommand.Cancel : MenuCommand.None);
        if (key is MenuCommand.Up or MenuCommand.Down or MenuCommand.Cancel)
            return (true, down ? key : MenuCommand.None);
        // Select on release so a held digit cannot repeat into the target.
        if (down) held = key;
        else if (held == key)
        {
            held = MenuCommand.None;
            return (true, key);
        }
        return (true, MenuCommand.None);
    }

    internal static bool Outside(NativeRect rect, int x, int y) =>
        x < rect.Left || x >= rect.Right || y < rect.Top || y >= rect.Bottom;

    private nint Mouse(int code, nint message, nint data)
    {
        // Only inspect button-down messages, using the live physical rectangle
        // so expanding the preset list and moving across monitors remain safe.
        if (code == 0 && !disposed && message is 0x201 or 0x204 or 0x207 or 0x20B &&
            (!GetWindowRect(hwnd, out var rect) || Outside(rect, Marshal.ReadInt32(data), Marshal.ReadInt32(data, 4))))
            Queue(MenuCommand.Cancel);
        return CallNextHookEx(0, code, message, data);
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        menu.IsVisibleChanged -= VisibilityChanged;
        if (keyboard != 0) UnhookWindowsHookEx(keyboard);
        if (mouse != 0) UnhookWindowsHookEx(mouse);
        GC.KeepAlive(keyboardCallback);
        GC.KeepAlive(mouseCallback);
    }
}
