// Copyright (c) Snap Hutao AGY. All rights reserved.
// Licensed under the MIT license.

using Snap.Hutao.Remastered.UI.Xaml.Control.Theme.Material3;

namespace Snap.Hutao.Remastered.Test.RuntimeBehavior;

[TestClass]
public sealed class Material3ColorEngineTest
{
    [TestMethod]
    public void AllPresetsMeetWcagContrastInLightAndDarkModes()
    {
        foreach (M3ColorSeedPreset preset in Enum.GetValues<M3ColorSeedPreset>())
        {
            foreach (bool isDark in new[] { false, true })
            {
                M3ColorScheme scheme = M3HctColorEngine.CreateScheme(preset, isDark);

                AssertContrastAtLeast(scheme.OnPrimary, scheme.Primary, 4.5, $"{preset} dark={isDark} OnPrimary/Primary");
                AssertContrastAtLeast(scheme.OnPrimaryContainer, scheme.PrimaryContainer, 4.5, $"{preset} dark={isDark} OnPrimaryContainer/PrimaryContainer");
                AssertContrastAtLeast(scheme.OnSecondaryContainer, scheme.SecondaryContainer, 4.5, $"{preset} dark={isDark} OnSecondaryContainer/SecondaryContainer");
                AssertContrastAtLeast(scheme.OnTertiaryContainer, scheme.TertiaryContainer, 4.5, $"{preset} dark={isDark} OnTertiaryContainer/TertiaryContainer");
                AssertContrastAtLeast(scheme.OnError, scheme.Error, 4.5, $"{preset} dark={isDark} OnError/Error");
                AssertContrastAtLeast(scheme.OnErrorContainer, scheme.ErrorContainer, 4.5, $"{preset} dark={isDark} OnErrorContainer/ErrorContainer");
                AssertContrastAtLeast(scheme.OnSurface, scheme.Surface, 4.5, $"{preset} dark={isDark} OnSurface/Surface");
                AssertContrastAtLeast(scheme.OnSurfaceVariant, scheme.SurfaceContainer, 4.5, $"{preset} dark={isDark} OnSurfaceVariant/SurfaceContainer");
                AssertContrastAtLeast(scheme.InverseOnSurface, scheme.InverseSurface, 4.5, $"{preset} dark={isDark} InverseOnSurface/InverseSurface");
            }
        }
    }

    [TestMethod]
    public void SurfaceContainerHierarchyIsMonotonic()
    {
        M3ColorScheme light = M3HctColorEngine.CreateScheme(M3ColorSeedPreset.HutaoCrimson, isDark: false);
        double[] lightLum =
        [
            M3HctColorEngine.ComputeRelativeLuminance(light.SurfaceContainerLowest),
            M3HctColorEngine.ComputeRelativeLuminance(light.SurfaceContainerLow),
            M3HctColorEngine.ComputeRelativeLuminance(light.SurfaceContainer),
            M3HctColorEngine.ComputeRelativeLuminance(light.SurfaceContainerHigh),
            M3HctColorEngine.ComputeRelativeLuminance(light.SurfaceContainerHighest),
        ];

        for (int i = 1; i < lightLum.Length; i++)
        {
            Assert.IsTrue(lightLum[i] < lightLum[i - 1], $"Light SurfaceContainer[{i}] luminance {lightLum[i]:F4} should be < {lightLum[i - 1]:F4}");
        }

        M3ColorScheme dark = M3HctColorEngine.CreateScheme(M3ColorSeedPreset.HutaoCrimson, isDark: true);
        double[] darkLum =
        [
            M3HctColorEngine.ComputeRelativeLuminance(dark.SurfaceContainerLowest),
            M3HctColorEngine.ComputeRelativeLuminance(dark.SurfaceContainerLow),
            M3HctColorEngine.ComputeRelativeLuminance(dark.SurfaceContainer),
            M3HctColorEngine.ComputeRelativeLuminance(dark.SurfaceContainerHigh),
            M3HctColorEngine.ComputeRelativeLuminance(dark.SurfaceContainerHighest),
        ];

        for (int i = 1; i < darkLum.Length; i++)
        {
            Assert.IsTrue(darkLum[i] > darkLum[i - 1], $"Dark SurfaceContainer[{i}] luminance {darkLum[i]:F4} should be > {darkLum[i - 1]:F4}");
        }
    }

    [TestMethod]
    public void WallpaperBlendAppliesBalancedLayeringAndHairlineBorder()
    {
        M3ColorScheme blended = M3HctColorEngine.CreateScheme(M3ColorSeedPreset.Hydro, isDark: true, wallpaperBlend: true);

        Assert.IsTrue(blended.Surface.A < blended.SurfaceContainerLow.A);
        Assert.IsTrue(blended.SurfaceContainerLow.A < blended.SurfaceContainer.A);
        Assert.IsTrue(blended.SurfaceContainer.A < blended.SurfaceContainerHigh.A);
        Assert.IsTrue(blended.SurfaceContainerHigh.A < blended.SurfaceContainerHighest.A);
        Assert.IsTrue(blended.WallpaperScrim.A > 0);
        Assert.IsTrue(blended.CardBorder.A > 0);
        Assert.AreEqual(0xFF, blended.Primary.A);
        Assert.AreEqual(0xFF, blended.OnSurface.A);
    }

    [TestMethod]
    public void CompositedCardsStayReadableOverExtremeWallpapers()
    {
        M3Argb[] extremeImages =
        [
            M3Argb.FromRgb(0xFF, 0xFF, 0xFF), // pure white image
            M3Argb.FromRgb(0x00, 0x00, 0x00), // pure black image
        ];

        foreach (M3ColorSeedPreset preset in Enum.GetValues<M3ColorSeedPreset>())
        {
            foreach (bool isDark in new[] { false, true })
            {
                M3ColorScheme scheme = M3HctColorEngine.CreateScheme(
                    preset,
                    isDark,
                    wallpaperBlend: true,
                    cardOpacity: M3HctColorEngine.DefaultWallpaperCardOpacity);

                M3Argb baseCanvas = isDark ? M3Argb.FromRgb(0x18, 0x18, 0x18) : M3Argb.FromRgb(0xF5, 0xF5, 0xF5);
                foreach (M3Argb image in extremeImages)
                {
                    double imgLum = M3HctColorEngine.ComputeRelativeLuminance(image);
                    double imgAlpha = M3HctColorEngine.ComputeBalancedWallpaperOpacity(imgLum, isDark);
                    M3Argb afterImage = M3HctColorEngine.CompositeOver(image.WithAlpha((byte)Math.Round(imgAlpha * 255.0)), baseCanvas);
                    M3Argb afterScrim = M3HctColorEngine.CompositeOver(scheme.WallpaperScrim, afterImage);
                    M3Argb afterSurface = M3HctColorEngine.CompositeOver(scheme.Surface, afterScrim);
                    M3Argb cardBg = M3HctColorEngine.CompositeOver(scheme.SurfaceContainer, afterSurface);

                    AssertContrastAtLeast(scheme.OnSurface, cardBg, 4.5, $"{preset} dark={isDark} img={image.ToHex()} OnSurface/cardBg");
                }
            }
        }
    }

    [TestMethod]
    public void BalancedWallpaperOpacityNeverVanishesOrOverpowers()
    {
        Assert.AreEqual(0.80, M3HctColorEngine.ComputeBalancedWallpaperOpacity(0.0, isDark: true), 0.001);
        Assert.AreEqual(0.46, M3HctColorEngine.ComputeBalancedWallpaperOpacity(1.0, isDark: true), 0.001);
        Assert.AreEqual(0.46, M3HctColorEngine.ComputeBalancedWallpaperOpacity(0.0, isDark: false), 0.001);
        Assert.AreEqual(0.80, M3HctColorEngine.ComputeBalancedWallpaperOpacity(1.0, isDark: false), 0.001);
    }

    [TestMethod]
    public void SystemAndWallpaperDynamicPresetsUseProvidedColors()
    {
        M3Argb customAccent = M3Argb.FromRgb(0x22, 0xAA, 0xCC);
        Assert.AreEqual(customAccent, M3HctColorEngine.GetPresetSeedColor(M3ColorSeedPreset.SystemAccent, systemAccent: customAccent));
        Assert.AreEqual(M3Argb.FromUInt32(M3HctColorEngine.DefaultSeedArgb), M3HctColorEngine.GetPresetSeedColor(M3ColorSeedPreset.SystemAccent, systemAccent: null));

        M3Argb wpAccent = M3Argb.FromRgb(0x44, 0x99, 0xEE);
        Assert.AreEqual(wpAccent, M3HctColorEngine.GetPresetSeedColor(M3ColorSeedPreset.WallpaperDynamic, wallpaperAccent: wpAccent));
        Assert.AreEqual(M3Argb.FromUInt32(M3HctColorEngine.DefaultSeedArgb), M3HctColorEngine.GetPresetSeedColor(M3ColorSeedPreset.WallpaperDynamic, wallpaperAccent: null));
    }

    private static void AssertContrastAtLeast(M3Argb fg, M3Argb bg, double minimumRatio, string label)
    {
        double ratio = M3HctColorEngine.ComputeContrastRatio(fg, bg);
        Assert.IsTrue(ratio >= minimumRatio, $"{label}: contrast {ratio:F2}:1 ({fg.ToHex()} on {bg.ToHex()}) < {minimumRatio:F2}:1");
    }
}
