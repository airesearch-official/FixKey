using System.Diagnostics;

namespace FixKey.Core;

internal interface IAiProvider
{
    Task<string> RewriteAsync(string text, CancellationToken token);
}

internal interface ISelectionService
{
    TransformWatch Watch { get; }
    Task<string> CaptureAsync(CancellationToken token);
    Task PasteAsync(string replacement, CancellationToken token);
}

// Per attempt. Keep the selection protected through asynchronous paste validation.
// The paste path disarms before sending input. Disposal covers all other exits.
internal sealed class TransformWatch(Action subscribe, Action unsubscribe) : IDisposable
{
    internal bool Armed { get; private set; }

    internal void Arm()
    {
        subscribe();
        Armed = true;
        Diagnostics.Log("WATCH", "armed phase=transform");
    }

    internal void Disarm()
    {
        if (!Armed) return;
        Armed = false;
        unsubscribe();
        Diagnostics.Log("WATCH", "disarmed");
    }

    public void Dispose() => Disarm();
}

internal sealed class RewriteCoordinator(IAiProvider provider)
{
    private int busy;

    public async Task RunAsync(ISelectionService selection, CancellationToken token)
    {
        if (Interlocked.Exchange(ref busy, 1) != 0)
        {
            Diagnostics.Log("CANCEL", "busy");
            return;
        }
        try
        {
            token.ThrowIfCancellationRequested();
            string original = await selection.CaptureAsync(token);
            token.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(original))
            {
                Diagnostics.Log("CANCEL", "empty selection");
                return;
            }
            using var watch = selection.Watch;
            watch.Arm();
            token.ThrowIfCancellationRequested();
            long start = Stopwatch.GetTimestamp();
            string result;
            try { result = await provider.RewriteAsync(original, token); }
            finally { Diagnostics.Log("TRANSFORM", $"ms={Stopwatch.GetElapsedTime(start).TotalMilliseconds:F0}"); }
            token.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(result) || result.Contains('\0') || result == original)
            {
                Diagnostics.Log("CANCEL", result == original ? "unchanged" : "invalid output");
                return;
            }
            await selection.PasteAsync(result, token);
            Diagnostics.Log("PASTE", "ok (input sent)");
        }
        finally { Volatile.Write(ref busy, 0); }
    }
}

internal sealed class SessionError(string message) : Exception(message);
