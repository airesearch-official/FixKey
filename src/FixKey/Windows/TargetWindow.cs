using System.Text;
using System.Windows.Automation;
using System.Windows.Automation.Text;
using FixKey.Core;
using static FixKey.Windows.NativeMethods;

namespace FixKey.Windows;

internal sealed record TargetWindow(nint Window, uint Thread, uint Process, nint Focus)
{
    internal (Point Cursor, Point? Caret) CapturePosition()
    {
        GetCursorPos(out var cursor);
        GuiInfo info = new() { Size = 72 };
        if (GetGUIThreadInfo(Thread, ref info) && info.Caret != 0 && info.Bottom > info.Top)
        {
            var caret = new Point(info.Left, info.Bottom);
            if (ClientToScreen(info.Caret, ref caret) && MonitorFromPoint(caret, 0) != 0) return (cursor, caret);
        }
        return (cursor, null);
    }

    internal static TargetWindow Current()
    {
        var window = GetForegroundWindow();
        uint thread = GetWindowThreadProcessId(window, out uint pid);
        GuiInfo info = new() { Size = 72 };
        if (thread == 0 || !GetGUIThreadInfo(thread, ref info) || info.Focus == 0 ||
            pid == Environment.ProcessId)
            throw new SessionError("Focus an editable field and select some text.");
        return new(window, thread, pid, info.Focus);
    }

    internal bool FocusChanged()
    {
        GuiInfo info = new() { Size = 72 };
        return GetGUIThreadInfo(Thread, ref info) && info.Focus != 0 && info.Focus != Focus;
    }

    internal void Verify()
    {
        if (Current() != this) throw new EditCancelled("window, thread or focused control changed");
    }

    internal bool Owns(nint hwnd)
    {
        GetWindowThreadProcessId(hwnd, out uint pid);
        return pid == Process;
    }

    internal static void Validate(bool password, bool empty)
    {
        if (password) throw new SessionError("Password fields are excluded.");
        if (empty) throw new SessionError("Select some text first.");
    }

    private (int, int)? EditRange()
    {
        var name = new StringBuilder(128);
        GetClassName(Focus, name, name.Capacity);
        if (!name.ToString().Equals("Edit", StringComparison.OrdinalIgnoreCase) &&
            !name.ToString().StartsWith("RichEdit", StringComparison.OrdinalIgnoreCase)) return null;
        Validate((GetWindowLong(Focus, -16) & 0x20) != 0, false);
        int start = -1, end = -1;
        if (SendMessageTimeout(Focus, 0xB0, ref start, ref end, 2, 80, out _) == 0 ||
            start < 0 || end < 0) return null;
        Validate(false, start == end);
        return (start, end);
    }

    internal sealed record Metadata((int, int)? Range, string? Element, string? Text)
    {
        // HWND, thread, process and native keyboard focus are checked independently.
        public bool StillMatches(Metadata next, string original)
        {
            if (Range != null && Range != next.Range) return false;
            if (next.Text != null)
            {
                if (string.IsNullOrWhiteSpace(next.Text)) return false;
                string current = next.Text.ReplaceLineEndings("\n");
                string copied = original.ReplaceLineEndings("\n");
                // Chromium can replace the accessibility node when TextPattern first appears.
                // Length evidence is permitted only for a clipboard-only initial capture.
                if (Range == null && Text == null)
                    return current == copied || next.Text.Length == original.Length;
                if (current != copied || (Text != null && current != Text.ReplaceLineEndings("\n"))) return false;
            }
            return Element == null || next.Element == null || Element == next.Element;
        }
    }

    // A slow accessibility provider must not block the clipboard thread.
    private static readonly SemaphoreSlim ProbeSlot = new(1);
    internal async Task<Metadata> InspectAsync(CancellationToken token)
    {
        Verify();
        var range = EditRange();
        Metadata fallback = new(range, null, null);
        Metadata Fallback(string reason)
        {
            Diagnostics.Log("UIA", $"{reason} nativeRange={range.HasValue}");
            return fallback;
        }
        if (!ProbeSlot.Wait(0)) return Fallback("busy");
        var probe = Task.Run(() =>
        {
            try
            {
                var element = AutomationElement.FocusedElement;
                if (element == null || element.Current.ProcessId != Process) return fallback;
                if (element.Current.IsPassword) return (Metadata?)null;
                var id = string.Join(".", element.GetRuntimeId());
                if (range != null || !element.TryGetCurrentPattern(TextPattern.Pattern, out var pattern)
                    || ((TextPattern)pattern).SupportedTextSelection == SupportedTextSelection.None)
                    return fallback with { Element = id };
                var selections = ((TextPattern)pattern).GetSelection();
                if (selections.Length > 1) return new Metadata(null, id, "");
                if (selections.Length == 0) return fallback with { Element = id };
                var selection = selections[0];
                bool empty = selection.CompareEndpoints(TextPatternRangeEndpoint.Start,
                    selection, TextPatternRangeEndpoint.End) == 0;
                return new Metadata(null, id, empty ? "" : selection.GetText(1_000_000));
            }
            catch (Exception) { return fallback; }
            finally { ProbeSlot.Release(); }
        });
        Metadata? result;
        try { result = await probe.WaitAsync(TimeSpan.FromMilliseconds(250), token); }
        catch (TimeoutException) { return Fallback("timeout"); }
        Diagnostics.Log("UIA", result == null ? "password" : result.Text != null ? $"selection len={result.Text.Length}" :
            range.HasValue ? "native range" : result.Element != null ? "element only" : "unavailable");
        Validate(result == null, result?.Text == "");
        return result!;
    }
}
