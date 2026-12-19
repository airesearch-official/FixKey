using System.Drawing;
using FixKey.Windows;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace FixKey.Tests;

[TestClass]
public class PopupPlacementTests
{
    [TestMethod]
    [DataRow(96, 338, 302)]
    [DataRow(144, 507, 453)]
    [DataRow(192, 676, 604)]
    public void AnchorIsPhysicalAndOnlyDimensionsScale(int dpi, int w, int h)
    {
        var area = new Rectangle(-2560, -480, 2560, 1400);
        Rectangle popup = PopupPlacement.Calculate(new Point(-1600, 0), area, 338, 302, (uint)dpi);
        Assert.AreEqual(new Size(w, h), popup.Size);
        Assert.AreEqual(-1600 - (14 * dpi / 96), popup.Left);
        Assert.AreEqual((int)Math.Ceiling(5d * dpi / 96), popup.Top);
    }

    [TestMethod]
    [DataRow(-1920, -1080)]
    [DataRow(-1, -1080)]
    [DataRow(-1920, -1)]
    [DataRow(-1, -1)]
    public void NegativeOriginTaskbarsAndCorners(int x, int y)
    {
        var area = Rectangle.FromLTRB(-1880, -1040, -40, -48);
        foreach (var dpi in new uint[] { 96, 144, 192 })
        foreach (var size in new[] { new Size(338, 302), new Size(338, 386), new Size(150, 54) })
        {
            var popup = PopupPlacement.Calculate(new Point(x, y), area, size.Width, size.Height, dpi);
            Assert.IsTrue(area.Contains(popup));
            if (y == -1) Assert.IsTrue(popup.Bottom < y);
        }
    }

    [TestMethod]
    public void TinyWorkAreaClampsOversizePopup()
    {
        var area = new Rectangle(1920, 50, 540, 340);
        Assert.AreEqual(area, PopupPlacement.Calculate(new Point(2110, 210), area, 338, 386, 192));
    }
}
