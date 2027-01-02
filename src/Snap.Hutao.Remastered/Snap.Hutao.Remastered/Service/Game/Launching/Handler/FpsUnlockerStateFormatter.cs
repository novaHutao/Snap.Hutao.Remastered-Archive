// Licensed under the MIT license.

using System.Collections.Immutable;
using System.Globalization;

namespace Snap.Hutao.Remastered.Service.Game.Launching.Handler;

public static class FpsUnlockerStateFormatter
{
    public const int MinFps = 10;
    public const int DefaultFps = 120;
    public const int MaxFps = 240;

    public const int PriorityHigh = 0;
    public const int PriorityAboveNormal = 1;
    public const int PriorityNormal = 2;
    public const int PriorityBelowNormal = 3;
    public const int PriorityIdle = 4;
    public const int DefaultPriority = PriorityNormal;

    public static int ClampPriority(int priority)
    {
        return Math.Clamp(priority, PriorityHigh, PriorityIdle);
    }

    public static int ReadPriority(string? saved, int fallback = DefaultPriority)
    {
        return int.TryParse(saved, NumberStyles.Integer, CultureInfo.InvariantCulture, out int priority)
            ? ClampPriority(priority)
            : ClampPriority(fallback);
    }

    public static string GetPriorityToken(int priority)
    {
        return ClampPriority(priority) switch
        {
            PriorityHigh => "high",
            PriorityAboveNormal => "aboveNormal",
            PriorityNormal => "normal",
            PriorityBelowNormal => "belowNormal",
            PriorityIdle => "idle",
            _ => "normal",
        };
    }

    public static int ClampFps(int fps)
    {
        return Math.Clamp(fps, MinFps, MaxFps);
    }

    public static int ReadFps(string? saved, int fallback)
    {
        return int.TryParse(saved, NumberStyles.Integer, CultureInfo.InvariantCulture, out int fps)
            ? ClampFps(fps)
            : ClampFps(fallback);
    }

    public static bool ShouldUseExternalFpsUnlocker(bool isSetTargetFrameRateEnabled)
    {
        return isSetTargetFrameRateEnabled;
    }

    public static string FormatState(bool enabled, int targetFps, bool bgEnabled, int bgFps, bool stop = false, int? priority = null)
    {
        int clampedTarget = ClampFps(targetFps);
        int clampedBg = ClampFps(bgFps);
        if (priority is { } value)
        {
            string priorityToken = GetPriorityToken(value);
            return string.Create(
                CultureInfo.InvariantCulture,
                $"enabled={(enabled ? 1 : 0)}\ntargetFps={clampedTarget}\nbgEnabled={(bgEnabled ? 1 : 0)}\nbgFps={clampedBg}\nstop={(stop ? 1 : 0)}\npriority={priorityToken}\n");
        }

        return string.Create(
            CultureInfo.InvariantCulture,
            $"enabled={(enabled ? 1 : 0)}\ntargetFps={clampedTarget}\nbgEnabled={(bgEnabled ? 1 : 0)}\nbgFps={clampedBg}\nstop={(stop ? 1 : 0)}\n");
    }

    public static ImmutableArray<string> GetEnabledLegacyIslandFeatures(
        bool isIslandEnabled,
        bool isSetFieldOfViewEnabled,
        bool disablePlayerPerspective,
        bool disablePlayerDiveMosaic,
        bool disableFog,
        bool removeOpenTeamProgress,
        bool hideQuestBanner,
        bool disableEventCameraMove,
        bool disableShowDamageText,
        bool redirectCombineEntry,
        bool displayPaimon,
        bool hideGrass,
        bool debugMode,
        bool hidePlayerInfo,
        bool usingTouchScreen,
        bool forceUsingTouchScreen,
        bool gamepadHotSwitchEnabled,
        bool enableInLevelClockPageSpeedUp,
        bool weakMapCheck,
        bool fastSkipTalk,
        bool redirectCatherine,
        bool legacyPaimonMenu)
    {
        if (!isIslandEnabled)
        {
            return [];
        }

        ImmutableArray<string>.Builder features = ImmutableArray.CreateBuilder<string>();
        if (isSetFieldOfViewEnabled) features.Add("自定义视野 (FOV)");
        if (disablePlayerPerspective) features.Add("禁用角色虚化");
        if (disablePlayerDiveMosaic) features.Add("禁用潜水透明化");
        if (disableFog) features.Add("禁用雾效");
        if (removeOpenTeamProgress) features.Add("去除队伍配置进度条");
        if (hideQuestBanner) features.Add("隐藏任务横幅");
        if (disableEventCameraMove) features.Add("禁用镜头自动移动");
        if (disableShowDamageText) features.Add("隐藏伤害数字");
        if (redirectCombineEntry) features.Add("快捷合成台");
        if (displayPaimon) features.Add("常驻显示派蒙");
        if (hideGrass) features.Add("隐藏草丛");
        if (debugMode) features.Add("调试模式");
        if (hidePlayerInfo) features.Add("隐藏玩家信息");
        if (usingTouchScreen) features.Add("触屏模式");
        if (forceUsingTouchScreen) features.Add("强制触屏模式");
        if (gamepadHotSwitchEnabled) features.Add("手柄热切换");
        if (enableInLevelClockPageSpeedUp) features.Add("游戏内时间加速");
        if (weakMapCheck) features.Add("弱地图校验");
        if (fastSkipTalk) features.Add("快速跳过对话");
        if (redirectCatherine) features.Add("快捷凯瑟琳");
        if (legacyPaimonMenu) features.Add("旧版派蒙菜单");
        return features.ToImmutable();
    }

    public static bool RequiresLegacyIslandInjection(
        bool isIslandEnabled,
        bool isSetFieldOfViewEnabled,
        bool disablePlayerPerspective,
        bool disablePlayerDiveMosaic,
        bool disableFog,
        bool removeOpenTeamProgress,
        bool hideQuestBanner,
        bool disableEventCameraMove,
        bool disableShowDamageText,
        bool redirectCombineEntry,
        bool displayPaimon,
        bool hideGrass,
        bool debugMode,
        bool hidePlayerInfo,
        bool usingTouchScreen,
        bool forceUsingTouchScreen,
        bool gamepadHotSwitchEnabled,
        bool enableInLevelClockPageSpeedUp,
        bool weakMapCheck,
        bool fastSkipTalk,
        bool redirectCatherine,
        bool legacyPaimonMenu)
    {
        return GetEnabledLegacyIslandFeatures(
            isIslandEnabled,
            isSetFieldOfViewEnabled,
            disablePlayerPerspective,
            disablePlayerDiveMosaic,
            disableFog,
            removeOpenTeamProgress,
            hideQuestBanner,
            disableEventCameraMove,
            disableShowDamageText,
            redirectCombineEntry,
            displayPaimon,
            hideGrass,
            debugMode,
            hidePlayerInfo,
            usingTouchScreen,
            forceUsingTouchScreen,
            gamepadHotSwitchEnabled,
            enableInLevelClockPageSpeedUp,
            weakMapCheck,
            fastSkipTalk,
            redirectCatherine,
            legacyPaimonMenu).Length > 0;
    }
}
