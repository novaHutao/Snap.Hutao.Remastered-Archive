// Licensed under the MIT license.

using Snap.Hutao.Remastered.Service.Game.Island;
using System.Collections.Immutable;

namespace Snap.Hutao.Remastered.Test.RuntimeBehavior;

[TestClass]
public sealed class FufuIslandAdapterTest
{
    private static FufuIslandOptionsSnapshot CreateDefaultSnapshot(bool isIslandEnabled = true) => new(
        IsIslandEnabled: isIslandEnabled,
        IsSetFieldOfViewEnabled: false,
        TargetFov: 45f,
        DisablePlayerPerspective: false,
        DisablePlayerDiveMosaic: false,
        DisableFog: false,
        RemoveOpenTeamProgress: false,
        EnableInLevelClockPageSpeedUp: false,
        HideQuestBanner: false,
        DisableEventCameraMove: false,
        DisableShowDamageText: false,
        UsingTouchScreen: false,
        RedirectCombineEntry: false,
        CombineMenuHotkey: 0,
        WeakMapCheck: false,
        ResinListItemId000106Allowed: true,
        ResinListItemId000201Allowed: true,
        ResinListItemId107009Allowed: true,
        ResinListItemId107012Allowed: true,
        ResinListItemId220007Allowed: true,
        DisplayPaimon: false,
        HideGrass: false,
        DebugMode: false,
        HidePlayerInfo: false);

    [TestMethod]
    public void FpsOnlyOrDisabledMasterDoesNotRequireOpenIslandInjection()
    {
        bool fpsOnly = FufuIslandConfigFormatter.RequiresOpenIslandInjection(
            isIslandEnabled: true,
            isSetFieldOfViewEnabled: false,
            disablePlayerPerspective: false,
            disablePlayerDiveMosaic: false,
            disableFog: false,
            removeOpenTeamProgress: false,
            hideQuestBanner: false,
            disableEventCameraMove: false,
            disableShowDamageText: false,
            redirectCombineEntry: false,
            displayPaimon: false,
            hideGrass: false,
            debugMode: false,
            hidePlayerInfo: false,
            usingTouchScreen: false,
            forceUsingTouchScreen: false,
            enableInLevelClockPageSpeedUp: false,
            weakMapCheck: false);
        Assert.IsFalse(fpsOnly);

        bool masterOff = FufuIslandConfigFormatter.RequiresOpenIslandInjection(
            isIslandEnabled: false,
            isSetFieldOfViewEnabled: true,
            disablePlayerPerspective: true,
            disablePlayerDiveMosaic: true,
            disableFog: true,
            removeOpenTeamProgress: true,
            hideQuestBanner: true,
            disableEventCameraMove: true,
            disableShowDamageText: true,
            redirectCombineEntry: true,
            displayPaimon: true,
            hideGrass: true,
            debugMode: true,
            hidePlayerInfo: true,
            usingTouchScreen: true,
            forceUsingTouchScreen: true,
            enableInLevelClockPageSpeedUp: true,
            weakMapCheck: true,
            resinListItemId000201Allowed: false);
        Assert.IsFalse(masterOff);
    }

    [TestMethod]
    public void SupportedOptionsAndResinFilterTriggerOpenIslandInjection()
    {
        ImmutableArray<string> features = FufuIslandConfigFormatter.GetEnabledSupportedFeatures(
            isIslandEnabled: true,
            isSetFieldOfViewEnabled: true,
            disablePlayerPerspective: false,
            disablePlayerDiveMosaic: true,
            disableFog: true,
            removeOpenTeamProgress: false,
            hideQuestBanner: false,
            disableEventCameraMove: false,
            disableShowDamageText: false,
            redirectCombineEntry: false,
            displayPaimon: false,
            hideGrass: false,
            debugMode: false,
            hidePlayerInfo: false,
            usingTouchScreen: false,
            forceUsingTouchScreen: false,
            enableInLevelClockPageSpeedUp: false,
            weakMapCheck: true,
            resinListItemId000201Allowed: false);

        CollectionAssert.AreEqual(
            new[] { "自定义视野 (FOV)", "禁用潜水透明化", "禁用雾效", "允许在秘境中打开地图", "树脂补充选项过滤" },
            features.ToArray());

        bool resinOnly = FufuIslandConfigFormatter.RequiresOpenIslandInjection(
            isIslandEnabled: true,
            isSetFieldOfViewEnabled: false,
            disablePlayerPerspective: false,
            disablePlayerDiveMosaic: false,
            disableFog: false,
            removeOpenTeamProgress: false,
            hideQuestBanner: false,
            disableEventCameraMove: false,
            disableShowDamageText: false,
            redirectCombineEntry: false,
            displayPaimon: false,
            hideGrass: false,
            debugMode: false,
            hidePlayerInfo: false,
            usingTouchScreen: false,
            forceUsingTouchScreen: false,
            enableInLevelClockPageSpeedUp: false,
            weakMapCheck: false,
            resinListItemId107009Allowed: false);
        Assert.IsTrue(resinOnly);
    }

    [TestMethod]
    public void UnsupportedLegacyFeaturesAreReportedSeparately()
    {
        ImmutableArray<string> noneWhenDisabled = FufuIslandConfigFormatter.GetUnsupportedLegacyFeatures(
            isIslandEnabled: false,
            gamepadHotSwitchEnabled: true,
            fastSkipTalk: true,
            redirectCatherine: true,
            legacyPaimonMenu: true);
        Assert.AreEqual(0, noneWhenDisabled.Length);

        ImmutableArray<string> enabled = FufuIslandConfigFormatter.GetUnsupportedLegacyFeatures(
            isIslandEnabled: true,
            gamepadHotSwitchEnabled: true,
            fastSkipTalk: false,
            redirectCatherine: true,
            legacyPaimonMenu: true);
        CollectionAssert.AreEqual(
            new[] { "手柄热切换", "凯瑟琳重定向", "旧版派蒙菜单" },
            enabled.ToArray());
    }

    [TestMethod]
    public void FormatConfigAlwaysKeepsFpsAndVsyncDisabledForGfuCoexistence()
    {
        FufuIslandOptionsSnapshot snapshot = CreateDefaultSnapshot(isIslandEnabled: true) with
        {
            IsSetFieldOfViewEnabled = true,
            TargetFov = 75.5f,
            DisablePlayerPerspective = true,
            DisablePlayerDiveMosaic = true,
            DisableFog = true,
            RemoveOpenTeamProgress = true,
            EnableInLevelClockPageSpeedUp = true,
            HideQuestBanner = true,
            DisableEventCameraMove = true,
            DisableShowDamageText = true,
            UsingTouchScreen = true,
            RedirectCombineEntry = true,
            CombineMenuHotkey = 0x76, // VK_F7
            WeakMapCheck = true,
            ResinListItemId000201Allowed = false,
            DisplayPaimon = true,
            HideGrass = true,
            DebugMode = true,
            HidePlayerInfo = true,
        };

        string ini = FufuIslandConfigFormatter.FormatConfig(in snapshot);

        // Strict GFU exclusivity invariants
        StringAssert.Contains(ini, "[FpsUnlock]\r\nValue=0\r\n");
        StringAssert.Contains(ini, "[VSync]\r\nValue=0\r\n");
        StringAssert.Contains(ini, "[PreventDetectionPopup]\r\nValue=0\r\n");
        StringAssert.Contains(ini, "[ToggleKey]\r\nValue=0\r\n");

        // All mapped features
        StringAssert.Contains(ini, "[FovUnlock]\r\nValue=1\r\n");
        StringAssert.Contains(ini, "[FovValue]\r\nValue=75.5\r\n");
        StringAssert.Contains(ini, "[DisableCharFade]\r\nValue=1\r\n");
        StringAssert.Contains(ini, "[DisableUnderwaterMask]\r\nValue=1\r\n");
        StringAssert.Contains(ini, "[DisableFog]\r\nValue=1\r\n");
        StringAssert.Contains(ini, "[RemoveTeamAnim]\r\nValue=1\r\n");
        StringAssert.Contains(ini, "[ClockSpeedup]\r\nValue=1\r\n");
        StringAssert.Contains(ini, "[HideQuestBanner]\r\nValue=1\r\n");
        StringAssert.Contains(ini, "[DisableCameraMove]\r\nValue=1\r\n");
        StringAssert.Contains(ini, "[DisableDamageText]\r\nValue=1\r\n");
        StringAssert.Contains(ini, "[TouchScreen]\r\nValue=1\r\n");
        StringAssert.Contains(ini, "[RedirectCraft]\r\nValue=1\r\n");
        StringAssert.Contains(ini, "[CraftKey]\r\nValue=118\r\n");
        StringAssert.Contains(ini, "[EnableDomainMap]\r\nValue=1\r\n");
        StringAssert.Contains(ini, "[EnablePaimonFollow]\r\nValue=1\r\n");
        StringAssert.Contains(ini, "[HideGrass]\r\nValue=1\r\n");
        StringAssert.Contains(ini, "[DebugConsole]\r\nValue=1\r\n");
        StringAssert.Contains(ini, "[HideUID]\r\nValue=1\r\n");
        StringAssert.Contains(ini, "[HideProfileUID]\r\nValue=1\r\n");
        StringAssert.Contains(ini, "[HideProfileBirthday]\r\nValue=1\r\n");
        StringAssert.Contains(ini, "[ResinItem000106]\r\nValue=1\r\n");
        StringAssert.Contains(ini, "[ResinItem000201]\r\nValue=0\r\n");
        StringAssert.Contains(ini, "[ResinItem107009]\r\nValue=1\r\n");
        StringAssert.Contains(ini, "[ResinItem107012]\r\nValue=1\r\n");
        StringAssert.Contains(ini, "[ResinItem220007]\r\nValue=1\r\n");
    }

    [TestMethod]
    public void FormatConfigDisablesAllTogglesWhenMasterSwitchIsOff()
    {
        FufuIslandOptionsSnapshot snapshot = CreateDefaultSnapshot(isIslandEnabled: false) with
        {
            IsSetFieldOfViewEnabled = true,
            DisableFog = true,
            HideQuestBanner = true,
            RedirectCombineEntry = true,
            CombineMenuHotkey = 0x76,
            ResinListItemId000201Allowed = false,
            HidePlayerInfo = true,
        };

        string ini = FufuIslandConfigFormatter.FormatConfig(in snapshot);

        StringAssert.Contains(ini, "[FovUnlock]\r\nValue=0\r\n");
        StringAssert.Contains(ini, "[DisableFog]\r\nValue=0\r\n");
        StringAssert.Contains(ini, "[HideQuestBanner]\r\nValue=0\r\n");
        StringAssert.Contains(ini, "[RedirectCraft]\r\nValue=0\r\n");
        StringAssert.Contains(ini, "[CraftKey]\r\nValue=0\r\n");
        StringAssert.Contains(ini, "[HideUID]\r\nValue=0\r\n");
        StringAssert.Contains(ini, "[ResinItem000201]\r\nValue=1\r\n");
    }

    [TestMethod]
    public void FormatLaunchRequestSanitizesLineBreaksAndIncludesAllDlls()
    {
        string request = FufuIslandConfigFormatter.FormatLaunchRequest(
            "D:\\Games\\YuanShen.exe",
            "D:\\Games",
            "-screen-fullscreen 1\r\n-evil",
            ["D:\\Data\\UnlockerIsland\\FufuLauncher.UnlockerIsland.dll", "D:\\Plugins\\Extra.dll"]);

        string[] lines = request.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.AreEqual(5, lines.Length);
        Assert.AreEqual("game=D:\\Games\\YuanShen.exe", lines[0]);
        Assert.AreEqual("workdir=D:\\Games", lines[1]);
        Assert.AreEqual("args=-screen-fullscreen 1-evil", lines[2]);
        Assert.AreEqual("dll=D:\\Data\\UnlockerIsland\\FufuLauncher.UnlockerIsland.dll", lines[3]);
        Assert.AreEqual("dll=D:\\Plugins\\Extra.dll", lines[4]);
    }
}
