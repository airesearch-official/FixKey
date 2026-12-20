using Microsoft.Win32;
using FixKey.Core;
using FixKey.Providers;
using FixKey.Windows;
using static FixKey.Windows.NativeMethods;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace FixKey.Tests;

[TestClass]
public class RewriteCoordinatorTests
{
    private sealed class Editor : ISelectionService
    {
        public TransformWatch Watch { get; init; } = new(() => { }, () => { });
        public Action? DuringCapture, DuringPaste;
        public string Text = "teh";
        public int Copies, Pastes;
        public string? Result;
        public string? Error;
        public Task<string> CaptureAsync(CancellationToken token)
        {
            Copies++;
            DuringCapture?.Invoke();
            if (Error != null) throw new SessionError(Error);
            return Task.FromResult(Text);
        }
        public Task PasteAsync(string replacement, CancellationToken token)
        {
            Watch.Disarm();
            DuringPaste?.Invoke();
            Pastes++;
            Result = replacement;
            if (Error != null) throw new SessionError(Error);
            return Task.CompletedTask;
        }
    }

    private sealed class Delayed : IAiProvider
    {
        internal readonly TaskCompletionSource<string> Completion = new();
        public Task<string> RewriteAsync(string text, CancellationToken token,
            RewriteAction action = RewriteAction.Grammar, string? instruction = null) => Completion.Task;
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task WatchOnlyInterruptsPhysicalInputBetweenCopyAndPaste(bool typeDuringTransform)
    {
        var provider = new Delayed();
        using var cancel = new CancellationTokenSource();
        var events = new List<string>();
        var watch = new TransformWatch(() => events.Add("armed"), () => events.Add("disarmed"));
        var down = new RawPacket { Type = 1, Device = 7, KeyMessage = 0x100 };
        void Deliver(RawPacket packet)
        {
            if (InputService.Interruption(packet, watch.Armed) != null) cancel.Cancel();
        }
        var editor = new Editor
        {
            Watch = watch,
            DuringCapture = () =>
            {
                events.Add("copy");
                Deliver(down);
                Deliver(new RawPacket { Device = 7, MouseButtons = 1 });
            },
            DuringPaste = () =>
            {
                events.Add("paste");
                Deliver(down);
            }
        };
        var run = new RewriteCoordinator(provider).RunAsync(editor, cancel.Token);
        Assert.IsTrue(watch.Armed);
        Deliver(down with { KeyMessage = 0x105, KeyFlags = 1 });
        Deliver(down with { KeyMessage = 0x101 });
        Deliver(down with { Device = 0 });
        Assert.IsFalse(cancel.IsCancellationRequested);
        if (typeDuringTransform) Deliver(down);
        provider.Completion.SetResult("the");
        if (typeDuringTransform)
        {
            await Assert.ThrowsAsync<OperationCanceledException>(() => run);
            Assert.AreEqual(0, editor.Pastes);
            CollectionAssert.AreEqual(new[] { "copy", "armed", "disarmed" }, events);
        }
        else
        {
            await run;
            Assert.IsFalse(cancel.IsCancellationRequested);
            Assert.AreEqual(1, editor.Pastes);
            CollectionAssert.AreEqual(new[] { "copy", "armed", "disarmed", "paste" }, events);
        }
        Assert.IsFalse(watch.Armed);
    }

    [TestMethod]
    public async Task LockAndSuspendRejectLateReplyUntilBothAreCleared()
    {
        using var session = new CancellationTokenSource();
        var provider = new Delayed();
        var editor = new Editor();
        int resumed = 0;
        var guard = new SessionGuard(_ => session.Cancel(), () => resumed++);
        var run = new RewriteCoordinator(provider).RunAsync(editor, session.Token);
        guard.PowerChanged(PowerModes.StatusChange);
        Assert.IsFalse(session.IsCancellationRequested);
        guard.SessionChanged(SessionSwitchReason.SessionLock);
        Assert.IsTrue(session.IsCancellationRequested);
        guard.PowerChanged(PowerModes.Suspend);
        guard.SessionChanged(SessionSwitchReason.SessionUnlock);
        Assert.IsTrue(guard.Blocked);
        Assert.AreEqual(0, resumed);
        guard.PowerChanged(PowerModes.Resume);
        Assert.IsFalse(guard.Blocked);
        Assert.AreEqual(1, resumed);
        provider.Completion.SetResult("the");
        await Assert.ThrowsAsync<OperationCanceledException>(() => run);
        Assert.IsFalse(editor.Watch.Armed);
        Assert.AreEqual(0, editor.Pastes);
    }

    [TestMethod]
    public async Task HundredOfflineEditsLeaveNoArmedWatch()
    {
        int subscriptions = 0;
        var engine = new RewriteCoordinator(new MockProvider(0));
        var editor = new Editor { Watch = new TransformWatch(() => subscriptions++, () => subscriptions--) };
        for (int i = 1; i <= 100; i++)
        {
            await engine.RunAsync(editor, default);
            Assert.AreEqual(i, editor.Copies);
            Assert.AreEqual(i, editor.Pastes);
            Assert.AreEqual(0, subscriptions);
        }
    }

    [TestMethod]
    public async Task ThreeSecondDelayAllowsPointerMotionAndPastesOnce()
    {
        var editor = new Editor();
        using var cancel = new CancellationTokenSource();
        var run = new RewriteCoordinator(new MockProvider(3000)).RunAsync(editor, cancel.Token);
        for (int i = 0; i < 30; ++i)
        {
            if (InputService.Interruption(new RawPacket { Device = 1 }, editor.Watch.Armed) != null) cancel.Cancel();
            await Task.Delay(50);
        }
        await run;
        Assert.AreEqual("the", editor.Result);
        Assert.AreEqual(1, editor.Copies);
        Assert.AreEqual(1, editor.Pastes);
    }

    [TestMethod]
    public async Task SingleCopyAndPastePreservesStructure()
    {
        var editor = new Editor { Text = "Teh  grammer!\r\nrecieve 🦊\tTEH otherteh 中文" };
        await new RewriteCoordinator(new MockProvider(0)).RunAsync(editor, default);
        Assert.AreEqual("The  grammar!\r\nreceive 🦊\tTHE otherteh 中文", editor.Result);
        Assert.AreEqual(1, editor.Copies);
        Assert.AreEqual(1, editor.Pastes);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("  ")]
    [DataRow("already correct")]
    public async Task SkipUnchangedOrEmpty(string value)
    {
        var editor = new Editor { Text = value };
        await new RewriteCoordinator(new MockProvider(0)).RunAsync(editor, default);
        Assert.AreEqual(0, editor.Pastes);
    }

    [TestMethod]
    public async Task MockFailureLeavesSelectionAlone()
    {
        var editor = new Editor();
        await Assert.ThrowsAsync<SessionError>(() =>
            new RewriteCoordinator(new MockProvider(1, true)).RunAsync(editor, default));
        Assert.IsFalse(editor.Watch.Armed);
        Assert.AreEqual(0, editor.Pastes);
    }

    [TestMethod]
    public async Task DelayHonorsCancellation()
    {
        using var cancel = new CancellationTokenSource();
        var editor = new Editor();
        var run = new RewriteCoordinator(new MockProvider(60000)).RunAsync(editor, cancel.Token);
        cancel.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() => run);
        Assert.AreEqual(0, editor.Pastes);
    }

    [TestMethod]
    public async Task IgnoreRepeatedShortcutAndLateReply()
    {
        var provider = new Delayed();
        var engine = new RewriteCoordinator(provider);
        var editor = new Editor();
        using var cancel = new CancellationTokenSource();
        var first = engine.RunAsync(editor, cancel.Token);
        await engine.RunAsync(editor, default);
        cancel.Cancel();
        provider.Completion.SetResult("the");
        await Assert.ThrowsAsync<OperationCanceledException>(() => first);
        Assert.AreEqual(1, editor.Copies);
        Assert.AreEqual(0, editor.Pastes);
        await engine.RunAsync(editor, default);
        Assert.AreEqual(1, editor.Pastes);
    }

    [TestMethod]
    [DataRow("clipboard busy")]
    [DataRow("copy timeout")]
    [DataRow("backup too large")]
    public async Task CaptureErrorDoesNotPaste(string reason)
    {
        var editor = new Editor { Error = reason };
        await Assert.ThrowsAsync<SessionError>(() =>
            new RewriteCoordinator(new MockProvider()).RunAsync(editor, default));
        Assert.AreEqual(0, editor.Pastes);
    }

    [TestMethod]
    public async Task NeverRetryUncertainPaste()
    {
        var provider = new Delayed();
        var editor = new Editor();
        var run = new RewriteCoordinator(provider).RunAsync(editor, default);
        editor.Error = "partial input";
        provider.Completion.SetResult("the");
        await Assert.ThrowsAsync<SessionError>(() => run);
        Assert.AreEqual(1, editor.Pastes);
    }
}
