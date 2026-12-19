using System.Diagnostics;
using System.Text;
using FixKey.Core;
using static FixKey.Windows.NativeMethods;

namespace FixKey.Windows;

internal sealed class SelectionService(nint hwnd, TargetWindow target, Func<long> updates, TransformWatch watch)
    : ISelectionService
{
    public TransformWatch Watch { get; } = watch;
    private TargetWindow.Metadata? metadata;
    private uint restoredSequence;
    private string captured = "";
    internal (Point Cursor, Point? Caret) Position { get; } = target.CapturePosition();

    private static void Ensure(bool condition, string reason)
    {
        if (!condition) throw new EditCancelled(reason);
    }

    private async Task OpenAsync(bool restoring = false)
    {
        for (int i = 0; i < (restoring ? 100 : 25); i++)
        {
            if (OpenClipboard(hwnd)) return;
            await Task.Delay(12);
        }
        throw new SessionError(restoring
            ? "Clipboard locked. FixKey could not restore your previous clipboard."
            : "Clipboard busy. Close other clipboard tools and try again.");
    }

    private async Task<(ClipboardSnapshot Backup, uint Sequence)> BackupAsync()
    {
        await OpenAsync();
        try
        {
            var backup = ClipboardSnapshot.Take();
            return (backup, GetClipboardSequenceNumber());
        }
        finally { CloseClipboard(); }
    }

    internal static bool Accept(string? value, uint before, uint after, bool notified, bool targetOwner) =>
        notified && before != after && targetOwner && !string.IsNullOrWhiteSpace(value);

    private static string Normalize(string value) => value.ReplaceLineEndings("\n");

    public async Task<string> CaptureAsync(CancellationToken token)
    {
        metadata = await target.InspectAsync(token);
        var (snapshot, sequence) = await BackupAsync();
        using var backup = snapshot;
        token.ThrowIfCancellationRequested();
        target.Verify();
        Ensure(sequence == GetClipboardSequenceNumber(), "clipboard changed before copy");
        var timer = Stopwatch.StartNew();
        Diagnostics.Log("COPY", $"start seq={sequence}");
        long initial = updates();
        uint? observed = null;
        try
        {
            InputService.Send('C');
            // Finish cleanup even if the user changes focus during the copy.
            while (timer.ElapsedMilliseconds < 1200)
            {
                await Task.Delay(12);
                var current = GetClipboardSequenceNumber();
                if (timer.ElapsedMilliseconds <= 1200 && updates() != initial && current != sequence &&
                    target.Owns(GetClipboardOwner()))
                {
                    observed = current;
                    break;
                }
            }
        }
        finally
        {
            if (GetClipboardSequenceNumber() != sequence && target.Owns(GetClipboardOwner()))
            {
                uint copied = GetClipboardSequenceNumber();
                Ensure(observed == null || observed == copied, "clipboard replaced after copy notification");
                await OpenAsync(restoring: true);
                try
                {
                    Ensure(copied == GetClipboardSequenceNumber() && target.Owns(GetClipboardOwner()),
                        "clipboard changed while opening copy");
                    try
                    {
                        if (observed == copied)
                        {
                            string? value = ClipboardSnapshot.ReadText(GetClipboardData(13));
                            if (Accept(value, sequence, copied, updates() != initial, target.Owns(GetClipboardOwner())))
                                captured = value!;
                        }
                        else Diagnostics.Log("COPY", "copy timed out or sequence changed");
                    }
                    finally
                    {
                        backup.Restore();
                    }
                }
                finally { CloseClipboard(); }
                restoredSequence = GetClipboardSequenceNumber();
                Diagnostics.Log("COPY", $"seq={copied} len={captured.Length} ms={timer.ElapsedMilliseconds} restored={restoredSequence}");
            }
            else
            {
                Diagnostics.Log("COPY", $"seq={GetClipboardSequenceNumber()} ms={timer.ElapsedMilliseconds} " +
                    (sequence == GetClipboardSequenceNumber() ? "no sequence change" : "different owner"));
            }
        }
        Check(token);
        if (captured.Length == 0)
            throw new SessionError("No selection detected. Highlight text and try again.");
        if (metadata.Text != null) Ensure(Normalize(metadata.Text) == Normalize(captured), "UIA and copied text differ");
        return captured;
    }

    internal static bool CanRestore(uint expected, uint actual, nint owner, nint ours) =>
        expected == actual && owner == ours;

    private void Check(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        target.Verify();
    }

    public async Task PasteAsync(string replacement, CancellationToken token)
    {
        Check(token);
        Ensure(restoredSequence == GetClipboardSequenceNumber(), "clipboard changed during transform");
        var current = await target.InspectAsync(token);
        Ensure(metadata!.StillMatches(current, captured), "selection or element changed");
        var (snapshot, sequence) = await BackupAsync();
        using var backup = snapshot;
        Ensure(sequence == restoredSequence, "clipboard changed during verification");
        var bytes = Encoding.Unicode.GetBytes(replacement + '\0');
        ClipboardSnapshot.CheckBudget(0, (ulong)bytes.Length);
        await OpenAsync();
        uint staged = 0;
        bool changed = false;
        try
        {
            try
            {
                Check(token);
                Ensure(sequence == GetClipboardSequenceNumber(), "clipboard changed before staging");
                nint data = ClipboardSnapshot.Allocate(bytes);
                try
                {
                    if (!EmptyClipboard()) throw new SessionError("Cannot prepare paste.");
                    changed = true;
                    if (SetClipboardData(13, data) == 0) throw new SessionError("Cannot prepare text.");
                    data = 0;
                    uint exclude = RegisterClipboardFormat("ExcludeClipboardContentFromMonitorProcessing");
                    nint flag = ClipboardSnapshot.Allocate(BitConverter.GetBytes(1));
                    if (exclude == 0 || SetClipboardData(exclude, flag) == 0) GlobalFree(flag);
                }
                finally { if (data != 0) GlobalFree(data); }
            }
            finally
            {
                CloseClipboard();
                staged = GetClipboardSequenceNumber();
            }
            Watch.Disarm();
            Check(token);
            Ensure(CanRestore(staged, GetClipboardSequenceNumber(), GetClipboardOwner(), hwnd), "paste clipboard replaced");
            Diagnostics.Log("PASTE", $"sending len={replacement.Length}");
            InputService.Send('V');
            // Ctrl+V is asynchronous. Don't shorten this grace period on cancellation.
            await Task.Delay(300);
        }
        finally
        {
            if (changed)
            {
                await OpenAsync(restoring: true);
                try
                {
                    if (CanRestore(staged, GetClipboardSequenceNumber(), GetClipboardOwner(), hwnd))
                        backup.Restore();
                }
                finally { CloseClipboard(); }
            }
        }
    }
}
