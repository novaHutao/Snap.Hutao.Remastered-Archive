// Copyright (c) Snap Hutao Remastered-Archive. All rights reserved.
// Licensed under the MIT license.

using System;

namespace Snap.Hutao.Remastered.UI.Xaml.Control.Theme.Monochrom;

/// <summary>
/// Immutable ARGB color value used by the pure-BCL Monochrom Precision Instrument theme engine.
/// </summary>
public readonly record struct MonoArgb(byte A, byte R, byte G, byte B)
{
    public MonoArgb WithAlpha(byte alpha) => new(alpha, R, G, B);

    public uint ToUInt32() => ((uint)A << 24) | ((uint)R << 16) | ((uint)G << 8) | B;

    public static MonoArgb FromUInt32(uint argb)
        => new((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);

    public static MonoArgb FromRgb(byte r, byte g, byte b) => new(0xFF, r, g, b);

    public string ToHex() => $"#{A:X2}{R:X2}{G:X2}{B:X2}";
}

/// <summary>
/// Complete Monochrom Precision Instrument color palette for a single appearance (Dark Matte Leather or Silver-Chrome Light).
/// </summary>
public sealed record MonoColorScheme(
    bool IsDark,
    MonoFinishPreset Finish,
    MonoArgb Leather,
    MonoArgb PaintHi,
    MonoArgb Paint,
    MonoArgb PaintDeep,
    MonoArgb PaintRaised,
    MonoArgb PaintPopup,
    MonoArgb Chamfer,
    MonoArgb Seam,
    MonoArgb Rule,
    MonoArgb Engrave,
    MonoArgb Engrave2,
    MonoArgb Engrave3,
    MonoArgb ChromeHi,
    MonoArgb ChromeLo,
    MonoArgb CoatingStart,
    MonoArgb CoatingEnd,
    MonoArgb RedDot,
    MonoArgb OnInverse,
    MonoArgb SelectedSurface,
    MonoArgb HoverLayer,
    MonoArgb PressedLayer,
    MonoArgb WallpaperScrim,
    MonoArgb CardBorder,
    MonoArgb ErrorSurface,
    MonoArgb WarningSurface,
    MonoArgb SuccessSurface,
    MonoArgb InfoSurface);

/// <summary>
/// Pure-BCL palette and WCAG contrast engine implementing the Monochrom Precision Instrument design system.
/// Zero WinUI dependencies; fully Native AOT compatible and directly unit-testable.
/// </summary>
public static class MonoColorEngine
{
    // Exact specification tokens (Dark Monochrom default)
    public const uint DarkLeatherHex = 0xFF0B0B0B;
    public const uint DarkPaintHiHex = 0xFF1A1A1A;
    public const uint DarkPaintHex = 0xFF101010;
    public const uint DarkChamferHex = 0xFF3A3A38;
    public const uint DarkSeamHex = 0xFF000000;
    public const uint DarkRuleHex = 0xFF262626;
    public const uint DarkEngraveHex = 0xFFECEBE6;
    public const uint DarkEngrave2Hex = 0xFF9A9A94;
    public const uint DarkEngrave3Hex = 0xFF5E5E59;
    public const uint ChromeHiHex = 0xFFEDEDEA;
    public const uint ChromeLoHex = 0xFF7E7E7A;
    public const uint CoatingStartHex = 0xFF3B2C6B;
    public const uint CoatingEndHex = 0xFF1D4A3E;
    public const uint IdentityRedDotHex = 0xFFE3061A;

    public const double DefaultWallpaperCardOpacity = 0.82;
    public const double MinWallpaperCardOpacity = 0.60;
    public const double MaxWallpaperCardOpacity = 0.96;

    public static MonoColorScheme CreateScheme(
        MonoFinishPreset finish,
        bool isDark,
        bool wallpaperBlend = false,
        double cardOpacity = DefaultWallpaperCardOpacity)
    {
        MonoArgb transparent = new(0, 0, 0, 0);

        MonoColorScheme scheme = isDark
            ? CreateDarkScheme(finish, transparent)
            : CreateLightSilverScheme(finish, transparent);

        return wallpaperBlend ? ApplyWallpaperBlend(scheme, cardOpacity) : scheme;
    }

    private static MonoColorScheme CreateDarkScheme(MonoFinishPreset finish, MonoArgb transparent)
    {
        (MonoArgb leather, MonoArgb paintHi, MonoArgb paint, MonoArgb paintDeep, MonoArgb paintRaised, MonoArgb paintPopup, MonoArgb rule) = finish switch
        {
            MonoFinishPreset.GraphiteBody => (
                MonoArgb.FromUInt32(0xFF121211),
                MonoArgb.FromUInt32(0xFF21211F),
                MonoArgb.FromUInt32(0xFF161615),
                MonoArgb.FromUInt32(0xFF191918),
                MonoArgb.FromUInt32(0xFF222220),
                MonoArgb.FromUInt32(0xFF252523),
                MonoArgb.FromUInt32(0xFF2E2E2C)),
            MonoFinishPreset.CarbonNoir => (
                MonoArgb.FromUInt32(0xFF050505),
                MonoArgb.FromUInt32(0xFF161616),
                MonoArgb.FromUInt32(0xFF0C0C0C),
                MonoArgb.FromUInt32(0xFF0F0F0E),
                MonoArgb.FromUInt32(0xFF171716),
                MonoArgb.FromUInt32(0xFF1A1A19),
                MonoArgb.FromUInt32(0xFF232322)),
            _ => (
                MonoArgb.FromUInt32(DarkLeatherHex),
                MonoArgb.FromUInt32(DarkPaintHiHex),
                MonoArgb.FromUInt32(DarkPaintHex),
                MonoArgb.FromUInt32(0xFF141414),
                MonoArgb.FromUInt32(0xFF1C1C1B),
                MonoArgb.FromUInt32(0xFF1E1E1D),
                MonoArgb.FromUInt32(DarkRuleHex)),
        };

        MonoArgb engrave = MonoArgb.FromUInt32(DarkEngraveHex);

        return new MonoColorScheme(
            IsDark: true,
            Finish: finish,
            Leather: leather,
            PaintHi: paintHi,
            Paint: paint,
            PaintDeep: paintDeep,
            PaintRaised: paintRaised,
            PaintPopup: paintPopup,
            Chamfer: MonoArgb.FromUInt32(DarkChamferHex),
            Seam: MonoArgb.FromUInt32(DarkSeamHex),
            Rule: rule,
            Engrave: engrave,
            Engrave2: MonoArgb.FromUInt32(DarkEngrave2Hex),
            Engrave3: MonoArgb.FromUInt32(DarkEngrave3Hex),
            ChromeHi: MonoArgb.FromUInt32(ChromeHiHex),
            ChromeLo: MonoArgb.FromUInt32(ChromeLoHex),
            CoatingStart: MonoArgb.FromUInt32(CoatingStartHex),
            CoatingEnd: MonoArgb.FromUInt32(CoatingEndHex),
            RedDot: MonoArgb.FromUInt32(IdentityRedDotHex),
            OnInverse: leather,
            SelectedSurface: paintRaised,
            HoverLayer: engrave.WithAlpha(0x14),
            PressedLayer: engrave.WithAlpha(0x22),
            WallpaperScrim: transparent,
            CardBorder: rule,
            ErrorSurface: MonoArgb.FromUInt32(0xFF1B1212),
            WarningSurface: MonoArgb.FromUInt32(0xFF1A1811),
            SuccessSurface: MonoArgb.FromUInt32(0xFF111813),
            InfoSurface: paintDeep);
    }

    private static MonoColorScheme CreateLightSilverScheme(MonoFinishPreset finish, MonoArgb transparent)
    {
        (MonoArgb leather, MonoArgb paintHi, MonoArgb paint, MonoArgb paintDeep, MonoArgb paintRaised, MonoArgb paintPopup, MonoArgb rule) = finish switch
        {
            MonoFinishPreset.GraphiteBody => (
                MonoArgb.FromUInt32(0xFFECEAE3),
                MonoArgb.FromUInt32(0xFFE3E0D8),
                MonoArgb.FromUInt32(0xFFD6D3C9),
                MonoArgb.FromUInt32(0xFFF3F1EB),
                MonoArgb.FromUInt32(0xFFE4E1D9),
                MonoArgb.FromUInt32(0xFFF6F5F0),
                MonoArgb.FromUInt32(0xFFCBC7BD)),
            MonoFinishPreset.CarbonNoir => (
                MonoArgb.FromUInt32(0xFFF6F5F0),
                MonoArgb.FromUInt32(0xFFEDECE6),
                MonoArgb.FromUInt32(0xFFE1DFD7),
                MonoArgb.FromUInt32(0xFFFAF9F6),
                MonoArgb.FromUInt32(0xFFECEAE3),
                MonoArgb.FromUInt32(0xFFFFFFFF),
                MonoArgb.FromUInt32(0xFFD7D4CB)),
            _ => (
                MonoArgb.FromUInt32(0xFFF2F1EC),
                MonoArgb.FromUInt32(0xFFEAE8E1),
                MonoArgb.FromUInt32(0xFFDDDAD1),
                MonoArgb.FromUInt32(0xFFF7F6F2),
                MonoArgb.FromUInt32(0xFFEAE8E1),
                MonoArgb.FromUInt32(0xFFFAF9F6),
                MonoArgb.FromUInt32(0xFFD4D1C8)),
        };

        MonoArgb engrave = MonoArgb.FromUInt32(0xFF161614);

        return new MonoColorScheme(
            IsDark: false,
            Finish: finish,
            Leather: leather,
            PaintHi: paintHi,
            Paint: paint,
            PaintDeep: paintDeep,
            PaintRaised: paintRaised,
            PaintPopup: paintPopup,
            Chamfer: MonoArgb.FromUInt32(0xFFFFFFFF),
            Seam: MonoArgb.FromUInt32(0xFFC5C2B8),
            Rule: rule,
            Engrave: engrave,
            Engrave2: MonoArgb.FromUInt32(0xFF52524D),
            Engrave3: MonoArgb.FromUInt32(0xFF6E6D66),
            ChromeHi: MonoArgb.FromUInt32(0xFF3C3C38),
            ChromeLo: MonoArgb.FromUInt32(0xFF8C8B84),
            CoatingStart: MonoArgb.FromUInt32(CoatingStartHex),
            CoatingEnd: MonoArgb.FromUInt32(CoatingEndHex),
            RedDot: MonoArgb.FromUInt32(IdentityRedDotHex),
            OnInverse: MonoArgb.FromUInt32(0xFFF7F6F2),
            SelectedSurface: MonoArgb.FromUInt32(0xFFE2E0D7),
            HoverLayer: engrave.WithAlpha(0x12),
            PressedLayer: engrave.WithAlpha(0x1E),
            WallpaperScrim: transparent,
            CardBorder: rule,
            ErrorSurface: MonoArgb.FromUInt32(0xFFF5ECEC),
            WarningSurface: MonoArgb.FromUInt32(0xFFF5F1E6),
            SuccessSurface: MonoArgb.FromUInt32(0xFFECF3EE),
            InfoSurface: paintDeep);
    }

    public static MonoColorScheme ApplyWallpaperBlend(MonoColorScheme scheme, double cardOpacity = DefaultWallpaperCardOpacity)
    {
        double c = Math.Clamp(double.IsFinite(cardOpacity) ? cardOpacity : DefaultWallpaperCardOpacity, MinWallpaperCardOpacity, MaxWallpaperCardOpacity);

        return scheme with
        {
            WallpaperScrim = scheme.Leather.WithAlpha(scheme.IsDark ? (byte)0x7A : (byte)0x7A),
            Leather = scheme.Leather.WithAlpha(ToByte(Math.Clamp(c * 0.28, 0.16, 0.34))),
            PaintDeep = scheme.PaintDeep.WithAlpha(ToByte(c)),
            PaintRaised = scheme.PaintRaised.WithAlpha(ToByte(Math.Clamp(c + 0.06, 0.68, 0.98))),
            PaintPopup = scheme.PaintPopup.WithAlpha(ToByte(Math.Clamp(c + 0.12, 0.86, 0.99))),
            CardBorder = scheme.IsDark ? scheme.Chamfer.WithAlpha(0xCC) : scheme.Seam.WithAlpha(0xCC),
        };
    }

    /// <summary>
    /// Computes restrained exposure opacity for a background wallpaper so engraved monochrome
    /// typography remains clear while preserving the user's chosen background atmosphere.
    /// </summary>
    public static double ComputeBalancedWallpaperOpacity(double imageLuminance, bool isDark)
    {
        double lum = Math.Clamp(double.IsFinite(imageLuminance) ? imageLuminance : 0.5, 0.0, 1.0);
        return isDark
            ? Math.Clamp(0.66 - (lum * 0.30), 0.36, 0.66)
            : Math.Clamp(0.36 + (lum * 0.30), 0.36, 0.66);
    }

    /// <summary>
    /// Standard Porter-Duff source-over alpha compositing onto an opaque background color.
    /// </summary>
    public static MonoArgb CompositeOver(MonoArgb foreground, MonoArgb background)
    {
        double a = foreground.A / 255.0;
        double inv = 1.0 - a;
        byte r = (byte)Math.Clamp((int)Math.Round((foreground.R * a) + (background.R * inv)), 0, 255);
        byte g = (byte)Math.Clamp((int)Math.Round((foreground.G * a) + (background.G * inv)), 0, 255);
        byte b = (byte)Math.Clamp((int)Math.Round((foreground.B * a) + (background.B * inv)), 0, 255);
        return MonoArgb.FromRgb(r, g, b);
    }

    public static double ComputeRelativeLuminance(MonoArgb color)
    {
        double r = SrgbToLinear(color.R);
        double g = SrgbToLinear(color.G);
        double b = SrgbToLinear(color.B);
        return (0.2126 * r) + (0.7152 * g) + (0.0722 * b);
    }

    public static double ComputeContrastRatio(MonoArgb first, MonoArgb second)
    {
        double l1 = ComputeRelativeLuminance(first);
        double l2 = ComputeRelativeLuminance(second);
        double lighter = Math.Max(l1, l2);
        double darker = Math.Min(l1, l2);
        return (lighter + 0.05) / (darker + 0.05);
    }

    private static byte ToByte(double unit)
        => (byte)Math.Clamp((int)Math.Round(unit * 255.0), 0, 255);

    private static double SrgbToLinear(byte value)
    {
        double v = value / 255.0;
        return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
    }
}
