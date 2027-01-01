// Copyright (c) Snap Hutao Remastered-Archive. All rights reserved.
// Licensed under the MIT license.

using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Snap.Hutao.Remastered.Service;
using Snap.Hutao.Remastered.Service.BackgroundImage;
using Snap.Hutao.Remastered.Service.BackgroundMediaPlayer;
using System.Runtime.InteropServices;
using Windows.UI;

namespace Snap.Hutao.Remastered.UI.Xaml.Control.Theme.Monochrom;

/// <summary>
/// Manages runtime Monochrom Precision Instrument theme updates across Dark Matte Leather
/// and Silver-Chrome Light theme dictionaries in-place without restarting the application.
/// </summary>
public static class MonoThemeManager
{
    private static AppOptions? boundOptions;
    private static DispatcherQueue? uiDispatcher;

    public static void Initialize(AppOptions appOptions)
    {
        if (boundOptions is not null)
        {
            Detach(boundOptions);
        }

        uiDispatcher = DispatcherQueue.GetForCurrentThread();
        boundOptions = appOptions;
        appOptions.MonoFinishPreset.PropertyChanged += OnThemeOptionChanged;
        appOptions.MonoWallpaperSurfaceBlend.PropertyChanged += OnThemeOptionChanged;
        appOptions.MonoWallpaperCardOpacity.PropertyChanged += OnThemeOptionChanged;
        appOptions.ElementTheme.PropertyChanged += OnThemeOptionChanged;
        appOptions.BackgroundImageType.PropertyChanged += OnThemeOptionChanged;
        appOptions.BackgroundMediaType.PropertyChanged += OnThemeOptionChanged;

        ApplyFromOptions(appOptions);
    }

    public static void Apply(MonoFinishPreset finish, bool wallpaperBlend, double cardOpacity = MonoColorEngine.DefaultWallpaperCardOpacity)
    {
        if (XamlApplicationLifetime.Exiting)
        {
            return;
        }

        if (uiDispatcher is { } dispatcher && !dispatcher.HasThreadAccess)
        {
            dispatcher.TryEnqueue(() => ApplyOnUiThread(finish, wallpaperBlend, cardOpacity));
            return;
        }

        ApplyOnUiThread(finish, wallpaperBlend, cardOpacity);
    }

    private static void ApplyOnUiThread(MonoFinishPreset finish, bool wallpaperBlend, double cardOpacity)
    {
        if (XamlApplicationLifetime.Exiting || Application.Current is not { } app)
        {
            return;
        }

        try
        {
            MonoColorScheme lightScheme = MonoColorEngine.CreateScheme(finish, isDark: false, wallpaperBlend, cardOpacity);
            MonoColorScheme darkScheme = MonoColorEngine.CreateScheme(finish, isDark: true, wallpaperBlend, cardOpacity);

            UpdateDictionaries(app.Resources, lightScheme, darkScheme);
        }
        catch (COMException)
        {
            // Ignore shutdown/detached-dispatcher races.
        }
    }

    private static void ApplyFromOptions(AppOptions options)
    {
        bool hasBackground = options.BackgroundImageType.Value is not BackgroundImageType.None
            || options.BackgroundMediaType.Value is not BackgroundMediaType.None;
        bool blend = options.MonoWallpaperSurfaceBlend.Value && hasBackground;
        Apply(options.MonoFinishPreset.Value, blend, options.MonoWallpaperCardOpacity.Value);
    }

    private static void OnThemeOptionChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (boundOptions is { } options)
        {
            ApplyFromOptions(options);
        }
    }

    private static void Detach(AppOptions options)
    {
        options.MonoFinishPreset.PropertyChanged -= OnThemeOptionChanged;
        options.MonoWallpaperSurfaceBlend.PropertyChanged -= OnThemeOptionChanged;
        options.MonoWallpaperCardOpacity.PropertyChanged -= OnThemeOptionChanged;
        options.ElementTheme.PropertyChanged -= OnThemeOptionChanged;
        options.BackgroundImageType.PropertyChanged -= OnThemeOptionChanged;
        options.BackgroundMediaType.PropertyChanged -= OnThemeOptionChanged;
    }

    private static void UpdateDictionaries(ResourceDictionary root, MonoColorScheme light, MonoColorScheme dark)
    {
        UpdateThemeDictionaries(root, light, dark);

        foreach (ResourceDictionary merged in root.MergedDictionaries)
        {
            UpdateThemeDictionaries(merged, light, dark);
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(global::Microsoft.UI.Xaml.ResourceDictionary))]
    private static void UpdateThemeDictionaries(ResourceDictionary dictionary, MonoColorScheme light, MonoColorScheme dark)
    {
        if (dictionary.ThemeDictionaries.Count == 0)
        {
            return;
        }

        if (dictionary.ThemeDictionaries.TryGetValue("Default", out object? defaultObj) && defaultObj is ResourceDictionary defaultDict)
        {
            ApplySchemeToDictionary(defaultDict, dark);
        }

        if (dictionary.ThemeDictionaries.TryGetValue("Light", out object? lightObj) && lightObj is ResourceDictionary lightDict)
        {
            ApplySchemeToDictionary(lightDict, light);
        }

        if (dictionary.ThemeDictionaries.TryGetValue("Dark", out object? darkObj) && darkObj is ResourceDictionary darkDict)
        {
            ApplySchemeToDictionary(darkDict, dark);
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(global::Microsoft.UI.Xaml.Media.SolidColorBrush))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(global::Microsoft.UI.Xaml.Media.LinearGradientBrush))]
    private static void ApplySchemeToDictionary(ResourceDictionary dict, MonoColorScheme scheme)
    {
        if (!dict.ContainsKey("MonoLeatherBrush"))
        {
            return;
        }

        SetColorAndBrush(dict, "MonoLeather", scheme.Leather);
        SetColorAndBrush(dict, "MonoPaintHi", scheme.PaintHi);
        SetColorAndBrush(dict, "MonoPaint", scheme.Paint);
        SetColorAndBrush(dict, "MonoPaintDeep", scheme.PaintDeep);
        SetColorAndBrush(dict, "MonoPaintRaised", scheme.PaintRaised);
        SetColorAndBrush(dict, "MonoPaintPopup", scheme.PaintPopup);
        SetColorAndBrush(dict, "MonoChamfer", scheme.Chamfer);
        SetColorAndBrush(dict, "MonoSeam", scheme.Seam);
        SetColorAndBrush(dict, "MonoRule", scheme.Rule);
        SetColorAndBrush(dict, "MonoEngrave", scheme.Engrave);
        SetColorAndBrush(dict, "MonoEngrave2", scheme.Engrave2);
        SetColorAndBrush(dict, "MonoEngrave3", scheme.Engrave3);
        SetColorAndBrush(dict, "MonoChromeHi", scheme.ChromeHi);
        SetColorAndBrush(dict, "MonoChromeLo", scheme.ChromeLo);
        SetColorAndBrush(dict, "MonoRedDot", scheme.RedDot);
        SetColorAndBrush(dict, "MonoOnInverse", scheme.OnInverse);
        SetColorAndBrush(dict, "MonoSelectedSurface", scheme.SelectedSurface);
        SetColorAndBrush(dict, "MonoHoverLayer", scheme.HoverLayer);
        SetColorAndBrush(dict, "MonoPressedLayer", scheme.PressedLayer);
        SetColorAndBrush(dict, "MonoWallpaperScrim", scheme.WallpaperScrim);
        SetColorAndBrush(dict, "MonoCardBorder", scheme.CardBorder);

        if (dict.TryGetValue("MonoTopPlateBrush", out object? topPlateObj)
            && topPlateObj is LinearGradientBrush topPlate
            && topPlate.GradientStops.Count >= 2)
        {
            Color hiColor = ToColor(scheme.PaintHi);
            Color loColor = ToColor(scheme.Paint);
            if (topPlate.GradientStops[0].Color != hiColor)
            {
                topPlate.GradientStops[0].Color = hiColor;
            }

            if (topPlate.GradientStops[1].Color != loColor)
            {
                topPlate.GradientStops[1].Color = loColor;
            }
        }

        // Keep WinUI 3 & CommunityToolkit semantic bridge brushes synchronized in-place
        SetBrushOnly(dict, "SolidBackgroundFillColorBaseBrush", scheme.Leather);
        SetBrushOnly(dict, "LayerFillColorDefaultBrush", scheme.Paint);
        SetBrushOnly(dict, "LayerOnAcrylicFillColorDefaultBrush", scheme.Paint);
        SetBrushOnly(dict, "CardBackgroundFillColorDefaultBrush", scheme.PaintDeep);
        SetBrushOnly(dict, "CardBackgroundFillColorSecondaryBrush", scheme.PaintRaised);
        SetBrushOnly(dict, "CardStrokeColorDefaultBrush", scheme.CardBorder);
        SetBrushOnly(dict, "DividerStrokeColorDefaultBrush", scheme.Rule);
        SetBrushOnly(dict, "ControlFillColorDefaultBrush", scheme.PaintDeep);
        SetBrushOnly(dict, "ControlFillColorSecondaryBrush", scheme.PaintRaised);
        SetBrushOnly(dict, "ControlAltFillColorSecondaryBrush", scheme.PaintRaised);
        SetBrushOnly(dict, "ControlStrokeColorDefaultBrush", scheme.Rule);
        SetBrushOnly(dict, "TextFillColorPrimaryBrush", scheme.Engrave);
        SetBrushOnly(dict, "TextFillColorSecondaryBrush", scheme.Engrave2);
        SetBrushOnly(dict, "TextFillColorTertiaryBrush", scheme.Engrave3);
        SetBrushOnly(dict, "AccentFillColorDefaultBrush", scheme.Engrave);
        SetBrushOnly(dict, "AccentFillColorSecondaryBrush", scheme.ChromeHi);
        SetBrushOnly(dict, "AccentFillColorTertiaryBrush", scheme.Engrave2);
        SetBrushOnly(dict, "AccentTextFillColorPrimaryBrush", scheme.Engrave);
        SetBrushOnly(dict, "TextOnAccentFillColorPrimaryBrush", scheme.OnInverse);
        SetBrushOnly(dict, "SubtleFillColorSecondaryBrush", scheme.HoverLayer);
        SetBrushOnly(dict, "SubtleFillColorTertiaryBrush", scheme.PressedLayer);
        SetBrushOnly(dict, "SystemControlAcrylicElementBrush", scheme.PaintDeep);
        SetBrushOnly(dict, "SystemControlAcrylicElementMediumHighBrush", scheme.PaintDeep);
        SetBrushOnly(dict, "SystemControlChromeMediumAcrylicElementMediumBrush", scheme.PaintRaised);
        SetBrushOnly(dict, "AcrylicBackgroundFillColorDefaultBrush", scheme.Paint);
        SetBrushOnly(dict, "AcrylicInAppFillColorDefaultBrush", scheme.PaintPopup);
        SetBrushOnly(dict, "ContentDialogBackground", scheme.PaintPopup);
        SetBrushOnly(dict, "ContentDialogBorderThemeBrush", scheme.Chamfer);
        SetBrushOnly(dict, "FlyoutPresenterBackground", scheme.PaintPopup);
        SetBrushOnly(dict, "MenuFlyoutPresenterBackground", scheme.PaintPopup);
        SetBrushOnly(dict, "NavigationViewContentBackground", scheme.Leather);
        SetBrushOnly(dict, "NavigationViewDefaultPaneBackground", scheme.Paint);
        SetBrushOnly(dict, "NavigationViewExpandedPaneBackground", scheme.Paint);
        SetBrushOnly(dict, "NavigationViewItemBackgroundSelected", scheme.SelectedSurface);
        SetBrushOnly(dict, "NavigationViewItemBackgroundSelectedPointerOver", scheme.SelectedSurface);
        SetBrushOnly(dict, "NavigationViewItemBackgroundSelectedPressed", scheme.SelectedSurface);
        SetBrushOnly(dict, "NavigationViewItemForeground", scheme.Engrave2);
        SetBrushOnly(dict, "NavigationViewItemForegroundPointerOver", scheme.Engrave);
        SetBrushOnly(dict, "NavigationViewItemForegroundPressed", scheme.Engrave);
        SetBrushOnly(dict, "NavigationViewItemForegroundSelected", scheme.Engrave);
        SetBrushOnly(dict, "NavigationViewItemForegroundSelectedPointerOver", scheme.Engrave);
        SetBrushOnly(dict, "NavigationViewItemForegroundSelectedPressed", scheme.Engrave);
        SetBrushOnly(dict, "NavigationViewSelectionIndicatorForeground", scheme.Engrave);
        SetBrushOnly(dict, "SystemControlForegroundAccentBrush", scheme.Engrave);
        SetBrushOnly(dict, "SystemControlHighlightAccentBrush", scheme.Engrave);
        SetBrushOnly(dict, "SettingsCardBackground", scheme.PaintDeep);
        SetBrushOnly(dict, "SettingsCardBackgroundPointerOver", scheme.PaintRaised);
        SetBrushOnly(dict, "SettingsCardBackgroundPressed", scheme.Paint);
        SetBrushOnly(dict, "SettingsCardBorderBrush", scheme.CardBorder);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(global::Microsoft.UI.Xaml.Media.SolidColorBrush))]
    private static void SetColorAndBrush(ResourceDictionary dict, string rolePrefix, MonoArgb argb)
    {
        Color color = ToColor(argb);
        string colorKey = rolePrefix + "Color";
        string brushKey = rolePrefix + "Brush";

        bool changed = false;
        if (dict.TryGetValue(brushKey, out object? existing) && existing is SolidColorBrush brush)
        {
            if (brush.Color != color)
            {
                brush.Color = color;
                changed = true;
            }
        }
        else
        {
            changed = true;
        }

        if (changed && dict.ContainsKey(colorKey))
        {
            dict[colorKey] = color;
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(global::Microsoft.UI.Xaml.Media.SolidColorBrush))]
    private static void SetBrushOnly(ResourceDictionary dict, string brushKey, MonoArgb argb)
    {
        Color color = ToColor(argb);
        if (dict.TryGetValue(brushKey, out object? existing) && existing is SolidColorBrush brush && brush.Color != color)
        {
            brush.Color = color;
        }
    }

    private static Color ToColor(MonoArgb argb) => Color.FromArgb(argb.A, argb.R, argb.G, argb.B);
}
