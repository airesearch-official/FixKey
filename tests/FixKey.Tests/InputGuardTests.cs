using System.Runtime.InteropServices;
using FixKey.Windows;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static FixKey.Windows.NativeMethods;

namespace FixKey.Tests;

[TestClass]
public class InputGuardTests
{
    [TestMethod]
    public void ReleaseChecksBothWindowsKeysAndChordButNeverMouseButtons()
    {
        foreach (int shortcut in new[] { 0x51, 0x46, 0x4B })
        foreach (int vk in new[] { 0x10, 0x11, 0x12, shortcut, 0x5B, 0x5C })
            Assert.IsTrue(InputService.Held(key => key == vk, shortcut));
        Assert.IsFalse(InputService.Held(key => key is 1 or 2, 0x51));
        Assert.IsFalse(InputService.Held(_ => false, 0x46));
    }

    [TestMethod]
    public void OnlyMouseButtonDownInterrupts()
    {
        foreach (ushort flags in new ushort[] { 0, 2, 8, 32, 0x400, 0x800 })
            Assert.IsNull(InputService.Interruption(new RawPacket { Device = 1, MouseButtons = flags }, true));
        foreach (ushort flags in new ushort[] { 1, 4, 16, 64, 256 })
        {
            var click = new RawPacket { Device = 1, MouseButtons = flags };
            Assert.AreEqual("mouse input (phase=transform, kind=buttondown)", InputService.Interruption(click, true));
            Assert.IsNull(InputService.Interruption(click, false));
            Assert.IsNull(InputService.Interruption(click with { Device = 0 }, true));
        }
    }

    [TestMethod]
    public void RequirePhysicalKeyDownDuringTransform()
    {
        var down = new RawPacket { Type = 1, Device = 1, KeyMessage = 0x100 };
        const string reason = "keyboard input (phase=transform, kind=keydown)";
        Assert.AreEqual(reason, InputService.Interruption(down, true));
        Assert.AreEqual(reason, InputService.Interruption(down with { KeyMessage = 0x104 }, true));
        Assert.IsNull(InputService.Interruption(down, false));
        Assert.IsNull(InputService.Interruption(down with { Device = 0 }, true));
        Assert.IsNull(InputService.Interruption(down with { KeyFlags = 1 }, true));
        Assert.IsNull(InputService.Interruption(down with { KeyMessage = 0x101 }, true));
        Assert.IsNull(InputService.Interruption(down with { KeyMessage = 0x105 }, true));
    }

    [TestMethod]
    public void IgnoreMenuAndChildNoiseButAbortActualFocusChanges()
    {
        var target = new TargetWindow(1, 2, 3, 4);
        Assert.IsNull(HotkeyService.FocusLoss(0x8005, 8, 1, null, _ => true));
        Assert.IsNull(HotkeyService.FocusLoss(0x8005, 8, 1, target, _ => false));
        Assert.IsNull(HotkeyService.FocusLoss(3, 1, 1, target, _ => true));
        Assert.IsNotNull(HotkeyService.FocusLoss(0x8005, 4, 1, target, _ => true));
        Assert.IsNotNull(HotkeyService.FocusLoss(3, 9, 1, null, _ => false));
    }

    [TestMethod]
    public void ColdOrUnavailableAutomationDoesNotInventASelectionChange()
    {
        var unknown = new TargetWindow.Metadata(null, null, null);
        var browser = new TargetWindow.Metadata(null, "input", "teh");
        Assert.IsTrue(unknown.StillMatches(browser, "teh"));
        Assert.IsTrue(browser.StillMatches(unknown, "teh"));
        Assert.IsFalse(browser.StillMatches(browser with { Element = "other" }, "teh"));
        Assert.IsFalse(browser.StillMatches(browser with { Text = "something else" }, "teh"));
    }

    [TestMethod]
    public void RawInputLayoutMatchesWindowsX64()
    {
        Assert.AreEqual(16, Marshal.SizeOf<RawDevice>());
        Assert.AreEqual(48, Marshal.SizeOf<RawPacket>());
        Assert.AreEqual(8, Marshal.OffsetOf<RawPacket>(nameof(RawPacket.Device)).ToInt32());
        Assert.AreEqual(32, Marshal.OffsetOf<RawPacket>(nameof(RawPacket.KeyMessage)).ToInt32());
        Assert.AreEqual(28, Marshal.OffsetOf<RawPacket>(nameof(RawPacket.MouseButtons)).ToInt32());
    }
}
