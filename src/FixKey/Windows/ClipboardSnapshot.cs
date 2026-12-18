using System.Runtime.InteropServices;
using FixKey.Core;
using static FixKey.Windows.NativeMethods;

namespace FixKey.Windows;

// Only accessed on the clipboard STA while the clipboard is open.
internal sealed class ClipboardSnapshot : IDisposable
{
    internal const int Budget = 25 * 1024 * 1024;
    private readonly List<(uint Format, nint Data)> entries = [];
    private static readonly uint Html = RegisterClipboardFormat("HTML Format");
    private static readonly uint Rtf = RegisterClipboardFormat("Rich Text Format");
    internal string? OriginalText { get; private set; }

    internal static void CheckBudget(ulong used, ulong next)
    {
        if (used > Budget || next > Budget - used)
            throw new SessionError("Clipboard exceeds the 25 MiB backup limit.");
    }

    internal static ClipboardSnapshot Take()
    {
        var backup = new ClipboardSnapshot();
        try
        {
            ulong used = 0;
            uint format = 0;
            while ((format = EnumClipboardFormats(format)) != 0)
            {
                // Private and owner-display handles can be pointers owned by another process.
                if (format is >= 0x80 and < 0xC000 or 3 or 9) continue;
                bool optional = format >= 0xC000 && format != Html && format != Rtf;
                nint source = GetClipboardData(format);
                ulong size = format switch
                {
                    2 when GetBitmap(source, 32, out var bitmap) != 0 =>
                        (ulong)bitmap.Stride * (uint)bitmap.Height * bitmap.Planes,
                    14 => GetEnhMetaFileBits(source, 0, 0),
                    _ => GlobalSize(source)
                };
                if (optional && size == 0) continue;
                CheckBudget(used, size);
                nint clone = size == 0 ? 0 : OleDuplicateData(source, (ushort)format, 2);
                if (clone == 0)
                {
                    if (optional) continue;
                    throw new SessionError("Couldn't back up the clipboard.");
                }
                backup.entries.Add((format, clone));
                used += size;
                if (format == 13) backup.OriginalText = ReadText(clone);
            }
            if (Marshal.GetLastPInvokeError() != 0)
                throw new SessionError("Couldn't enumerate the clipboard.");
            return backup;
        }
        catch { backup.Dispose(); throw; }
    }

    internal static string? ReadText(nint handle)
    {
        nuint size = GlobalSize(handle);
        CheckBudget(0, size);
        nint ptr = size < 2 ? 0 : GlobalLock(handle);
        if (ptr == 0) return null;
        try
        {
            var text = Marshal.PtrToStringUni(ptr, (int)size / 2)!;
            int end = text.IndexOf('\0');
            return end < 0 ? null : text[..end];
        }
        finally { GlobalUnlock(handle); }
    }

    internal static nint Allocate(byte[] bytes)
    {
        nint handle = GlobalAlloc(2, (nuint)bytes.Length);
        nint ptr = GlobalLock(handle);
        if (ptr == 0)
        {
            GlobalFree(handle);
            throw new SessionError("Cannot allocate clipboard data.");
        }
        Marshal.Copy(bytes, 0, ptr, bytes.Length);
        GlobalUnlock(handle);
        return handle;
    }

    internal void Restore()
    {
        if (!EmptyClipboard()) throw new SessionError("Cannot restore clipboard.");
        // Retry only untransferred handles, without emptying successful formats again.
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = 0; i < entries.Count; ++i)
            {
                var (format, data) = entries[i];
                if (data != 0 && SetClipboardData(format, data) != 0) entries[i] = (format, 0);
            }
        }
        if (entries.Any(entry => entry.Data != 0))
            throw new SessionError("Some clipboard formats couldn't be restored.");
    }

    public void Dispose()
    {
        foreach (var (format, data) in entries)
        {
            if (data == 0) continue;
            if (format == 2) DeleteObject(data);
            else if (format == 14) DeleteEnhMetaFile(data);
            else GlobalFree(data);
        }
        entries.Clear();
    }
}
