using FixKey.Core;
using FixKey.ViewModels;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace FixKey.Tests;

[TestClass]
public class PopupFlowTests
{
    private sealed class Scenario : ISelectionService, IRewriteUi, IAiProvider, IDisposable
    {
        public readonly List<string> Events = [];
        public ActionChoice? Choice = new(RewriteAction.Professional);
        public ActionChoice? Seen;
        public Exception? Failure;
        public Action? DuringTransform;
        public TransformWatch Watch { get; }
        public Scenario() => Watch = new(() => Events.Add("armed"), () => Events.Add("disarmed"));
        public Task<string> CaptureAsync(CancellationToken token)
        {
            Events.Add("copy");
            return Task.FromResult("teh");
        }
        public Task<ActionChoice?> ChooseAsync(CancellationToken token)
        {
            Events.Add("menu");
            return Task.FromResult(Choice);
        }
        public IDisposable ShowStatus(ActionChoice choice)
        {
            Events.Add("pill");
            return this;
        }
        public Task<string> RewriteAsync(string text, CancellationToken token,
            RewriteAction action = RewriteAction.Grammar, string? instruction = null)
        {
            Events.Add("rewrite");
            Seen = new(action, instruction);
            DuringTransform?.Invoke();
            token.ThrowIfCancellationRequested();
            if (Failure != null) throw Failure;
            return Task.FromResult("the");
        }
        public Task PasteAsync(string replacement, CancellationToken token)
        {
            Watch.Disarm();
            Events.Add("paste");
            return Task.CompletedTask;
        }
        public void Dispose() => Events.Add("closed");
        public Task Run(bool instant = false, CancellationToken token = default) =>
            new RewriteCoordinator(this).RunAsync(this, token, this, instant);
    }

    [TestMethod]
    public async Task InstantSkipsMenuAndUsesGrammar()
    {
        var s = new Scenario();
        await s.Run(instant: true);
        Assert.AreEqual(new ActionChoice(RewriteAction.Grammar), s.Seen);
        CollectionAssert.AreEqual(new[] { "copy", "pill", "armed", "rewrite", "disarmed", "paste", "closed" }, s.Events);
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    [DataRow(4)]
    [DataRow(6)]
    [DataRow(7)]
    public async Task ChoiceReachesProviderWithoutFocusHandoff(int number)
    {
        var menu = new ActionMenuViewModel();
        if (number > 5) Assert.IsNull(menu.Choose(4));
        var s = new Scenario { Choice = menu.Choose(number - 1) };
        await s.Run();
        Assert.AreEqual((RewriteAction)Math.Min(number, 5), s.Seen!.Action);
        Assert.AreEqual(s.Choice, s.Seen);
        if (number > 5) Assert.IsFalse(string.IsNullOrWhiteSpace(s.Seen.Instruction));
        CollectionAssert.AreEqual(new[] { "copy", "menu", "pill", "armed", "rewrite", "disarmed", "paste", "closed" }, s.Events);
    }

    [TestMethod]
    public void ArrowNavigationWrapsAndCustomPresetsExpandInline()
    {
        var menu = new ActionMenuViewModel();
        menu.Move(-1);
        Assert.AreEqual(4, menu.Index);
        Assert.IsNull(menu.Choose(menu.Index));
        Assert.AreEqual(7, menu.Count);
        Assert.AreEqual(5, menu.Index);
        menu.Move(1);
        Assert.AreEqual(7, menu.Items.Single(row => row.Selected).Number);
        menu.Move(1);
        Assert.AreEqual(0, menu.Index);
        menu.Choose(4);
        Assert.AreEqual(5, menu.Count);
    }

    [TestMethod]
    public async Task DismissedMenuNeverCallsProvider()
    {
        var s = new Scenario { Choice = null };
        await s.Run();
        CollectionAssert.AreEqual(new[] { "copy", "menu" }, s.Events);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task FailedOrTimedOutTransformClosesPill(bool timeout)
    {
        var s = new Scenario { Failure = new AiException(timeout ? AiError.Timeout : AiError.Server) };
        await Assert.ThrowsAsync<AiException>(() => s.Run());
        Assert.IsFalse(s.Events.Contains("paste"));
        Assert.AreEqual("closed", s.Events.Last());
        Assert.IsFalse(s.Watch.Armed);
    }

    [TestMethod]
    public async Task CancellationDuringTransformClosesPill()
    {
        using var stop = new CancellationTokenSource();
        var s = new Scenario { DuringTransform = stop.Cancel };
        await Assert.ThrowsAsync<OperationCanceledException>(() => s.Run(true, stop.Token));
        Assert.IsFalse(s.Events.Contains("paste"));
        Assert.AreEqual("closed", s.Events.Last());
        Assert.IsFalse(s.Watch.Armed);
    }
}
