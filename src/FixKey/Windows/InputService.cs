using System.Diagnostics;
using FixKey.Core;
using static FixKey.Windows.NativeMethods;

namespace FixKey.Windows;

internal static class InputService
{
    private static readonly int[] Modifiers = [0x10, 0x11, 0x12, 0x5B, 0x5C];
    internal static bool Held(Func<int, bool> down, int key) => Modifiers.Any(down) || down(key);
    private static bool Down(int key) => GetAsyncKeyState(key) < 0;

    internal static async Task WaitForReleaseAsync(CancellationToken token, int shortcutKey)
    {
        var timer = Stopwatch.StartNew();
        if (Down(0x12))
        {
            // Mask a bare Alt release without synthesizing a physical modifier's key-up.
            Input[] mask = [new() { Type = 1, Key = 0xFC }, new() { Type = 1, Key = 0xFC, Flags = 2 }];
            if (SendInput(2, mask, 40) != 2) throw new SessionError("Windows blocked the Alt menu guard.");
        }
        while (Held(Down, shortcutKey))
        {
            if (timer.ElapsedMilliseconds >= 1200)
                throw new SessionError("Release the shortcut keys and try again.");
            await Task.Delay(15, token);
        }
        // Let WM_SYSKEYUP and transient menu focus settle before sampling the control.
        await Task.Delay(35, token);
        Diagnostics.Log("KEYS_RELEASED", $"ms={timer.ElapsedMilliseconds}");
    }

    // Subscribe only after capture. A null HWND unregisters both device classes.
    internal static bool Monitor(nint hwnd)
    {
        uint flags = hwnd == 0 ? 1u : 0x100u; // REMOVE or INPUTSINK
        RawDevice[] devices = [
            new() { Page = 1, Usage = 6, Flags = flags, Window = hwnd },
            new() { Page = 1, Usage = 2, Flags = flags, Window = hwnd }
        ];
        return RegisterRawInputDevices(devices, 2, 16);
    }

    internal static string? Interruption(RawPacket packet, bool armed)
    {
        if (!armed || packet.Device == 0) return null;
        if (packet.Type == 0)
            return (packet.MouseButtons & 0x155) != 0
                ? "mouse input (phase=transform, kind=buttondown)" : null;
        // Require a make packet AND WM_KEYDOWN or WM_SYSKEYDOWN. No key identity needed.
        if (packet.Type != 1 || (packet.KeyFlags & 1) != 0 ||
            packet.KeyMessage is not (0x100 or 0x104)) return null;
        return "keyboard input (phase=transform, kind=keydown)";
    }

    internal static string? ReadInterruption(nint handle, bool armed)
    {
        if (!armed) return null;
        uint size = 48;
        uint bytes = GetRawInputData(handle, 0x10000003, out var packet, ref size, 24);
        return bytes is 40 or 48 ? Interruption(packet, armed) : null;
    }

    internal static void Send(char key)
    {
        if (Held(Down, key)) throw new EditCancelled("input key or modifier still down");
        Input[] events = [
            new() { Type = 1, Key = 17 },
            new() { Type = 1, Key = key },
            new() { Type = 1, Key = key, Flags = 2 },
            new() { Type = 1, Key = 17, Flags = 2 }
        ];
        uint sent = SendInput(4, events, 40);
        if (sent == 4) return;
        if (sent == 2) SendInput(2, events[2..], 40);
        else if (sent is 1 or 3) SendInput(1, events[3..], 40);
        throw new SessionError("Windows blocked input. Try a non-elevated editor.");
    }
}
