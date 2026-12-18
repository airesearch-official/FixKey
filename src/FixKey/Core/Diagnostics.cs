using System.IO;
using System.Runtime.InteropServices;

namespace FixKey.Core;

internal static class Diagnostics
{
    private static TextWriter? output;

    [DllImport("kernel32.dll")]
    private static extern bool AttachConsole(uint process);

    internal static void Enable()
    {
        // WinExe has no console by default. Retain inherited test/pipe handles.
        if (Console.OpenStandardOutput() == Stream.Null) AttachConsole(uint.MaxValue);
        output = new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true };
        Log("START", "mock mode");
    }

    // Callers supply fixed labels, timings, lengths and native identifiers only.
    internal static void Log(string step, string detail = "")
    {
        try { output?.WriteLine($"{DateTime.Now:HH:mm:ss.fff} [{step}] {detail}"); }
        catch (IOException) { output = null; }
    }
}

internal sealed class EditCancelled(string reason) : OperationCanceledException(reason);
