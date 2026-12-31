// Copyright (c) Snap Hutao AGY. All rights reserved.
// Licensed under the MIT license.

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Snap.Hutao.Remastered.Service;
using Snap.Hutao.Remastered.Service.BackgroundImage;
using Snap.Hutao.Remastered.Service.BackgroundMediaPlayer;
using Windows.UI;
using Windows.UI.ViewManagement;

namespace Snap.Hutao.Remastered.UI.Xaml.Control.Theme.Material3;

/// <summary>
/// Manages runtime Material Design 3 dynamic color updates across Light and Dark theme dictionaries.
/// Updates existing SolidColorBrush instances in-place so theme, seed, wallpaper blend, and card opacity
/// changes apply immediately without restarting the application.
/// </summary>
public static class M3ThemeManager
{
    private static readonly UISettings? UiSettings = TryCreateUiSettings();
    private static AppOptions? boundOptions;
    private static M3ColorSeedPreset currentPreset = M3ColorSeedPreset.HutaoCrimson;
    private static bool currentWallpaperBlend = true;
    private static double currentCardOpacity = M3HctColorEngine.DefaultWallpaperCardOpacity;
    private static M3Argb? currentWallpaperAccent;
    private static bool isInitialized;

    public static void Initialize(AppOptions appOptions)
    {
        if (boundOptions is not null)
        {
            Detach(boundOptions);
        }

        boundOptions = appOptions;
        appOptions.M3ColorSeed.PropertyChanged += OnThemeOptionChanged;
        appOptions.M3WallpaperSurfaceBlend.PropertyChanged += OnThemeOptionChanged;
        appOptions.M3WallpaperCardOpacity.PropertyChanged += OnThemeOptionChanged;
        appOptions.ElementTheme.PropertyChanged += OnThemeOptionChanged;
        appOptions.BackgroundImageType.PropertyChanged += OnThemeOptionChanged;
        appOptions.BackgroundMediaType.PropertyChanged += OnThemeOptionChanged;

        if (!isInitialized && UiSettings is not null)
        {
            isInitialized = true;
            UiSettings.ColorValuesChanged += OnSystemColorValuesChanged;
        }

        ApplyFromOptions(appOptions);
    }

    public static void UpdateWallpaperAccentColor(M3Argb? accent)
    {
        currentWallpaperAccent = accent;
        if (boundOptions is { } options && !XamlApplicationLifetime.Exiting)
        {
            ApplyFromOptions(options);
        }
    }

    public static void Apply(M3ColorSeedPreset preset, bool wallpaperBlend, double cardOpacity = M3HctColorEngine.DefaultWallpaperCardOpacity)
    {
        currentPreset = preset;
        currentWallpaperBlend = wallpaperBlend;
        currentCardOpacity = cardOpacity;

        if (XamlApplicationLifetime.Exiting || Application.Current is not { } app)
        {
            return;
        }

        M3Argb? systemAccent = TryReadSystemAccentColor();
        M3ColorScheme lightScheme = M3HctColorEngine.CreateScheme(preset, isDark: false, systemAccent, wallpaperBlend, currentWallpaperAccent, cardOpacity);
        M3ColorScheme darkScheme = M3HctColorEngine.CreateScheme(preset, isDark: true, systemAccent, wallpaperBlend, currentWallpaperAccent, cardOpacity);

        UpdateDictionaries(app.Resources, lightScheme, darkScheme);
    }

    private static void ApplyFromOptions(AppOptions options)
    {
        bool hasBackground = options.BackgroundImageType.Value is not BackgroundImageType.None
            || options.BackgroundMediaType.Value is not BackgroundMediaType.None;
        bool blend = options.M3WallpaperSurfaceBlend.Value && hasBackground;
        Apply(options.M3ColorSeed.Value, blend, options.M3WallpaperCardOpacity.Value);
    }

    private static void OnThemeOptionChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (boundOptions is { } options)
        {
            ApplyFromOptions(options);
        }
    }

    private static void OnSystemColorValuesChanged(UISettings sender, object args)
    {
        if (currentPreset is not M3ColorSeedPreset.SystemAccent || XamlApplicationLifetime.Exiting)
        {
            return;
        }

        if (Application.Current is null)
        {
            return;
        }

        try
        {
            Microsoft.UI.Dispatching.DispatcherQueue? queue = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
            if (queue is not null)
            {
                queue.TryEnqueue(() => Apply(currentPreset, currentWallpaperBlend, currentCardOpacity));
            }
        }
        catch
        {
            // Ignore cross-thread dispatcher errors on background system notification.
        }
    }

    private static void Detach(AppOptions options)
    {
        options.M3ColorSeed.PropertyChanged -= OnThemeOptionChanged;
        options.M3WallpaperSurfaceBlend.PropertyChanged -= OnThemeOptionChanged;
        options.M3WallpaperCardOpacity.PropertyChanged -= OnThemeOptionChanged;
        options.ElementTheme.PropertyChanged -= OnThemeOptionChanged;
        options.BackgroundImageType.PropertyChanged -= OnThemeOptionChanged;
        options.BackgroundMediaType.PropertyChanged -= OnThemeOptionChanged;
    }

    private static void UpdateDictionaries(ResourceDictionary root, M3ColorScheme light, M3ColorScheme dark)
    {
        UpdateThemeDictionaries(root, light, dark);

        foreach (ResourceDictionary merged in root.MergedDictionaries)
        {
            UpdateThemeDictionaries(merged, light, dark);
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(global::Microsoft.UI.Xaml.ResourceDictionary))]
    private static void UpdateThemeDictionaries(ResourceDictionary dictionary, M3ColorScheme light, M3ColorScheme dark)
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
    private static void ApplySchemeToDictionary(ResourceDictionary dict, M3ColorScheme scheme)
    {
        if (!dict.ContainsKey("M3PrimaryBrush"))
        {
            return;
        }

        SetColorAndBrush(dict, "M3Primary", scheme.Primary);
        SetColorAndBrush(dict, "M3OnPrimary", scheme.OnPrimary);
        SetColorAndBrush(dict, "M3PrimaryContainer", scheme.PrimaryContainer);
        SetColorAndBrush(dict, "M3OnPrimaryContainer", scheme.OnPrimaryContainer);

        SetColorAndBrush(dict, "M3Secondary", scheme.Secondary);
        SetColorAndBrush(dict, "M3OnSecondary", scheme.OnSecondary);
        SetColorAndBrush(dict, "M3SecondaryContainer", scheme.SecondaryContainer);
        SetColorAndBrush(dict, "M3OnSecondaryContainer", scheme.OnSecondaryContainer);

        SetColorAndBrush(dict, "M3Tertiary", scheme.Tertiary);
        SetColorAndBrush(dict, "M3OnTertiary", scheme.OnTertiary);
        SetColorAndBrush(dict, "M3TertiaryContainer", scheme.TertiaryContainer);
        SetColorAndBrush(dict, "M3OnTertiaryContainer", scheme.OnTertiaryContainer);

        SetColorAndBrush(dict, "M3Error", scheme.Error);
        SetColorAndBrush(dict, "M3OnError", scheme.OnError);
        SetColorAndBrush(dict, "M3ErrorContainer", scheme.ErrorContainer);
        SetColorAndBrush(dict, "M3OnErrorContainer", scheme.OnErrorContainer);

        SetColorAndBrush(dict, "M3Surface", scheme.Surface);
        SetColorAndBrush(dict, "M3SurfaceDim", scheme.SurfaceDim);
        SetColorAndBrush(dict, "M3SurfaceBright", scheme.SurfaceBright);
        SetColorAndBrush(dict, "M3SurfaceContainerLowest", scheme.SurfaceContainerLowest);
        SetColorAndBrush(dict, "M3SurfaceContainerLow", scheme.SurfaceContainerLow);
        SetColorAndBrush(dict, "M3SurfaceContainer", scheme.SurfaceContainer);
        SetColorAndBrush(dict, "M3SurfaceContainerHigh", scheme.SurfaceContainerHigh);
        SetColorAndBrush(dict, "M3SurfaceContainerHighest", scheme.SurfaceContainerHighest);

        SetColorAndBrush(dict, "M3OnSurface", scheme.OnSurface);
        SetColorAndBrush(dict, "M3OnSurfaceVariant", scheme.OnSurfaceVariant);
        SetColorAndBrush(dict, "M3Outline", scheme.Outline);
        SetColorAndBrush(dict, "M3OutlineVariant", scheme.OutlineVariant);

        SetColorAndBrush(dict, "M3InverseSurface", scheme.InverseSurface);
        SetColorAndBrush(dict, "M3InverseOnSurface", scheme.InverseOnSurface);
        SetColorAndBrush(dict, "M3InversePrimary", scheme.InversePrimary);

        SetColorAndBrush(dict, "M3Scrim", scheme.Scrim);
        SetColorAndBrush(dict, "M3Shadow", scheme.Shadow);

        SetColorAndBrush(dict, "M3StateLayerHover", scheme.StateLayerHover);
        SetColorAndBrush(dict, "M3StateLayerPressed", scheme.StateLayerPressed);
        SetColorAndBrush(dict, "M3PrimaryStateLayerHover", scheme.PrimaryStateLayerHover);
        SetColorAndBrush(dict, "M3PrimaryStateLayerPressed", scheme.PrimaryStateLayerPressed);

        SetColorAndBrush(dict, "M3WallpaperScrim", scheme.WallpaperScrim);
        SetColorAndBrush(dict, "M3CardBorder", scheme.CardBorder);

        // Keep WinUI bridge brushes updated in-place as well
        SetBrushOnly(dict, "SolidBackgroundFillColorBaseBrush", scheme.Surface);
        SetBrushOnly(dict, "LayerFillColorDefaultBrush", scheme.SurfaceContainerLow);
        SetBrushOnly(dict, "CardBackgroundFillColorDefaultBrush", scheme.SurfaceContainer);
        SetBrushOnly(dict, "CardBackgroundFillColorSecondaryBrush", scheme.SurfaceContainerHigh);
        SetBrushOnly(dict, "CardStrokeColorDefaultBrush", scheme.OutlineVariant);
        SetBrushOnly(dict, "ControlFillColorDefaultBrush", scheme.SurfaceContainerHigh);
        SetBrushOnly(dict, "ControlFillColorSecondaryBrush", scheme.SurfaceContainerHighest);
        SetBrushOnly(dict, "ControlAltFillColorSecondaryBrush", scheme.SurfaceContainerHigh);
        SetBrushOnly(dict, "ControlStrokeColorDefaultBrush", scheme.OutlineVariant);
        SetBrushOnly(dict, "TextFillColorPrimaryBrush", scheme.OnSurface);
        SetBrushOnly(dict, "TextFillColorSecondaryBrush", scheme.OnSurfaceVariant);
        SetBrushOnly(dict, "AccentFillColorDefaultBrush", scheme.Primary);
        SetBrushOnly(dict, "AccentFillColorSecondaryBrush", scheme.Primary);
        SetBrushOnly(dict, "AccentFillColorTertiaryBrush", scheme.Primary);
        SetBrushOnly(dict, "TextOnAccentFillColorPrimaryBrush", scheme.OnPrimary);
        SetBrushOnly(dict, "SubtleFillColorSecondaryBrush", scheme.StateLayerHover);
        SetBrushOnly(dict, "SubtleFillColorTertiaryBrush", scheme.StateLayerPressed);
        SetBrushOnly(dict, "SystemControlAcrylicElementBrush", scheme.SurfaceContainer);
        SetBrushOnly(dict, "SystemControlAcrylicElementMediumHighBrush", scheme.SurfaceContainer);
        SetBrushOnly(dict, "SystemControlChromeMediumAcrylicElementMediumBrush", scheme.SurfaceContainerHigh);
        SetBrushOnly(dict, "AcrylicBackgroundFillColorDefaultBrush", scheme.SurfaceContainerLow);
        SetBrushOnly(dict, "AcrylicInAppFillColorDefaultBrush", scheme.SurfaceContainerHighest);
        SetBrushOnly(dict, "ContentDialogBackground", scheme.SurfaceContainerHigh);
        SetBrushOnly(dict, "ContentDialogBorderThemeBrush", scheme.OutlineVariant);
        SetBrushOnly(dict, "FlyoutPresenterBackground", scheme.SurfaceContainerHighest);
        SetBrushOnly(dict, "MenuFlyoutPresenterBackground", scheme.SurfaceContainerHighest);
        SetBrushOnly(dict, "NavigationViewContentBackground", scheme.Surface);
        SetBrushOnly(dict, "NavigationViewDefaultPaneBackground", scheme.SurfaceContainerLow);
        SetBrushOnly(dict, "NavigationViewExpandedPaneBackground", scheme.SurfaceContainerLow);
        SetBrushOnly(dict, "NavigationViewItemBackgroundSelected", scheme.SecondaryContainer);
        SetBrushOnly(dict, "NavigationViewItemBackgroundSelectedPointerOver", scheme.SecondaryContainer);
        SetBrushOnly(dict, "NavigationViewItemBackgroundSelectedPressed", scheme.SecondaryContainer);
        SetBrushOnly(dict, "NavigationViewItemForegroundSelected", scheme.OnSecondaryContainer);
        SetBrushOnly(dict, "NavigationViewItemForegroundSelectedPointerOver", scheme.OnSecondaryContainer);
        SetBrushOnly(dict, "NavigationViewItemForegroundSelectedPressed", scheme.OnSecondaryContainer);
        SetBrushOnly(dict, "SystemControlForegroundAccentBrush", scheme.Primary);
        SetBrushOnly(dict, "SystemControlHighlightAccentBrush", scheme.Primary);
    }

    private static void SetColorAndBrush(ResourceDictionary dict, string rolePrefix, M3Argb argb)
    {
        Color color = Color.FromArgb(argb.A, argb.R, argb.G, argb.B);
        string colorKey = rolePrefix + "Color";
        string brushKey = rolePrefix + "Brush";

        if (dict.ContainsKey(colorKey))
        {
            dict[colorKey] = color;
        }

        if (dict.TryGetValue(brushKey, out object? existing) && existing is SolidColorBrush brush)
        {
            brush.Color = color;
        }
    }

    private static void SetBrushOnly(ResourceDictionary dict, string brushKey, M3Argb argb)
    {
        if (dict.TryGetValue(brushKey, out object? existing) && existing is SolidColorBrush brush)
        {
            brush.Color = Color.FromArgb(argb.A, argb.R, argb.G, argb.B);
        }
    }

    private static UISettings? TryCreateUiSettings()
    {
        try
        {
            return new UISettings();
        }
        catch
        {
            return null;
        }
    }

    private static M3Argb? TryReadSystemAccentColor()
    {
        try
        {
            if (UiSettings is null)
            {
                return null;
            }

            Color c = UiSettings.GetColorValue(UIColorType.Accent);
            return new M3Argb(0xFF, c.R, c.G, c.B);
        }
        catch
        {
            return null;
        }
    }
}
