using System.Runtime.InteropServices;

namespace FixKey.Windows;

internal static class NativeMethods
{
    private const string User = "user32.dll", Kernel = "kernel32.dll";
    [StructLayout(LayoutKind.Sequential)]
    internal struct GuiInfo
    {
        public int Size, Flags;
        public nint Active, Focus, Capture, Menu, Move, Caret;
        public int Left, Top, Right, Bottom;
    }

    // x64 INPUT is a DWORD and an 8-byte aligned 32-byte union.
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    internal struct Input
    {
        [FieldOffset(0)] public uint Type;
        [FieldOffset(8)] public ushort Key;
        [FieldOffset(12)] public uint Flags;
    }

    internal delegate void WinEvent(nint hook, uint kind, nint hwnd, int obj, int child, uint thread, uint time);

    [DllImport(User, CharSet = CharSet.Unicode)] internal static extern int RegisterWindowMessage(string name);
    [DllImport(User)] internal static extern bool RegisterHotKey(nint hwnd, int id, uint modifiers, uint key);
    [DllImport(User)] internal static extern bool UnregisterHotKey(nint hwnd, int id);
    [DllImport(User)] internal static extern nint GetForegroundWindow();
    internal delegate nint InputHook(int code, nint message, nint data);
    [DllImport(User, EntryPoint = "SetWindowsHookExW")]
    internal static extern nint SetWindowsHookEx(int type, InputHook hook, nint module, uint thread);
    [DllImport(User)] internal static extern bool UnhookWindowsHookEx(nint hook);
    [DllImport(User)] internal static extern nint CallNextHookEx(nint hook, int code, nint message, nint data);
    [DllImport(Kernel, EntryPoint = "GetModuleHandleW")] internal static extern nint GetModuleHandle(nint name);
    [DllImport(User)] internal static extern bool GetWindowRect(nint hwnd, out NativeRect bounds);
    [DllImport(User, EntryPoint = "SetWindowLongW")] internal static extern int SetWindowLong(nint hwnd, int index, int value);
    [DllImport(User)] internal static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int width, int height, uint flags);
    [DllImport(User)] internal static extern nint MonitorFromPoint(Point point, uint flags);
    [DllImport(User, EntryPoint = "GetMonitorInfoW")] internal static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);
    [DllImport("shcore.dll")] internal static extern int GetDpiForMonitor(nint monitor, int type, out uint x, out uint y);
    internal struct NativeRect { public int Left, Top, Right, Bottom; }
    internal struct MonitorInfo { public int Size; public NativeRect Bounds, Work; public uint Flags; }
    [DllImport(User)] internal static extern bool GetCursorPos(out Point point);
    [DllImport(User)] internal static extern bool ClientToScreen(nint window, ref Point point);
    [DllImport(User)] internal static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);
    [DllImport(User)] internal static extern bool GetGUIThreadInfo(uint thread, ref GuiInfo info);
    [DllImport(User)] internal static extern nint SetWinEventHook(uint min, uint max, nint dll, WinEvent callback, uint pid, uint thread, uint flags);
    [DllImport(User)] internal static extern bool UnhookWinEvent(nint hook);
    [DllImport(User)] internal static extern short GetAsyncKeyState(int key);
    [DllImport(User)] internal static extern uint SendInput(uint count, Input[] input, int size);
    [StructLayout(LayoutKind.Sequential)]
    internal struct RawDevice
    {
        public ushort Page, Usage;
        public uint Flags;
        public nint Window;
    }

    // RAWINPUTHEADER is 24 bytes on x64, followed by RAWKEYBOARD or RAWMOUSE.
    [StructLayout(LayoutKind.Explicit, Size = 48)]
    internal struct RawPacket
    {
        [FieldOffset(0)] public uint Type;
        [FieldOffset(8)] public nint Device;
        [FieldOffset(26)] public ushort KeyFlags;
        [FieldOffset(28)] public ushort MouseButtons;
        [FieldOffset(32)] public uint KeyMessage;
    }

    [DllImport(User)] internal static extern bool RegisterRawInputDevices(RawDevice[] devices, uint count, uint size);
    [DllImport(User)] internal static extern uint GetRawInputData(nint input, uint command, out RawPacket packet, ref uint size, uint headerSize);
    [DllImport(User, CharSet = CharSet.Unicode)] internal static extern int GetClassName(nint hwnd, System.Text.StringBuilder name, int length);
    [DllImport(User, EntryPoint = "GetWindowLongW")] internal static extern int GetWindowLong(nint hwnd, int index);
    [DllImport(User, EntryPoint = "SendMessageTimeoutW")] internal static extern nint SendMessageTimeout(nint hwnd, uint msg, ref int start, ref int end, uint flags, uint timeout, out nuint result);
    [DllImport(User)] internal static extern bool AddClipboardFormatListener(nint hwnd);
    [DllImport(User)] internal static extern bool RemoveClipboardFormatListener(nint hwnd);
    [DllImport(User)] internal static extern uint GetClipboardSequenceNumber();
    [DllImport(User)] internal static extern nint GetClipboardOwner();
    [DllImport(User)] internal static extern bool OpenClipboard(nint hwnd);
    [DllImport(User)] internal static extern bool CloseClipboard();
    [DllImport(User)] internal static extern bool EmptyClipboard();
    [DllImport(User, SetLastError = true)] internal static extern uint EnumClipboardFormats(uint previous);
    [DllImport(User)] internal static extern nint GetClipboardData(uint format);
    [DllImport(User)] internal static extern nint SetClipboardData(uint format, nint data);
    [DllImport(User, CharSet = CharSet.Unicode)] internal static extern uint RegisterClipboardFormat(string name);
    [DllImport(Kernel)] internal static extern nuint GlobalSize(nint handle);
    [DllImport(Kernel)] internal static extern nint GlobalAlloc(uint flags, nuint bytes);
    [DllImport(Kernel)] internal static extern nint GlobalLock(nint handle);
    [DllImport(Kernel)] internal static extern bool GlobalUnlock(nint handle);
    [DllImport(Kernel)] internal static extern nint GlobalFree(nint handle);
    [DllImport("ole32.dll")] internal static extern nint OleDuplicateData(nint source, ushort format, uint flags);
    [DllImport("gdi32.dll")] internal static extern bool DeleteObject(nint obj);
    [DllImport("gdi32.dll")] internal static extern bool DeleteEnhMetaFile(nint obj);
    [DllImport("gdi32.dll")] internal static extern uint GetEnhMetaFileBits(nint obj, uint length, nint buffer);
    [DllImport("gdi32.dll", EntryPoint = "GetObjectW")] internal static extern int GetBitmap(nint obj, int size, out BitmapInfo info);
    internal struct BitmapInfo
    {
        public int Type, Width, Height, Stride;
        public ushort Planes, Bits;
        public nint Data;
    }
}
