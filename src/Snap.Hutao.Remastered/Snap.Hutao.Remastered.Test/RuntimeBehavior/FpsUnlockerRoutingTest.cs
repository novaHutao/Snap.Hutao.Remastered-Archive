// Licensed under the MIT license.

using Snap.Hutao.Remastered.Service.Game.Launching.Handler;

namespace Snap.Hutao.Remastered.Test.RuntimeBehavior;

[TestClass]
public sealed class FpsUnlockerRoutingTest
{
    [TestMethod]
    public void ClampFpsRespectsPortableBounds()
    {
        Assert.AreEqual(10, FpsUnlockerStateFormatter.ClampFps(0));
        Assert.AreEqual(10, FpsUnlockerStateFormatter.ClampFps(3));
        Assert.AreEqual(120, FpsUnlockerStateFormatter.ClampFps(120));
        Assert.AreEqual(240, FpsUnlockerStateFormatter.ClampFps(2000));
    }

    [TestMethod]
    public void FormatStateProducesStableKeyValuePayload()
    {
        string state = FpsUnlockerStateFormatter.FormatState(enabled: true, targetFps: 144, bgEnabled: true, bgFps: 5, stop: false);
        Assert.AreEqual("enabled=1\ntargetFps=144\nbgEnabled=1\nbgFps=10\nstop=0\n", state);

        string stopState = FpsUnlockerStateFormatter.FormatState(enabled: false, targetFps: 60, bgEnabled: false, bgFps: 60, stop: true);
        Assert.AreEqual("enabled=0\ntargetFps=60\nbgEnabled=0\nbgFps=60\nstop=1\n", stopState);

        string withPriority = FpsUnlockerStateFormatter.FormatState(enabled: true, targetFps: 120, bgEnabled: false, bgFps: 10, stop: false, priority: FpsUnlockerStateFormatter.PriorityAboveNormal);
        Assert.AreEqual("enabled=1\ntargetFps=120\nbgEnabled=0\nbgFps=10\nstop=0\npriority=aboveNormal\n", withPriority);

        string clampedHigh = FpsUnlockerStateFormatter.FormatState(enabled: true, targetFps: 120, bgEnabled: false, bgFps: 10, stop: false, priority: -10);
        Assert.AreEqual("enabled=1\ntargetFps=120\nbgEnabled=0\nbgFps=10\nstop=0\npriority=high\n", clampedHigh);

        string clampedIdle = FpsUnlockerStateFormatter.FormatState(enabled: true, targetFps: 120, bgEnabled: false, bgFps: 10, stop: false, priority: 99);
        Assert.AreEqual("enabled=1\ntargetFps=120\nbgEnabled=0\nbgFps=10\nstop=0\npriority=idle\n", clampedIdle);
    }

    [TestMethod]
    public void PriorityHelpersClampAndParseSafely()
    {
        Assert.AreEqual(FpsUnlockerStateFormatter.PriorityNormal, FpsUnlockerStateFormatter.ReadPriority(null));
        Assert.AreEqual(FpsUnlockerStateFormatter.PriorityNormal, FpsUnlockerStateFormatter.ReadPriority("bad"));
        Assert.AreEqual(FpsUnlockerStateFormatter.PriorityHigh, FpsUnlockerStateFormatter.ReadPriority("-2"));
        Assert.AreEqual(FpsUnlockerStateFormatter.PriorityIdle, FpsUnlockerStateFormatter.ReadPriority("9"));
        Assert.AreEqual("normal", FpsUnlockerStateFormatter.GetPriorityToken(FpsUnlockerStateFormatter.PriorityNormal));
    }

    [TestMethod]
    public void ExternalFpsUnlockerActivationIsIndependentOfIslandMasterSwitch()
    {
        Assert.IsTrue(FpsUnlockerStateFormatter.ShouldUseExternalFpsUnlocker(isSetTargetFrameRateEnabled: true));
        Assert.IsFalse(FpsUnlockerStateFormatter.ShouldUseExternalFpsUnlocker(isSetTargetFrameRateEnabled: false));

        // Even when Island master switch is OFF, enabling FPS unlock must activate GFU
        // while keeping Fufu/Legacy Island injection strictly disabled.
        bool requiresIslandWhenMasterOff = FpsUnlockerStateFormatter.RequiresLegacyIslandInjection(
            isIslandEnabled: false,
            isSetFieldOfViewEnabled: true,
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
            gamepadHotSwitchEnabled: false,
            enableInLevelClockPageSpeedUp: false,
            weakMapCheck: false,
            fastSkipTalk: false,
            redirectCatherine: false,
            legacyPaimonMenu: false);

        Assert.IsTrue(FpsUnlockerStateFormatter.ShouldUseExternalFpsUnlocker(true));
        Assert.IsFalse(requiresIslandWhenMasterOff);
    }

    [TestMethod]
    public void FpsOnlyConfigurationDoesNotRequireLegacyIslandInjection()
    {
        bool requiresLegacy = FpsUnlockerStateFormatter.RequiresLegacyIslandInjection(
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
            gamepadHotSwitchEnabled: false,
            enableInLevelClockPageSpeedUp: false,
            weakMapCheck: false,
            fastSkipTalk: false,
            redirectCatherine: false,
            legacyPaimonMenu: false);

        Assert.IsFalse(requiresLegacy);
    }

    [TestMethod]
    public void EnablingAnyNonFpsOptionRequiresLegacyIslandInjection()
    {
        bool requiresLegacyWithFov = FpsUnlockerStateFormatter.RequiresLegacyIslandInjection(
            isIslandEnabled: true,
            isSetFieldOfViewEnabled: true,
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
            gamepadHotSwitchEnabled: false,
            enableInLevelClockPageSpeedUp: false,
            weakMapCheck: false,
            fastSkipTalk: false,
            redirectCatherine: false,
            legacyPaimonMenu: false);

        Assert.IsTrue(requiresLegacyWithFov);

        bool islandDisabled = FpsUnlockerStateFormatter.RequiresLegacyIslandInjection(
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
            gamepadHotSwitchEnabled: true,
            enableInLevelClockPageSpeedUp: true,
            weakMapCheck: true,
            fastSkipTalk: true,
            redirectCatherine: true,
            legacyPaimonMenu: true);

        Assert.IsFalse(islandDisabled);
    }

    [TestMethod]
    public void GetEnabledLegacyIslandFeaturesReportsExactChineseNames()
    {
        System.Collections.Immutable.ImmutableArray<string> none = FpsUnlockerStateFormatter.GetEnabledLegacyIslandFeatures(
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
            gamepadHotSwitchEnabled: false,
            enableInLevelClockPageSpeedUp: false,
            weakMapCheck: false,
            fastSkipTalk: false,
            redirectCatherine: false,
            legacyPaimonMenu: false);
        Assert.AreEqual(0, none.Length);

        System.Collections.Immutable.ImmutableArray<string> disabledMaster = FpsUnlockerStateFormatter.GetEnabledLegacyIslandFeatures(
            isIslandEnabled: false,
            isSetFieldOfViewEnabled: true,
            disablePlayerPerspective: true,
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
            gamepadHotSwitchEnabled: false,
            enableInLevelClockPageSpeedUp: false,
            weakMapCheck: false,
            fastSkipTalk: true,
            redirectCatherine: false,
            legacyPaimonMenu: false);
        Assert.AreEqual(0, disabledMaster.Length);

        System.Collections.Immutable.ImmutableArray<string> enabled = FpsUnlockerStateFormatter.GetEnabledLegacyIslandFeatures(
            isIslandEnabled: true,
            isSetFieldOfViewEnabled: true,
            disablePlayerPerspective: true,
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
            gamepadHotSwitchEnabled: false,
            enableInLevelClockPageSpeedUp: false,
            weakMapCheck: false,
            fastSkipTalk: true,
            redirectCatherine: false,
            legacyPaimonMenu: false);
        Assert.AreEqual(3, enabled.Length);
        Assert.AreEqual("自定义视野 (FOV)", enabled[0]);
        Assert.AreEqual("禁用角色虚化", enabled[1]);
        Assert.AreEqual("快速跳过对话", enabled[2]);
    }
}
