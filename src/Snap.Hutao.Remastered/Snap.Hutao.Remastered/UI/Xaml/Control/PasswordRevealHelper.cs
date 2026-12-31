// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace Snap.Hutao.Remastered.UI.Xaml.Control;

/// <summary>
/// Applies a password reveal toggle state to a native <see cref="PasswordBox"/>.
/// </summary>
internal static class PasswordRevealHelper
{
    private const string RevealGlyphKey = "FontIconContentViewPassword";
    private const string HideGlyphKey = "FontIconContentHidePassword";

    internal static void Apply(ToggleButton toggleButton, FontIcon icon, PasswordBox passwordBox)
    {
        bool isRevealed = toggleButton.IsChecked is true;

        icon.Glyph = GetGlyph(isRevealed ? HideGlyphKey : RevealGlyphKey);
        ToolTipService.SetToolTip(toggleButton, isRevealed ? SH.ViewPageHutaoPassportPasswordHideAction : SH.ViewPageHutaoPassportPasswordRevealAction);

        Apply(passwordBox, isRevealed);
    }

    internal static void Apply(PasswordBox passwordBox, bool isRevealed)
    {
        passwordBox.PasswordRevealMode = isRevealed ? PasswordRevealMode.Visible : PasswordRevealMode.Hidden;
    }

    private static string GetGlyph(string key)
    {
        return Application.Current.Resources.TryGetValue(key, out object value) && value is string glyph ? glyph : string.Empty;
    }
}
