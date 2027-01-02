// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.
// Copyright (c) Snap Hutao RP. All rights reserved.
// Licensed under the MIT license.

using Microsoft.UI.Windowing;
using Snap.Hutao.Remastered.Core.Property;
using Snap.Hutao.Remastered.Core.Setting;
using Snap.Hutao.Remastered.Model;
using Snap.Hutao.Remastered.Model.Intrinsic;
using Snap.Hutao.Remastered.Service.Abstraction;
using Snap.Hutao.Remastered.Service.Game.FileSystem;
using Snap.Hutao.Remastered.Service.Game.Island;
using Snap.Hutao.Remastered.Service.Game.Launching.Handler;
using Snap.Hutao.Remastered.Service.Game.PathAbstraction;
using Snap.Hutao.Remastered.Win32.UI.Input.KeyboardAndMouse;
using System.Collections.Immutable;

namespace Snap.Hutao.Remastered.Service.Game;

[Service(ServiceLifetime.Singleton)]
public sealed partial class LaunchOptions : DbStoreOptions, IRestrictedGamePathAccess
{
    [GeneratedConstructor(CallBaseConstructor = true)]
    public partial LaunchOptions(IServiceProvider serviceProvider);

    public static ImmutableArray<NameValue<VIRTUAL_KEY>> VirtualKeys { get => UI.Input.VirtualKeys.HotKeyValues; }

    [field: MaybeNull]
    public static IObservableProperty<bool> IsGameRunning { get => field ??= GameLifeCycle.IsGameRunningProperty; }

    [field: MaybeNull]
    public static IReadOnlyObservableProperty<bool> CanKillGameProcess { get => field ??= IsGameRunning.AsReadOnly(); }

    public AsyncReaderWriterLock GamePathLock { get; } = new();

    [field: MaybeNull]
    public IObservableProperty<GamePathEntry?> GamePathEntry { get => field ??= CreateProperty(SettingKeys.LaunchGamePath, string.Empty).AsNullableSelection(GamePathEntries.Value, static entry => entry?.Path ?? string.Empty, StringComparer.OrdinalIgnoreCase).Debug("GamePathEntry"); }

    [field: MaybeNull]
    public IObservableProperty<ImmutableArray<GamePathEntry>> GamePathEntries { get => field ??= CreatePropertyForStructUsingJson(SettingKeys.LaunchGamePathEntries, ImmutableArray<GamePathEntry>.Empty); }

    [field: MaybeNull]
    public IObservableProperty<bool> UsingHoyolabAccount { get => field ??= CreateProperty(SettingKeys.LaunchUsingHoyolabAccount, false); }

    [field: MaybeNull]
    public IObservableProperty<bool> AreCommandLineArgumentsEnabled { get => field ??= CreateProperty(SettingKeys.LaunchAreCommandLineArgumentsEnabled, true).AlsoSetFalseWhenFalse(UsingHoyolabAccount); }

    [field: MaybeNull]
    public IObservableProperty<bool> IsFullScreen { get => field ??= CreateProperty(SettingKeys.LaunchIsFullScreen, true); }

    [field: MaybeNull]
    public IObservableProperty<bool> IsBorderless { get => field ??= CreateProperty(SettingKeys.LaunchIsBorderless, false); }

    [field: MaybeNull]
    public IObservableProperty<bool> IsExclusive { get => field ??= CreateProperty(SettingKeys.LaunchIsExclusive, false); }

    [field: MaybeNull]
    public IObservableProperty<bool> IsScreenWidthEnabled { get => field ??= CreateProperty(SettingKeys.LaunchIsScreenWidthEnabled, true); }

    [field: MaybeNull]
    public IObservableProperty<int> ScreenWidth { get => field ??= CreateProperty(SettingKeys.LaunchScreenWidth, DisplayArea.Primary.OuterBounds.Width); }

    [field: MaybeNull]
    public IObservableProperty<bool> IsScreenHeightEnabled { get => field ??= CreateProperty(SettingKeys.LaunchIsScreenHeightEnabled, true); }

    [field: MaybeNull]
    public IObservableProperty<int> ScreenHeight { get => field ??= CreateProperty(SettingKeys.LaunchScreenHeight, DisplayArea.Primary.OuterBounds.Height); }

    [field: MaybeNull]
    public IObservableProperty<bool> IsMonitorEnabled { get => field ??= CreateProperty(SettingKeys.LaunchIsMonitorEnabled, true); }

    public ImmutableArray<NameValue<int>> Monitors { get; } = InitializeMonitors();

    [field: MaybeNull]
    public IObservableProperty<NameValue<int>?> Monitor { get => field ??= CreatePropertyForSelectedOneBasedIndex(SettingKeys.LaunchMonitor, Monitors); }

    [field: MaybeNull]
    public IObservableProperty<bool> IsPlatformTypeEnabled { get => field ??= CreateProperty(SettingKeys.LaunchIsPlatformTypeEnabled, false); }

    public ImmutableArray<NameValue<PlatformType>> PlatformTypes { get; } = ImmutableCollectionsNameValue.FromEnum<PlatformType>();

    [field: MaybeNull]
    public IObservableProperty<PlatformType> PlatformType { get => field ??= CreateProperty(SettingKeys.LaunchPlatformType, Model.Intrinsic.PlatformType.PC); }

    [field: MaybeNull]
    public IObservableProperty<bool> IsWindowsHDREnabled { get => field ??= CreateProperty(SettingKeys.LaunchIsWindowsHDREnabled, false); }

    [field: MaybeNull]
    public IObservableProperty<bool> UsingStarwardPlayTimeStatistics { get => field ??= CreateProperty(SettingKeys.LaunchUsingStarwardPlayTimeStatistics, false); }

    [field: MaybeNull]
    public IObservableProperty<bool> UsingBetterGenshinImpactAutomation { get => field ??= CreateProperty(SettingKeys.LaunchUsingBetterGenshinImpactAutomation, false); }

    [field: MaybeNull]
    public IObservableProperty<string> BetterGenshinImpactPath { get => field ??= CreateProperty(SettingKeys.LaunchBetterGenshinImpactPath, string.Empty); }

    [field: MaybeNull]
    public IObservableProperty<bool> IsIslandEnabled { get => field ??= CreateProperty(SettingKeys.LaunchIsIslandEnabled, false); }

    [field: MaybeNull]
    public IObservableProperty<bool> IsSetFieldOfViewEnabled { get => field ??= CreateProperty(SettingKeys.LaunchIsSetFieldOfViewEnabled, false); }

    [field: MaybeNull]
    public IObservableProperty<float> TargetFov { get => field ??= CreateProperty(SettingKeys.LaunchTargetFov, 45f); }

    [field: MaybeNull]
    public IObservableProperty<bool> DisablePlayerPerspective { get => field ??= CreateProperty(SettingKeys.LaunchDisablePlayerPerspective, false); }

    [field: MaybeNull]
    public IObservableProperty<bool> DisablePlayerDiveMosaic { get => field ??= CreateProperty(SettingKeys.LaunchDisablePlayerDiveMosaic, false); }

    [field: MaybeNull]
    public IObservableProperty<bool> DisableFog { get => field ??= CreateProperty(SettingKeys.LaunchDisableFogRendering, false); }

    [field: MaybeNull]
    public IObservableProperty<bool> IsSetTargetFrameRateEnabled { get => field ??= CreateProperty(SettingKeys.LaunchIsSetTargetFrameRateEnabled, false); }

    [field: MaybeNull]
    public IObservableProperty<int> TargetFps { get => field ??= CreateFpsProperty(SettingKeys.LaunchTargetFps, FpsUnlockerStateFormatter.DefaultFps); }

    [field: MaybeNull]
    public IObservableProperty<bool> IsBackgroundFrameRateEnabled { get => field ??= CreateProperty(SettingKeys.LaunchBackgroundFrameRateEnabled, false); }

    [field: MaybeNull]
    public IObservableProperty<int> BackgroundTargetFps { get => field ??= CreateFpsProperty(SettingKeys.LaunchBackgroundTargetFps, FpsUnlockerStateFormatter.MinFps); }

    public ImmutableArray<NameValue<int>> FpsUnlockerPriorities { get; } =
    [
        new(SH.ViewPageLaunchGameFpsPriorityHigh, FpsUnlockerStateFormatter.PriorityHigh),
        new(SH.ViewPageLaunchGameFpsPriorityAboveNormal, FpsUnlockerStateFormatter.PriorityAboveNormal),
        new(SH.ViewPageLaunchGameFpsPriorityNormal, FpsUnlockerStateFormatter.PriorityNormal),
        new(SH.ViewPageLaunchGameFpsPriorityBelowNormal, FpsUnlockerStateFormatter.PriorityBelowNormal),
        new(SH.ViewPageLaunchGameFpsPriorityIdle, FpsUnlockerStateFormatter.PriorityIdle),
    ];

    [field: MaybeNull]
    public IObservableProperty<int> FpsUnlockerPriority
    {
        get => field ??= CreatePropertyForStructUsingCustom<int>(
            SettingKeys.LaunchFpsUnlockerPriority,
            FpsUnlockerStateFormatter.DefaultPriority,
            static saved => FpsUnlockerStateFormatter.ReadPriority(saved),
            static priority => FpsUnlockerStateFormatter.ClampPriority(priority).ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    [field: MaybeNull]
    public IObservableProperty<bool> RemoveOpenTeamProgress { get => field ??= CreateProperty(SettingKeys.LaunchRemoveOpenTeamProgress, false); }

    [field: MaybeNull]
    public IObservableProperty<bool> EnableInLevelClockPageSpeedUp { get => field ??= CreateProperty(SettingKeys.LaunchEnableInLevelClockPageSpeedUp, false); }

    [field: MaybeNull]
    public IObservableProperty<bool> HideQuestBanner { get => field ??= CreateProperty(SettingKeys.LaunchHideQuestBanner, false); }

    [field: MaybeNull]
    public IObservableProperty<bool> DisableEventCameraMove { get => field ??= CreateProperty(SettingKeys.LaunchDisableEventCameraMove, false); }

    [field: MaybeNull]
    public IObservableProperty<bool> DisableShowDamageText { get => field ??= CreateProperty(SettingKeys.LaunchDisableShowDamageText, false); }

    [field: MaybeNull]
    public IObservableProperty<bool> UsingTouchScreen { get => field ??= CreateProperty(SettingKeys.LaunchUsingTouchScreen, false); }
    [field: MaybeNull]
    public IObservableProperty<bool> GamepadHotSwitchEnabled { get => field ??= CreateProperty(SettingKeys.LaunchGamepadHotSwitchEnabled, false); }

    [field: MaybeNull]
    public IObservableProperty<bool> RedirectCombineEntry { get => field ??= CreateProperty(SettingKeys.LaunchRedirectCombineEntry, false); }
    [field: MaybeNull]
    public IObservableProperty<int> CombineMenuHotkey { get => field ??= CreateProperty(SettingKeys.LaunchCombineMenuHotkey, (int)VIRTUAL_KEY.VK__none_); }
    [field: MaybeNull]
    public IObservableProperty<bool> WeakMapCheck { get => field ??= CreateProperty(SettingKeys.LaunchWeakMapCheck, false); }

    [field: MaybeNull]
    public IObservableProperty<bool> ResinListItemId000106Allowed { get => field ??= CreateProperty(SettingKeys.LaunchResinListItemId000106Allowed, true); }

    [field: MaybeNull]
    public IObservableProperty<bool> ResinListItemId000201Allowed { get => field ??= CreateProperty(SettingKeys.LaunchResinListItemId000201Allowed, true); }

    [field: MaybeNull]
    public IObservableProperty<bool> ResinListItemId107009Allowed { get => field ??= CreateProperty(SettingKeys.LaunchResinListItemId107009Allowed, true); }

    [field: MaybeNull]
    public IObservableProperty<bool> ResinListItemId107012Allowed { get => field ??= CreateProperty(SettingKeys.LaunchResinListItemId107012Allowed, true); }


    [field: MaybeNull]
    public IObservableProperty<bool> ResinListItemId220007Allowed { get => field ??= CreateProperty(SettingKeys.LaunchResinListItemId220007Allowed, true); }

    [field: MaybeNull]
    public IObservableProperty<bool> DisplayPaimon { get => field ??= CreateProperty(SettingKeys.LaunchDisplayPaimon, false); }

    [field: MaybeNull]
    public IObservableProperty<bool> DebugMode { get => field ??= CreateProperty(SettingKeys.LaunchDebugMode, false); }

    [field: MaybeNull]
    public IObservableProperty<bool> HidePlayerInfo { get => field ??= CreateProperty(SettingKeys.LaunchHidePlayerInfo, false); }

    [field: MaybeNull]
    public IObservableProperty<bool> HideGrass { get => field ??= CreateProperty(SettingKeys.LaunchHideGrass, false); }

    [field: MaybeNull]
    public IObservableProperty<bool> FastSkipTalk { get => field ??= CreateProperty(SettingKeys.LaunchFastSkipTalk, false); }

    [field: MaybeNull]
    public IObservableProperty<bool> RedirectCatherine { get => field ??= CreateProperty(SettingKeys.LaunchRedirectCatherine, false); }

    [field: MaybeNull]
    public IObservableProperty<bool> LegacyPaimonMenu { get => field ??= CreateProperty(SettingKeys.LaunchLegacyPaimonMenu, false); }

    [field: MaybeNull]
    public IObservableProperty<ImmutableArray<AspectRatio>> AspectRatios { get => field ??= CreatePropertyForStructUsingJson(SettingKeys.LaunchAspectRatios, ImmutableArray<AspectRatio>.Empty); }

    public AspectRatio? SelectedAspectRatio
    {
        get;
        set
        {
            if (SetProperty(ref field, value) && value is not null)
            {
                (ScreenWidth.Value, ScreenHeight.Value) = ((int)value.Width, (int)value.Height);
            }
        }
    }

    [field: MaybeNull]
    public IObservableProperty<bool> UsingOverlay { get => field ??= CreateProperty(SettingKeys.LaunchUsingOverlay, false); }

    [field: MaybeNull]
    public IObservableProperty<string> AdvancedStartProgramPath { get => field ??= CreateProperty(SettingKeys.LaunchAdvancedStartProgramPath, string.Empty); }

    [field: MaybeNull]
    public IObservableProperty<bool> AdvancedStartDelayedOnAdvancedStart { get => field ??= CreateProperty(SettingKeys.LaunchAdvancedStartDelayedOnAdvancedStart, false); }

    [field: MaybeNull]
    public IObservableProperty<bool> AdvancedStartDelayedOnGameLaunch { get => field ??= CreateProperty(SettingKeys.LaunchAdvancedStartDelayedOnGameLaunch, false); }

    public bool UsesExternalFpsUnlocker
    {
        get => FpsUnlockerStateFormatter.ShouldUseExternalFpsUnlocker(IsSetTargetFrameRateEnabled.Value);
    }

    public ImmutableArray<string> EnabledLegacyIslandFeatures
    {
        get => FpsUnlockerStateFormatter.GetEnabledLegacyIslandFeatures(
            isIslandEnabled: IsIslandEnabled.Value,
            isSetFieldOfViewEnabled: IsSetFieldOfViewEnabled.Value,
            disablePlayerPerspective: DisablePlayerPerspective.Value,
            disablePlayerDiveMosaic: DisablePlayerDiveMosaic.Value,
            disableFog: DisableFog.Value,
            removeOpenTeamProgress: RemoveOpenTeamProgress.Value,
            hideQuestBanner: HideQuestBanner.Value,
            disableEventCameraMove: DisableEventCameraMove.Value,
            disableShowDamageText: DisableShowDamageText.Value,
            redirectCombineEntry: RedirectCombineEntry.Value,
            displayPaimon: DisplayPaimon.Value,
            hideGrass: HideGrass.Value,
            debugMode: DebugMode.Value,
            hidePlayerInfo: HidePlayerInfo.Value,
            usingTouchScreen: UsingTouchScreen.Value,
            forceUsingTouchScreen: LocalSetting.Get(SettingKeys.LaunchForceUsingTouchScreen, false),
            gamepadHotSwitchEnabled: GamepadHotSwitchEnabled.Value,
            enableInLevelClockPageSpeedUp: EnableInLevelClockPageSpeedUp.Value,
            weakMapCheck: WeakMapCheck.Value,
            fastSkipTalk: FastSkipTalk.Value,
            redirectCatherine: RedirectCatherine.Value,
            legacyPaimonMenu: LegacyPaimonMenu.Value);
    }

    public ImmutableArray<string> EnabledOpenIslandFeatures
    {
        get => FufuIslandConfigFormatter.GetEnabledSupportedFeatures(
            isIslandEnabled: IsIslandEnabled.Value,
            isSetFieldOfViewEnabled: IsSetFieldOfViewEnabled.Value,
            disablePlayerPerspective: DisablePlayerPerspective.Value,
            disablePlayerDiveMosaic: DisablePlayerDiveMosaic.Value,
            disableFog: DisableFog.Value,
            removeOpenTeamProgress: RemoveOpenTeamProgress.Value,
            hideQuestBanner: HideQuestBanner.Value,
            disableEventCameraMove: DisableEventCameraMove.Value,
            disableShowDamageText: DisableShowDamageText.Value,
            redirectCombineEntry: RedirectCombineEntry.Value,
            displayPaimon: DisplayPaimon.Value,
            hideGrass: HideGrass.Value,
            debugMode: DebugMode.Value,
            hidePlayerInfo: HidePlayerInfo.Value,
            usingTouchScreen: UsingTouchScreen.Value,
            forceUsingTouchScreen: LocalSetting.Get(SettingKeys.LaunchForceUsingTouchScreen, false),
            enableInLevelClockPageSpeedUp: EnableInLevelClockPageSpeedUp.Value,
            weakMapCheck: WeakMapCheck.Value,
            resinListItemId000106Allowed: ResinListItemId000106Allowed.Value,
            resinListItemId000201Allowed: ResinListItemId000201Allowed.Value,
            resinListItemId107009Allowed: ResinListItemId107009Allowed.Value,
            resinListItemId107012Allowed: ResinListItemId107012Allowed.Value,
            resinListItemId220007Allowed: ResinListItemId220007Allowed.Value);
    }

    public ImmutableArray<string> UnsupportedLegacyIslandFeatures
    {
        get => FufuIslandConfigFormatter.GetUnsupportedLegacyFeatures(
            isIslandEnabled: IsIslandEnabled.Value,
            gamepadHotSwitchEnabled: GamepadHotSwitchEnabled.Value,
            fastSkipTalk: FastSkipTalk.Value,
            redirectCatherine: RedirectCatherine.Value,
            legacyPaimonMenu: LegacyPaimonMenu.Value);
    }

    public bool RequiresOpenIslandInjection
    {
        get => EnabledOpenIslandFeatures.Length > 0;
    }

    public bool RequiresLegacyIslandInjection
    {
        get => EnabledLegacyIslandFeatures.Length > 0;
    }

    private IObservableProperty<int> CreateFpsProperty(string key, int defaultValue)
    {
        return CreatePropertyForStructUsingCustom<int>(
            key,
            defaultValue,
            saved => FpsUnlockerStateFormatter.ReadFps(saved, defaultValue),
            static fps => FpsUnlockerStateFormatter.ClampFps(fps).ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    private static ImmutableArray<NameValue<int>> InitializeMonitors()
    {
        ImmutableArray<NameValue<int>>.Builder monitors = ImmutableArray.CreateBuilder<NameValue<int>>();
        try
        {
            // This list can't use foreach
            // https://github.com/microsoft/CsWinRT/issues/747
            IReadOnlyList<DisplayArea> displayAreas = DisplayArea.FindAll();
            for (int i = 0; i < displayAreas.Count; i++)
            {
                DisplayArea displayArea = displayAreas[i];
                int index = i + 1;
                monitors.Add(new($"{displayArea.DisplayId.Value:X8}:{index}", index));
            }
        }
        catch
        {
            monitors.Clear();
        }

        return monitors.ToImmutable();
    }
}
