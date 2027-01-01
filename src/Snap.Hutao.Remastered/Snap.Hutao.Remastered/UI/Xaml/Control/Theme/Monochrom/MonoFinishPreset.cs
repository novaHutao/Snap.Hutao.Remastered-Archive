// Copyright (c) Snap Hutao Remastered-Archive. All rights reserved.
// Licensed under the MIT license.

namespace Snap.Hutao.Remastered.UI.Xaml.Control.Theme.Monochrom;

/// <summary>
/// Monochrome body finish presets controlling the leather body depth and black-paint contrast.
/// Strictly achromatic monochrome variants; never introduces chromatic color seeds.
/// </summary>
public enum MonoFinishPreset
{
    /// <summary>
    /// Classic matte leather (#0B0B0B) paired with glossy black-paint top plate (#1A1A1A -> #101010).
    /// </summary>
    MatteLeather = 0,

    /// <summary>
    /// Slightly lifted slate-graphite body (#121211) for high-ambient desktop monitors.
    /// </summary>
    GraphiteBody = 1,

    /// <summary>
    /// Ultra-deep carbon body (#050505) for OLED displays and darkroom contrast.
    /// </summary>
    CarbonNoir = 2,
}
