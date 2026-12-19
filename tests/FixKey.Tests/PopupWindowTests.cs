using System.Runtime.InteropServices;
using FixKey.Core;
using FixKey.Views;
using FixKey.Windows;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace FixKey.Tests;

[TestClass]
public class PopupWindowTests
{
    // Exercise WPF without taking foreground focus, changing the clipboard or injecting input.
    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint SendMessage(nint hwnd, int message, nint wParam, nint lParam);

    private static void Press(ActionMenu menu, int vk)
    {
        MenuCommand held = MenuCommand.None;
        foreach (bool down in new[] { true, false })
        {
            var (consume, action) = MenuInputScope.RouteKey(ref held, MenuInputScope.Map(vk), down);
            Assert.IsTrue(consume);
            if (action != MenuCommand.None) menu.Navigate(action);
        }
    }

    [STATestMethod]
    public void MenuRejectsMouseActivationAndKeepsClicks()
    {
        var menu = new ActionMenu(default);
        try
        {
            menu.Place();
            Assert.IsFalse(menu.ShowActivated);
            Assert.IsFalse(menu.Focusable);
            Assert.IsTrue(menu.Topmost);
            int styles = NativeMethods.GetWindowLong(menu.Handle, -20);
            Assert.AreEqual(ActionMenu.MenuStyles, styles & ActionMenu.MenuStyles);
            Assert.AreEqual(0, styles & 0x20); // Must remain clickable, unlike the status pill.
            Assert.AreEqual((nint)3, SendMessage(menu.Handle, 0x21, menu.Handle, 0x02010001));
            Assert.AreNotEqual(menu.Handle, NativeMethods.GetForegroundWindow());
        }
        finally { menu.Close(); }
    }

    [TestMethod]
    public void TypingPassesThroughAndDismissesWhileMenuKeysAreConsumed()
    {
        MenuCommand held = MenuCommand.None;
        var other = MenuInputScope.Map(0x41);
        Assert.AreEqual((false, MenuCommand.Cancel), MenuInputScope.RouteKey(ref held, other, true));
        Assert.AreEqual((false, MenuCommand.None), MenuInputScope.RouteKey(ref held, other, false));
        foreach (var key in new[] { 0x31, 0x37, 0x61, 0x67, 0x0D })
        {
            var command = MenuInputScope.Map(key);
            Assert.AreEqual((true, MenuCommand.None), MenuInputScope.RouteKey(ref held, command, true));
            Assert.AreEqual((true, MenuCommand.None), MenuInputScope.RouteKey(ref held, command, true));
            Assert.AreEqual((true, command), MenuInputScope.RouteKey(ref held, command, false));
        }
    }

    [STATestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void EscapeAndOutsideClickCancel(bool escape)
    {
        var menu = new ActionMenu(default);
        try
        {
            menu.Place();
            if (escape) Press(menu, 0x1B);
            else
            {
                Assert.IsTrue(NativeMethods.GetWindowRect(menu.Handle, out var rect));
                Assert.IsFalse(MenuInputScope.Outside(rect, rect.Left + 20, rect.Top + 20));
                if (MenuInputScope.Outside(rect, rect.Right, rect.Top)) menu.Navigate(MenuCommand.Cancel);
            }
            Assert.IsTrue(menu.Result.IsCompletedSuccessfully);
            Assert.IsNull(menu.Result.GetAwaiter().GetResult());
        }
        finally { menu.Close(); }
    }

    [STATestMethod]
    public void MenuNumberAndArrowKeysChooseSecondCustomPreset()
    {
        var menu = new ActionMenu(default);
        try
        {
            menu.Place();
            Press(menu, 0x35);
            Assert.IsFalse(menu.Result.IsCompleted);
            Press(menu, 0x28);
            Press(menu, 0x0D);
            Assert.IsTrue(menu.Result.IsCompletedSuccessfully);
            var action = menu.Result.GetAwaiter().GetResult();
            Assert.AreEqual(RewriteAction.Custom, action!.Action);
            StringAssert.Contains(action.Instruction!, "bullet points");
        }
        finally { menu.Close(); }
    }

    [STATestMethod]
    public void StatusWindowCannotActivateOrReceivePointerInput()
    {
        using var pill = new StatusPill(new(RewriteAction.Grammar));
        Assert.IsFalse(pill.ShowActivated);
        Assert.IsFalse(pill.Focusable);
        Assert.IsFalse(pill.IsHitTestVisible);
        Assert.IsTrue(pill.Topmost);
        Assert.IsFalse(pill.ShowInTaskbar);
    }
}
