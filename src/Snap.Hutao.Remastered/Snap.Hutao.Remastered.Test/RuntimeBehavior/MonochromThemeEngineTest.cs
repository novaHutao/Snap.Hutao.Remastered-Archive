// Copyright (c) Snap Hutao Remastered-Archive. All rights reserved.
// Licensed under the MIT license.

using Snap.Hutao.Remastered.UI.Xaml.Control.Theme.Monochrom;

namespace Snap.Hutao.Remastered.Test.RuntimeBehavior;

[TestClass]
public sealed class MonochromThemeEngineTest
{
    [TestMethod]
    public void DefaultDarkMatteLeatherMatchesSpecificationTokens()
    {
        MonoColorScheme scheme = MonoColorEngine.CreateScheme(MonoFinishPreset.MatteLeather, isDark: true);

        Assert.AreEqual("#FF0B0B0B", scheme.Leather.ToHex());
        Assert.AreEqual("#FF1A1A1A", scheme.PaintHi.ToHex());
        Assert.AreEqual("#FF101010", scheme.Paint.ToHex());
        Assert.AreEqual("#FF3A3A38", scheme.Chamfer.ToHex());
        Assert.AreEqual("#FF000000", scheme.Seam.ToHex());
        Assert.AreEqual("#FF262626", scheme.Rule.ToHex());
        Assert.AreEqual("#FFECEBE6", scheme.Engrave.ToHex());
        Assert.AreEqual("#FF9A9A94", scheme.Engrave2.ToHex());
        Assert.AreEqual("#FF5E5E59", scheme.Engrave3.ToHex());
        Assert.AreEqual("#FFEDEDEA", scheme.ChromeHi.ToHex());
        Assert.AreEqual("#FF7E7E7A", scheme.ChromeLo.ToHex());
        Assert.AreEqual("#FF3B2C6B", scheme.CoatingStart.ToHex());
        Assert.AreEqual("#FF1D4A3E", scheme.CoatingEnd.ToHex());
        Assert.AreEqual("#FFE3061A", scheme.RedDot.ToHex());
    }

    [TestMethod]
    public void AllFinishesMeetWcagAaContrastInDarkAndSilverLightModes()
    {
        foreach (MonoFinishPreset finish in Enum.GetValues<MonoFinishPreset>())
        {
            foreach (bool isDark in new[] { true, false })
            {
                MonoColorScheme scheme = MonoColorEngine.CreateScheme(finish, isDark);

                AssertContrastAtLeast(scheme.Engrave, scheme.Leather, 4.5, $"{finish} dark={isDark} Engrave/Leather");
                AssertContrastAtLeast(scheme.Engrave, scheme.Paint, 4.5, $"{finish} dark={isDark} Engrave/Paint");
                AssertContrastAtLeast(scheme.Engrave, scheme.PaintDeep, 4.5, $"{finish} dark={isDark} Engrave/PaintDeep");
                AssertContrastAtLeast(scheme.Engrave, scheme.PaintRaised, 4.5, $"{finish} dark={isDark} Engrave/PaintRaised");
                AssertContrastAtLeast(scheme.Engrave, scheme.PaintPopup, 4.5, $"{finish} dark={isDark} Engrave/PaintPopup");
                AssertContrastAtLeast(scheme.Engrave2, scheme.PaintDeep, 4.5, $"{finish} dark={isDark} Engrave2/PaintDeep");
                AssertContrastAtLeast(scheme.Engrave, scheme.ErrorSurface, 4.5, $"{finish} dark={isDark} Engrave/ErrorSurface");
                AssertContrastAtLeast(scheme.Engrave, scheme.WarningSurface, 4.5, $"{finish} dark={isDark} Engrave/WarningSurface");
                AssertContrastAtLeast(scheme.Engrave, scheme.SuccessSurface, 4.5, $"{finish} dark={isDark} Engrave/SuccessSurface");
                AssertContrastAtLeast(scheme.OnInverse, scheme.Engrave, 4.5, $"{finish} dark={isDark} OnInverse/Engrave");
            }
        }
    }

    [TestMethod]
    public void TopPlateAndLeatherBodyMaintainVisualSeparation()
    {
        foreach (MonoFinishPreset finish in Enum.GetValues<MonoFinishPreset>())
        {
            MonoColorScheme dark = MonoColorEngine.CreateScheme(finish, isDark: true);
            double paintHiLum = MonoColorEngine.ComputeRelativeLuminance(dark.PaintHi);
            double paintLum = MonoColorEngine.ComputeRelativeLuminance(dark.Paint);
            double leatherLum = MonoColorEngine.ComputeRelativeLuminance(dark.Leather);

            Assert.IsTrue(paintHiLum > paintLum, $"{finish}: dark PaintHi should sheen brighter than Paint");
            Assert.IsTrue(paintLum > leatherLum, $"{finish}: dark Paint should separate visually above Leather");

            MonoColorScheme light = MonoColorEngine.CreateScheme(finish, isDark: false);
            double lightPaintHiLum = MonoColorEngine.ComputeRelativeLuminance(light.PaintHi);
            double lightPaintLum = MonoColorEngine.ComputeRelativeLuminance(light.Paint);
            double lightLeatherLum = MonoColorEngine.ComputeRelativeLuminance(light.Leather);

            Assert.IsTrue(lightPaintHiLum > lightPaintLum, $"{finish}: silver PaintHi should sheen brighter than Paint");
            Assert.IsTrue(lightLeatherLum > lightPaintLum, $"{finish}: silver light body should contrast cleanly with top plate");
        }
    }

    [TestMethod]
    public void CompositedPanelsStayReadableOverExtremeWallpapers()
    {
        MonoArgb[] extremeImages =
        [
            MonoArgb.FromRgb(0xFF, 0xFF, 0xFF),
            MonoArgb.FromRgb(0x00, 0x00, 0x00),
        ];

        foreach (MonoFinishPreset finish in Enum.GetValues<MonoFinishPreset>())
        {
            foreach (bool isDark in new[] { true, false })
            {
                MonoColorScheme scheme = MonoColorEngine.CreateScheme(
                    finish,
                    isDark,
                    wallpaperBlend: true,
                    cardOpacity: MonoColorEngine.DefaultWallpaperCardOpacity);

                Assert.IsTrue(scheme.WallpaperScrim.A > 0);
                Assert.AreEqual(0xFF, scheme.Engrave.A);

                MonoArgb baseCanvas = isDark ? MonoArgb.FromRgb(0x0B, 0x0B, 0x0B) : MonoArgb.FromRgb(0xF2, 0xF1, 0xEC);
                foreach (MonoArgb image in extremeImages)
                {
                    double imgLum = MonoColorEngine.ComputeRelativeLuminance(image);
                    double imgAlpha = MonoColorEngine.ComputeBalancedWallpaperOpacity(imgLum, isDark);
                    MonoArgb afterImage = MonoColorEngine.CompositeOver(image.WithAlpha((byte)Math.Round(imgAlpha * 255.0)), baseCanvas);
                    MonoArgb afterScrim = MonoColorEngine.CompositeOver(scheme.WallpaperScrim, afterImage);
                    MonoArgb afterBody = MonoColorEngine.CompositeOver(scheme.Leather, afterScrim);
                    MonoArgb panelBg = MonoColorEngine.CompositeOver(scheme.PaintDeep, afterBody);

                    AssertContrastAtLeast(scheme.Engrave, panelBg, 4.5, $"{finish} dark={isDark} img={image.ToHex()} Engrave/panelBg");
                }
            }
        }
    }

    [TestMethod]
    public void BalancedWallpaperOpacityStaysWithinRestrainedDarkroomBounds()
    {
        Assert.AreEqual(0.66, MonoColorEngine.ComputeBalancedWallpaperOpacity(0.0, isDark: true), 0.001);
        Assert.AreEqual(0.36, MonoColorEngine.ComputeBalancedWallpaperOpacity(1.0, isDark: true), 0.001);
        Assert.AreEqual(0.36, MonoColorEngine.ComputeBalancedWallpaperOpacity(0.0, isDark: false), 0.001);
        Assert.AreEqual(0.66, MonoColorEngine.ComputeBalancedWallpaperOpacity(1.0, isDark: false), 0.001);
    }

    private static void AssertContrastAtLeast(MonoArgb fg, MonoArgb bg, double minimumRatio, string label)
    {
        double ratio = MonoColorEngine.ComputeContrastRatio(fg, bg);
        Assert.IsTrue(ratio >= minimumRatio, $"{label}: contrast {ratio:F2}:1 ({fg.ToHex()} on {bg.ToHex()}) < {minimumRatio:F2}:1");
    }
}
