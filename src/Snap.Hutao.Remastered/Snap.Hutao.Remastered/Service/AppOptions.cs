// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.
// Copyright (c) Millennium-Science-Technology-R-D-Inst. All rights reserved.
// Licensed under the MIT license.

using Microsoft.UI.Xaml;
using Snap.Hutao.Remastered.Core.Property;
using Snap.Hutao.Remastered.Core.Setting;
using Snap.Hutao.Remastered.Model;
using Snap.Hutao.Remastered.Service.Abstraction;
using Snap.Hutao.Remastered.Service.BackgroundImage;
using Snap.Hutao.Remastered.Service.BackgroundMediaPlayer;
using Snap.Hutao.Remastered.UI.Xaml.Control.Theme.Material3;
using Snap.Hutao.Remastered.UI.Xaml.Media.Backdrop;
using Snap.Hutao.Remastered.Web.Bridge;
using Snap.Hutao.Remastered.Web;
using Snap.Hutao.Remastered.Web.Hoyolab;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;

namespace Snap.Hutao.Remastered.Service;

[Service(ServiceLifetime.Singleton)]
public sealed partial class AppOptions : DbStoreOptions
{
    private readonly IServerDomainService serverDomain;

    [GeneratedConstructor(CallBaseConstructor = true)]
    public partial AppOptions(IServiceProvider serviceProvider);

    public static bool NotifyIconCreated { get => XamlApplicationLifetime.NotifyIconCreated; }

    public Lazy<ImmutableArray<NameValue<ElementTheme>>> LazyElementThemes { get; } = new(static () =>
    [
        new(SH.CoreWindowThemeLight, Microsoft.UI.Xaml.ElementTheme.Light),
        new(SH.CoreWindowThemeDark, Microsoft.UI.Xaml.ElementTheme.Dark),
        new(SH.CoreWindowThemeSystem, Microsoft.UI.Xaml.ElementTheme.Default),
    ]);

    public Lazy<ImmutableArray<NameValue<Region>>> LazyRegions { get; } = new(static () =>
    {
        Debug.Assert(XamlApplicationLifetime.CultureInfoInitialized);
        return KnownRegions.Value;
    });

    public Lazy<ImmutableArray<NameValue<TimeSpan>>> LazyCalendarServerTimeZoneOffsets { get; } = new(static () =>
    {
        Debug.Assert(XamlApplicationLifetime.CultureInfoInitialized);
        return KnownServerRegionTimeZones.Value;
    });

    public ImmutableArray<NameValue<BackdropType>> BackdropTypes { get; } = ImmutableCollectionsNameValue.FromEnum<BackdropType>(type => type >= 0);

    public ImmutableArray<NameValue<M3ColorSeedPreset>> M3ColorSeeds { get; } = CreateM3ColorSeeds();

    private static ImmutableArray<NameValue<M3ColorSeedPreset>> CreateM3ColorSeeds()
    {
        bool zh = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("zh", StringComparison.OrdinalIgnoreCase);
        return
        [
            new(zh ? "胡桃绯红（默认）" : "Hutao Crimson (Default)", M3ColorSeedPreset.HutaoCrimson),
            new(zh ? "跟随系统主题色" : "System Accent", M3ColorSeedPreset.SystemAccent),
            new(zh ? "火元素 · 炽烈" : "Pyro", M3ColorSeedPreset.Pyro),
            new(zh ? "水元素 · 苍蓝" : "Hydro", M3ColorSeedPreset.Hydro),
            new(zh ? "风元素 · 青翠" : "Anemo", M3ColorSeedPreset.Anemo),
            new(zh ? "雷元素 · 紫电" : "Electro", M3ColorSeedPreset.Electro),
            new(zh ? "草元素 · 碧玉" : "Dendro", M3ColorSeedPreset.Dendro),
            new(zh ? "冰元素 · 霜蓝" : "Cryo", M3ColorSeedPreset.Cryo),
            new(zh ? "岩元素 · 鎏金" : "Geo", M3ColorSeedPreset.Geo),
            new(zh ? "跟随当前壁纸取色" : "Dynamic (Follow Wallpaper)", M3ColorSeedPreset.WallpaperDynamic),
        ];
    }

    public ImmutableArray<NameValue<BackgroundImageType>> BackgroundImageTypes { get; } = CreateBackgroundImageTypes();

    private static ImmutableArray<NameValue<BackgroundImageType>> CreateBackgroundImageTypes()
    {
        bool zh = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("zh", StringComparison.OrdinalIgnoreCase);
        return
        [
            new(SH.ServiceBackgroundImageTypeNone, BackgroundImage.BackgroundImageType.None),
            new(zh ? "Bing 每日壁纸" : "Bing Daily Wallpaper", BackgroundImage.BackgroundImageType.HutaoBing),
            new(zh ? "官方背景" : "Official Launcher Background", BackgroundImage.BackgroundImageType.HutaoOfficialLauncher),
            new(zh ? "自定义图片 / 文件夹" : "Custom Image / Folder", BackgroundImage.BackgroundImageType.LocalFolder),
        ];
    }

    public ImmutableArray<NameValue<BackgroundMediaType>> BackgroundMediaTypes { get; } = ImmutableCollectionsNameValue.FromEnum<BackgroundMediaType>(type =>
        type switch
        {
            BackgroundMediaPlayer.BackgroundMediaType.None => SH.ViewPageSettingBackgroundMediaNone,
            BackgroundMediaPlayer.BackgroundMediaType.LocalFolder => SH.ViewPageSettingBackgroundMediaLocalFolder,
            BackgroundMediaPlayer.BackgroundMediaType.OfficialLauncher => SH.ViewPageSettingBackgroundMediaOfficialLauncherVideo,
            _ => string.Empty
        });

    public ImmutableArray<NameValue<BridgeShareSaveType>> BridgeShareSaveTypes { get; } = ImmutableCollectionsNameValue.FromEnum<BridgeShareSaveType>(type => type.GetLocalizedDescription(SH.ResourceManager, CultureInfo.CurrentCulture) ?? string.Empty);

    public ImmutableArray<NameValue<ServerDomainMode>> ServerDomainModes { get; } = ImmutableCollectionsNameValue.FromEnum<ServerDomainMode>(mode => mode.GetLocalizedDescription(SH.ResourceManager, CultureInfo.CurrentCulture) ?? string.Empty);

    public ImmutableArray<NameValue<LastWindowCloseBehavior>> LastWindowCloseBehaviors { get; } = ImmutableCollectionsNameValue.FromEnum<LastWindowCloseBehavior>(static @enum => @enum.GetLocalizedDescription(SH.ResourceManager, CultureInfo.CurrentCulture) ?? string.Empty);

    [field: MaybeNull]
    public IObservableProperty<bool> IsEmptyOverviewVisible { get => field ??= CreateProperty(SettingKeys.IsEmptyOverviewVisible, false); }

    [field: MaybeNull]
    public IObservableProperty<bool> IsEmptyHistoryWishVisible { get => field ??= CreateProperty(SettingKeys.IsEmptyHistoryWishVisible, false); }

    [field: MaybeNull]
    public IObservableProperty<bool> IsUnobtainedWishItemVisible { get => field ??= CreateProperty(SettingKeys.IsUnobtainedWishItemVisible, false); }

    [field: MaybeNull]
    public IObservableProperty<BackdropType> BackdropType { get => field ??= CreateProperty(SettingKeys.SystemBackdropType, UI.Xaml.Media.Backdrop.BackdropType.Mica); }

    [field: MaybeNull]
    public IObservableProperty<ElementTheme> ElementTheme { get => field ??= CreateProperty(SettingKeys.ElementTheme, Microsoft.UI.Xaml.ElementTheme.Default); }

    [field: MaybeNull]
    public IObservableProperty<M3ColorSeedPreset> M3ColorSeed { get => field ??= CreateProperty(SettingKeys.M3ColorSeed, M3ColorSeedPreset.HutaoCrimson); }

    [field: MaybeNull]
    public IObservableProperty<bool> M3WallpaperSurfaceBlend { get => field ??= CreateProperty(SettingKeys.M3WallpaperSurfaceBlend, true); }

    [field: MaybeNull]
    public IObservableProperty<float> M3WallpaperCardOpacity { get => field ??= CreateProperty(SettingKeys.M3WallpaperCardOpacity, (float)M3HctColorEngine.DefaultWallpaperCardOpacity); }

    [field: MaybeNull]
    public IObservableProperty<BackgroundImageType> BackgroundImageType { get => field ??= CreateProperty(SettingKeys.BackgroundImageType, BackgroundImage.BackgroundImageType.None); }

    [field: MaybeNull]
    public IObservableProperty<string> BackgroundImagePath { get => field ??= CreateProperty(SettingKeys.BackgroundImagePath, string.Empty); }

    [field: MaybeNull]
    public IObservableProperty<BackgroundMediaType> BackgroundMediaType { get => field ??= CreateProperty(SettingKeys.BackgroundMediaType, BackgroundMediaPlayer.BackgroundMediaType.None); }

    [field: MaybeNull]
    public IObservableProperty<string> BackgroundMediaPath { get => field ??= CreateProperty(SettingKeys.BackgroundMediaPath, string.Empty); }

    [field: MaybeNull]
    public IObservableProperty<bool> IsBackgroundMediaMuted { get => field ??= CreateProperty(SettingKeys.IsBackgroundMediaMuted, true); }

    [field: MaybeNull]
    public IObservableProperty<bool> IsBackgroundMediaLooping { get => field ??= CreateProperty(SettingKeys.IsBackgroundMediaLooping, true); }

    [field: MaybeNull]
    public IObservableProperty<Region> Region { get => field ??= CreatePropertyForStructUsingCustom(SettingKeys.AnnouncementRegion, Web.Hoyolab.Region.CNGF01, Web.Hoyolab.Region.FromRegionString, Web.Hoyolab.Region.ToRegionString); }

    [field: MaybeNull]
    public IObservableProperty<string> GeetestCustomCompositeUrl { get => field ??= CreateProperty(SettingKeys.GeetestCustomCompositeUrl, string.Empty); }

    [field: MaybeNull]
    public IObservableProperty<int> DownloadSpeedLimitPerSecondInKiloByte { get => field ??= CreateProperty(SettingKeys.DownloadSpeedLimitPerSecondInKiloByte, 0); }

    [field: MaybeNull]
    public IObservableProperty<BridgeShareSaveType> BridgeShareSaveType { get => field ??= CreateProperty(SettingKeys.BridgeShareSaveType, Web.Bridge.BridgeShareSaveType.CopyToClipboard); }

    [field: MaybeNull]
    public IObservableProperty<ServerDomainMode> ServerDomainMode
    {
        get
        {
            if (field is null)
            {
                ServerDomainMode initial = UnsafeLocalSetting.Get(SettingKeys.ServerDomainMode, Web.ServerDomainMode.Primary);
                field = new ObservablePropertyValueChangedCallbackWrapper<ServerDomainMode, AppOptions>(new ObservableProperty<ServerDomainMode>(initial), OnServerDomainModeChanged, this);
                serverDomain.SetMode(initial);
            }

            return field;
        }
    }

    private static void OnServerDomainModeChanged(ServerDomainMode mode, AppOptions appOptions)
    {
        appOptions.serverDomain.SetMode(mode);
        UnsafeLocalSetting.Set(SettingKeys.ServerDomainMode, mode);
    }

    [field: MaybeNull]
    public IObservableProperty<TimeSpan> CalendarServerTimeZoneOffset { get => field ??= CreatePropertyForStructUsingCustom(SettingKeys.CalendarServerTimeZoneOffset, ServerRegionTimeZone.CommonOffset, TimeSpan.Parse, static v => v.ToString()); }

    [field: MaybeNull]
    public IObservableProperty<LastWindowCloseBehavior> LastWindowCloseBehavior { get => field ??= CreateProperty(SettingKeys.LastWindowCloseBehavior, Service.LastWindowCloseBehavior.EnsureNotifyIconCreated); }

    [field: MaybeNull]
    public IObservableProperty<bool> IsNotifyIconBackgroundHintEnabled { get => field ??= CreateProperty(SettingKeys.IsNotifyIconBackgroundHintEnabled, true); }

    [field: MaybeNull]
    public IObservableProperty<bool> AutoRestartAsAdmin { get => field ??= CreateProperty(SettingKeys.AutoRestartAsAdmin, false).WithValueChangedCallback(OnAutoRestartAsAdminChanged, this); }

    [field: MaybeNull]
    public IObservableProperty<bool> IsStartupEnabled { get => field ??= CreateProperty(SettingKeys.StartupEnabled, false); }

    [field: MaybeNull]
    public IObservableProperty<bool> IsStartupAsAdminEnabled { get => field ??= CreateProperty(SettingKeys.StartupAsAdminEnabled, false); }

    private static void OnAutoRestartAsAdminChanged(bool isAdminRestart, AppOptions appOptions)
    {
        // When AutoRestartAsAdmin is set to True, automatically set IsStartupAsAdminEnabled to True
        if (isAdminRestart && !appOptions.IsStartupAsAdminEnabled.Value)
        {
            appOptions.IsStartupAsAdminEnabled.Value = true;
        }
        // When AutoRestartAsAdmin is set to False, do NOT automatically change IsStartupAsAdminEnabled

        // Sync to LocalSetting so AdministratorRestart.ShouldRestart() can read it on next startup.
        // Startup runs before DI/SQLite is initialized, so it can only read from LocalSetting (file/registry).
        LocalSetting.Set(SettingKeys.AutoRestartAsAdmin, isAdminRestart);
    }

}
