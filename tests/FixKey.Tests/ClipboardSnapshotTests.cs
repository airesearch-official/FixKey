using System.Text;
using FixKey.Core;
using FixKey.Windows;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static FixKey.Windows.NativeMethods;

namespace FixKey.Tests;

[TestClass]
public class ClipboardSnapshotTests
{
    [TestMethod]
    public void IndependentNativeUnicodeCopy()
    {
        const string text = "Before 🦊\r\n中文";
        nint original = ClipboardSnapshot.Allocate(Encoding.Unicode.GetBytes(text + '\0'));
        nint copy = OleDuplicateData(original, 13, 2);
        GlobalFree(original);
        try { Assert.AreEqual(text, ClipboardSnapshot.ReadText(copy)); }
        finally { GlobalFree(copy); }
    }

    [TestMethod]
    public void BudgetIsAggregateAndOverflowSafe()
    {
        ClipboardSnapshot.CheckBudget(1, ClipboardSnapshot.Budget - 1);
        Assert.Throws<SessionError>(() => ClipboardSnapshot.CheckBudget(1, ClipboardSnapshot.Budget));
        Assert.Throws<SessionError>(() => ClipboardSnapshot.CheckBudget(1, ulong.MaxValue));
    }

    [TestMethod]
    public void SkipForeignClipboard()
    {
        Assert.IsTrue(SelectionService.CanRestore(5, 5, 12, 12));
        Assert.IsFalse(SelectionService.CanRestore(5, 6, 12, 12));
        Assert.IsFalse(SelectionService.CanRestore(5, 5, 13, 12));
    }

    [TestMethod]
    public void GuardFallback()
    {
        Assert.IsFalse(SelectionService.Accept(null, "old", false));
        Assert.IsFalse(SelectionService.Accept(" ", "old", true));
        Assert.IsFalse(SelectionService.Accept("old", "old", false));
        Assert.IsTrue(SelectionService.Accept("new", "old", false));
        Assert.IsTrue(SelectionService.Accept("old", "old", true));
        Assert.Throws<SessionError>(() => TargetWindow.Validate(true, false));
        Assert.Throws<SessionError>(() => TargetWindow.Validate(false, true));
    }

    [TestMethod]
    public void SelectionEvidenceMustSurviveTransform()
    {
        var unknown = new TargetWindow.Metadata(null, null, null);
        var known = new TargetWindow.Metadata((0, 3), "field", "teh");
        Assert.IsTrue(unknown.StillMatches(unknown, "teh"));
        Assert.IsTrue(unknown.StillMatches(known, "teh"));
        Assert.IsFalse(known.StillMatches(unknown, "teh"));
        Assert.IsFalse(known.StillMatches(known with { Range = (4, 7) }, "teh"));
        Assert.IsFalse(known.StillMatches(known with { Element = "other" }, "teh"));
        Assert.IsFalse(unknown.StillMatches(known, "different"));
    }

    [TestMethod]
    public void CheckNativeLayouts()
    {
        Assert.AreEqual(72, System.Runtime.InteropServices.Marshal.SizeOf<GuiInfo>());
        Assert.AreEqual(40, System.Runtime.InteropServices.Marshal.SizeOf<Input>());
        Assert.AreEqual(32, System.Runtime.InteropServices.Marshal.SizeOf<BitmapInfo>());
    }
}
