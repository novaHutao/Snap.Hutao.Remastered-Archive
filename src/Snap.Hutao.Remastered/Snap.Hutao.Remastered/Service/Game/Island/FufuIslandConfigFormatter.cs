// Licensed under the MIT license.

using System.Collections.Immutable;
using System.Globalization;
using System.Text;

namespace Snap.Hutao.Remastered.Service.Game.Island;

public readonly record struct FufuIslandOptionsSnapshot(
    bool IsIslandEnabled,
    bool IsSetFieldOfViewEnabled,
    float TargetFov,
    bool DisablePlayerPerspective,
    bool DisablePlayerDiveMosaic,
    bool DisableFog,
    bool RemoveOpenTeamProgress,
    bool EnableInLevelClockPageSpeedUp,
    bool HideQuestBanner,
    bool DisableEventCameraMove,
    bool DisableShowDamageText,
    bool UsingTouchScreen,
    bool RedirectCombineEntry,
    int CombineMenuHotkey,
    bool WeakMapCheck,
    bool ResinListItemId000106Allowed,
    bool ResinListItemId000201Allowed,
    bool ResinListItemId107009Allowed,
    bool ResinListItemId107012Allowed,
    bool ResinListItemId220007Allowed,
    bool DisplayPaimon,
    bool HideGrass,
    bool DebugMode,
    bool HidePlayerInfo);

/// <summary>
/// Pure helper translating Snap.Hutao launch injection options into LOKOP10/FufuLauncher.UnlockerIsland-Lite
/// config.ini payloads and launch request descriptors, strictly keeping FPS/VSync owned by genshin-fps-unlock.
/// </summary>
public static class FufuIslandConfigFormatter
{
    public const string FolderName = "UnlockerIsland";
    public const string DllFileName = "FufuLauncher.UnlockerIsland.dll";
    public const string LauncherFileName = "Snap.Hutao.IslandLauncher.exe";
    public const string LicenseFileName = "LICENSE-FufuLauncher.UnlockerIsland-Lite.txt";
    public const string ConfigFileName = "config.ini";

    public static ImmutableArray<string> GetEnabledSupportedFeatures(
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
        bool enableInLevelClockPageSpeedUp,
        bool weakMapCheck,
        bool resinListItemId000106Allowed = true,
        bool resinListItemId000201Allowed = true,
        bool resinListItemId107009Allowed = true,
        bool resinListItemId107012Allowed = true,
        bool resinListItemId220007Allowed = true)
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
        if (enableInLevelClockPageSpeedUp) features.Add("游戏内时间加速");
        if (weakMapCheck) features.Add("允许在秘境中打开地图");
        if (!resinListItemId000106Allowed
            || !resinListItemId000201Allowed
            || !resinListItemId107009Allowed
            || !resinListItemId107012Allowed
            || !resinListItemId220007Allowed)
        {
            features.Add("树脂补充选项过滤");
        }

        return features.ToImmutable();
    }

    public static ImmutableArray<string> GetUnsupportedLegacyFeatures(
        bool isIslandEnabled,
        bool gamepadHotSwitchEnabled,
        bool fastSkipTalk,
        bool redirectCatherine,
        bool legacyPaimonMenu)
    {
        if (!isIslandEnabled)
        {
            return [];
        }

        ImmutableArray<string>.Builder features = ImmutableArray.CreateBuilder<string>();
        if (gamepadHotSwitchEnabled) features.Add("手柄热切换");
        if (fastSkipTalk) features.Add("移除对话跳过冷却");
        if (redirectCatherine) features.Add("凯瑟琳重定向");
        if (legacyPaimonMenu) features.Add("旧版派蒙菜单");
        return features.ToImmutable();
    }

    public static bool RequiresOpenIslandInjection(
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
        bool enableInLevelClockPageSpeedUp,
        bool weakMapCheck,
        bool resinListItemId000106Allowed = true,
        bool resinListItemId000201Allowed = true,
        bool resinListItemId107009Allowed = true,
        bool resinListItemId107012Allowed = true,
        bool resinListItemId220007Allowed = true)
    {
        return GetEnabledSupportedFeatures(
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
            enableInLevelClockPageSpeedUp,
            weakMapCheck,
            resinListItemId000106Allowed,
            resinListItemId000201Allowed,
            resinListItemId107009Allowed,
            resinListItemId107012Allowed,
            resinListItemId220007Allowed).Length > 0;
    }

    public static string FormatConfig(in FufuIslandOptionsSnapshot snapshot)
    {
        bool active = snapshot.IsIslandEnabled;
        float clampedFov = float.IsFinite(snapshot.TargetFov)
            ? Math.Clamp(snapshot.TargetFov, 1f, 120f)
            : 45f;
        int craftKey = active && snapshot.RedirectCombineEntry && snapshot.CombineMenuHotkey > 0 && snapshot.CombineMenuHotkey < 256
            ? snapshot.CombineMenuHotkey
            : 0;

        StringBuilder sb = new(1024);
        // Frame-rate unlocking and VSync remain exclusively managed by genshin-fps-unlock (GFU).
        AppendInt(sb, "FpsUnlock", 0);
        AppendInt(sb, "VSync", 0);
        AppendInt(sb, "PreventDetectionPopup", 0);
        AppendInt(sb, "TargetFps", 60);

        AppendBool(sb, "DebugConsole", active && snapshot.DebugMode);
        AppendInt(sb, "DumpOffsets", 0);
        // Disable VK_HOME reload shortcut; config.ini is automatically hot-reloaded on file write.
        AppendInt(sb, "ToggleKey", 0);

        AppendBool(sb, "FovUnlock", active && snapshot.IsSetFieldOfViewEnabled);
        AppendFloat(sb, "FovValue", clampedFov);
        AppendInt(sb, "FovLimitCheck", 1);

        AppendBool(sb, "DisableFog", active && snapshot.DisableFog);
        AppendBool(sb, "DisableCharFade", active && snapshot.DisablePlayerPerspective);
        AppendBool(sb, "DisableUnderwaterMask", active && snapshot.DisablePlayerDiveMosaic);
        AppendBool(sb, "RemoveTeamAnim", active && snapshot.RemoveOpenTeamProgress);
        AppendBool(sb, "ClockSpeedup", active && snapshot.EnableInLevelClockPageSpeedUp);
        AppendBool(sb, "HideQuestBanner", active && snapshot.HideQuestBanner);
        AppendBool(sb, "DisableCameraMove", active && snapshot.DisableEventCameraMove);
        AppendBool(sb, "DisableDamageText", active && snapshot.DisableShowDamageText);
        AppendBool(sb, "TouchScreen", active && snapshot.UsingTouchScreen);
        AppendBool(sb, "RedirectCraft", active && snapshot.RedirectCombineEntry);
        AppendInt(sb, "CraftKey", craftKey);
        AppendBool(sb, "EnableDomainMap", active && snapshot.WeakMapCheck);
        AppendBool(sb, "EnablePaimonFollow", active && snapshot.DisplayPaimon);
        AppendBool(sb, "HideGrass", active && snapshot.HideGrass);
        AppendInt(sb, "HideGrassIndiscriminate", 0);

        AppendBool(sb, "HideUID", active && snapshot.HidePlayerInfo);
        AppendBool(sb, "HideProfileUID", active && snapshot.HidePlayerInfo);
        AppendBool(sb, "HideProfileBirthday", active && snapshot.HidePlayerInfo);
        AppendInt(sb, "HideMainUI", 0);

        AppendBool(sb, "ResinItem000106", !active || snapshot.ResinListItemId000106Allowed);
        AppendBool(sb, "ResinItem000201", !active || snapshot.ResinListItemId000201Allowed);
        AppendBool(sb, "ResinItem107009", !active || snapshot.ResinListItemId107009Allowed);
        AppendBool(sb, "ResinItem107012", !active || snapshot.ResinListItemId107012Allowed);
        AppendBool(sb, "ResinItem220007", !active || snapshot.ResinListItemId220007Allowed);

        // Explicitly disable extra FufuLauncher toggles not exposed in Snap.Hutao UI.
        AppendInt(sb, "EnableAntiCensor", 0);
        AppendInt(sb, "EnableCustomTitle", 0);
        AppendInt(sb, "UseSystemCursor", 0);
        AppendInt(sb, "DisableCameraSmooth", 0);
        AppendInt(sb, "DisableCameraBlend", 0);
        AppendInt(sb, "DisableCameraCollision", 0);
        AppendInt(sb, "EnableCameraDistance", 0);
        AppendInt(sb, "EnableCameraOffset", 0);
        AppendInt(sb, "CameraOffsetKey", 0);
        AppendInt(sb, "AutoCook", 0);
        AppendInt(sb, "AutoCookKey", 0);
        AppendInt(sb, "AutoExpedition", 0);
        AppendInt(sb, "AutoExpeditionKey", 0);
        AppendInt(sb, "EnableRainbowDamage", 0);
        AppendInt(sb, "LowRenderScale", 0);
        AppendInt(sb, "EnableFreeCam", 0);
        AppendInt(sb, "FreeCamKey", 0);
        AppendInt(sb, "FreeCamLockKey", 0);
        AppendInt(sb, "EnableVolumetricCloud", 0);
        AppendInt(sb, "EnableTransparentJitter", 0);

        return sb.ToString();
    }

    public static string FormatLaunchRequest(string gamePath, string workDir, string commandLine, IReadOnlyList<string> dllPaths)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gamePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(workDir);
        ArgumentNullException.ThrowIfNull(dllPaths);

        StringBuilder sb = new();
        sb.Append("game=").Append(SanitizeSingleLine(gamePath)).Append('\n');
        sb.Append("workdir=").Append(SanitizeSingleLine(workDir)).Append('\n');
        sb.Append("args=").Append(SanitizeSingleLine(commandLine ?? string.Empty)).Append('\n');
        foreach (string dll in dllPaths)
        {
            if (!string.IsNullOrWhiteSpace(dll))
            {
                sb.Append("dll=").Append(SanitizeSingleLine(dll)).Append('\n');
            }
        }

        return sb.ToString();
    }

    private static string SanitizeSingleLine(string value)
    {
        return value.Replace("\r", string.Empty, StringComparison.Ordinal).Replace("\n", string.Empty, StringComparison.Ordinal);
    }

    private static void AppendBool(StringBuilder sb, string section, bool value)
    {
        AppendInt(sb, section, value ? 1 : 0);
    }

    private static void AppendInt(StringBuilder sb, string section, int value)
    {
        sb.Append('[').Append(section).Append("]\r\nValue=").Append(value.ToString(CultureInfo.InvariantCulture)).Append("\r\n\r\n");
    }

    private static void AppendFloat(StringBuilder sb, string section, float value)
    {
        sb.Append('[').Append(section).Append("]\r\nValue=").Append(value.ToString("0.##", CultureInfo.InvariantCulture)).Append("\r\n\r\n");
    }
}
