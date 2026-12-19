using System.Windows.Interop;
using System.Windows.Threading;
using FixKey.Core;
using static FixKey.Windows.NativeMethods;

namespace FixKey.Windows;

internal sealed class HotkeyService
{
    private readonly HwndSource source;
    private readonly RewriteCoordinator coordinator;
    private readonly Action<string> notify;
    private readonly Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
    private CancellationTokenSource? pending;
    private long updates;
    private bool stopping;
    private TransformWatch? transform;
    private string? cancellation;

    // Accessibility child events are hints. The keyboard focus HWND is authoritative.
    internal static string? FocusLoss(uint kind, nint eventWindow, nint original, TargetWindow? target,
        Func<TargetWindow, bool> changed) => kind switch
    {
        3 when eventWindow != 0 && eventWindow != original => "foreground changed",
        0x8005 when target != null && changed(target) => "focused control changed",
        _ => null
    };

    private void Cancel(string reason)
    {
        if (pending == null || cancellation != null) return;
        cancellation = reason;
        pending.Cancel();
    }

    internal HotkeyService(RewriteCoordinator coordinator, Action<string> notify)
    {
        this.coordinator = coordinator;
        this.notify = notify;
        source = new HwndSource(new HwndSourceParameters("FixKey") { WindowStyle = 0 });
        source.AddHook(Message);
        if (!AddClipboardFormatListener(source.Handle))
            throw new SessionError("Windows couldn't start clipboard monitoring.");
        if (!RegisterHotKey(source.Handle, 1, 0x4001, 0x51))
            throw new SessionError("Alt+Q is already in use. Free it and restart FixKey.");
        if (!RegisterHotKey(source.Handle, 2, 0x4003, 0x46))
        {
            UnregisterHotKey(source.Handle, 1);
            throw new SessionError("Ctrl+Alt+F is already in use. Free it and restart FixKey.");
        }
    }

    private nint Message(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        if (msg == 0x10) // WM_CLOSE must also wait for clipboard cleanup.
        {
            handled = true;
            Stop();
        }
        if (msg == 0x31D) updates++;
        if (msg == 0xFF && InputService.ReadInterruption(lParam, transform?.Armed == true) is string reason)
            Cancel(reason);
        if (msg == 0x312 && wParam is 1 or 2 && !stopping)
        {
            bool instant = wParam == 2;
            Diagnostics.Log("HOTKEY", instant ? "instant" : "menu");
            var window = GetForegroundWindow();
            dispatcher.InvokeAsync(() => Run(window, instant));
        }
        return 0;
    }

    private async void Run(nint window, bool instant)
    {
        if (pending != null || stopping)
        {
            Diagnostics.Log("CANCEL", "busy or exiting");
            return;
        }
        cancellation = null;
        using var session = new CancellationTokenSource();
        pending = session;
        nint foreground = 0, focus = 0;
        WinEvent? watch = null;
        try
        {
            if (window == 0 || GetForegroundWindow() != window) throw new EditCancelled("foreground changed");
            TargetWindow? settled = null;
            watch = (_, kind, eventWindow, _, _, _, _) =>
            {
                if (pending != session || (kind == 0x8005 && transform?.Armed != true)) return;
                if (FocusLoss(kind, eventWindow, window, settled, static t => t.FocusChanged()) is string reason)
                    Cancel(reason);
            };
            foreground = SetWinEventHook(3, 3, 0, watch, 0, 0, 0);
            if (foreground == 0) throw new SessionError("Cannot monitor the foreground window.");
            await InputService.WaitForReleaseAsync(session.Token);
            var target = TargetWindow.Current();
            if (target.Window != window) throw new EditCancelled("foreground changed during release");
            settled = target;
            Diagnostics.Log("TARGET", $"hwnd=0x{window:X} pid={target.Process} focus=0x{target.Focus:X}");
            transform = new TransformWatch(
                subscribe: () =>
                {
                    focus = SetWinEventHook(0x8005, 0x8005, 0, watch, target.Process, 0, 0);
                    if (focus == 0) throw new SessionError("Cannot monitor focus safely.");
                    if (!InputService.Monitor(source.Handle))
                        throw new SessionError("Cannot monitor input safely.");
                },
                unsubscribe: () =>
                {
                    if (!InputService.Monitor(0)) Diagnostics.Log("WATCH", "raw input unregister failed");
                    if (UnhookWinEvent(focus)) focus = 0;
                });
            var selection = new SelectionService(source.Handle, target, () => updates, transform);
            var popup = new PopupSession(target, selection.Position.Caret ?? selection.Position.Cursor);
            await coordinator.RunAsync(selection, session.Token, popup, instant);
        }
        catch (EditCancelled ex) { Diagnostics.Log("CANCEL", ex.Message); }
        catch (OperationCanceledException) { Diagnostics.Log("CANCEL", cancellation ?? "cancelled"); }
        catch (AiException ex)
        {
            Diagnostics.Log("CANCEL", $"provider error={ex.Kind}");
            notify(ex.Message);
        }
        catch (SessionError ex)
        {
            Diagnostics.Log("CANCEL", ex.Message);
            notify(ex.Message);
        }
        catch (Exception ex)
        {
            Diagnostics.Log("CANCEL", $"unexpected {ex.GetType().Name}");
            notify("The edit could not finish. Check your selection and clipboard.");
        }
        finally
        {
            transform = null;
            if (foreground != 0) UnhookWinEvent(foreground);
            if (focus != 0) UnhookWinEvent(focus);
            GC.KeepAlive(watch);
            pending = null;
            if (stopping) Close();
        }
    }

    internal void Stop() => dispatcher.InvokeAsync(() =>
    {
        if (stopping) return;
        stopping = true;
        if (pending == null) Close();
        else Cancel("exit");
    });

    private void Close()
    {
        UnregisterHotKey(source.Handle, 1);
        UnregisterHotKey(source.Handle, 2);
        RemoveClipboardFormatListener(source.Handle);
        source.Dispose();
        dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);
    }
}
