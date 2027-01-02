// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.

using Snap.Hutao.Remastered.Core;
using Snap.Hutao.Remastered.Core.Diagnostics;
using Snap.Hutao.Remastered.Core.ExceptionService;
using Snap.Hutao.Remastered.Core.LifeCycle.InterProcess.FullTrust;
using Snap.Hutao.Remastered.Core.Setting;
using Snap.Hutao.Remastered.Factory.Process;
using Snap.Hutao.Remastered.Service.Game.FileSystem;
using Snap.Hutao.Remastered.Service.Game.Configuration;
using Snap.Hutao.Remastered.Service.Game.ContentDelivery;
using Snap.Hutao.Remastered.Service.Game.Launching;
using Snap.Hutao.Remastered.Service.Game.Launching.Context;
using Snap.Hutao.Remastered.Service.Plugin;
using System.Collections.Immutable;
using System.IO;
using System.IO.MemoryMappedFiles;
using Windows.Devices.Input;

namespace Snap.Hutao.Remastered.Service.Game.Island;

public sealed class GameIslandInterop : IGameIslandInterop
{
    private const string IslandEnvironmentName = "4F3E8543-40F7-4808-82DC-21E48A6037A7";

    private readonly bool resume;

    private string? islandPath;
    private PluginGameLibrary[] gameLibraries = [];
    private int accumulatedBadStateCount;

    public GameIslandInterop(bool resume)
    {
        this.resume = resume;
    }

    public async ValueTask BeforeAsync(BeforeLaunchExecutionContext context)
    {
        if (resume)
        {
            return;
        }

        string enabledFeatures = string.Join("、", context.LaunchOptions.EnabledLegacyIslandFeatures);
        GameInstallationInfo installation = GameInstallationReader.Read(context.FileSystem.GameFilePath, context.FileSystem.GameConfigurationFilePath, context.FileSystem.ScriptVersionFilePath, context.FileSystem.IsExecutableOversea);
        if (installation.HasVersionConflict)
        {
            throw new LaunchGuidanceException(
                "旧版注入无法识别游戏版本",
                "检测到游戏目录中 config.ini 与 ScriptVersion 记录的版本号不一致，无法匹配对应的旧版注入 DLL。\n\n"
                + "解决方式：\n"
                + "1. 请确认游戏已完整更新，或先通过官方启动器修复游戏文件。\n"
                + $"2. 若仅需启动游戏或解锁帧率，请关闭「注入选项」总开关，并在独立的「帧率解锁」页面开启帧率解锁（内置 genshin-fps-unlock，无需开启注入总开关）。");
        }
        if (installation.InstalledVersion is not { } gameVersion)
        {
            throw new LaunchGuidanceException(
                "旧版注入无法读取游戏版本",
                "未能从游戏目录读取到当前游戏版本号，无法匹配对应的旧版注入 DLL。\n\n"
                + "解决方式：\n"
                + "1. 请检查「启动游戏」中的游戏路径是否指向正确的游戏主程序目录。\n"
                + $"2. 若仅需启动游戏或解锁帧率，请关闭「注入选项」总开关，并在独立的「帧率解锁」页面开启帧率解锁（内置 genshin-fps-unlock，无需开启注入总开关）。");
        }
        string repoPath = Path.Combine(HutaoRuntime.GetDataRepositoryDirectory(), "Snap.ContentDelivery");
        string islandName = OfflineContentDelivery.IslandFileName(gameVersion);
        if (OfflineContentDelivery.IsEnabled)
        {
            try
            {
                islandPath = OfflineContentDelivery.RequireFile(islandName);
            }
            catch (FileNotFoundException ex)
            {
                throw CreateMissingIslandGuidance(gameVersion, islandName, enabledFeatures, OfflineContentDelivery.DirectoryPath, ex);
            }
            catch (Exception ex) when (ex is InvalidDataException or InvalidOperationException)
            {
                throw new LaunchGuidanceException(
                    "离线注入快照校验失败",
                    $"检测到已启用旧版注入功能：{enabledFeatures}\n\n"
                    + $"但 App\\OfflineContentDelivery 校验未通过：{ex.Message}\n\n"
                    + "解决方式：\n"
                    + "1. 若仅需启动游戏或解锁帧率，请关闭「注入选项」总开关，并在独立的「帧率解锁」页面开启帧率解锁（内置 genshin-fps-unlock，无需开启注入总开关）。\n"
                    + "2. 如需继续使用旧版注入，请删除损坏的 App\\OfflineContentDelivery 目录后重试自动检测，或使用根目录 Prepare-OfflineContentDelivery.py 重新生成快照。",
                    ex);
            }
        }
        else
        {
            islandPath = Path.Combine(repoPath, islandName);
        }

        // All BeforeAsync handlers run before CreateProcess. Leave the later check
        // as well, in case the module is removed after this preflight.
        if (!File.Exists(islandPath))
        {
            string scanDir = OfflineContentDelivery.IsEnabled ? OfflineContentDelivery.DirectoryPath : repoPath;
            throw CreateMissingIslandGuidance(gameVersion, islandName, enabledFeatures, scanDir, innerException: null);
        }
        // Snapshot only approved active packages, before creating the game process.
        await context.TaskContext.SwitchToMainThreadAsync();
        gameLibraries = context.ServiceProvider.GetRequiredService<PluginService>().GetGameLibrariesForLaunch();
        await context.TaskContext.SwitchToBackgroundAsync();
        foreach (PluginGameLibrary library in gameLibraries)
        {
            using FileStream verified = library.OpenVerified();
        }
    }

    public async ValueTask WaitForExitAsync(LaunchExecutionContext context, CancellationToken token = default)
    {
        MemoryMappedFile file;
        if (resume)
        {
            try
            {
                file = MemoryMappedFile.OpenExisting(IslandEnvironmentName);
            }
            catch (FileNotFoundException)
            {
                // https://github.com/DGP-Studio/Snap.Hutao.Remastered/issues/2540
                // Simply return if the game is running without island injected previously
                return;
            }
        }
        else
        {
            file = MemoryMappedFile.CreateOrOpen(IslandEnvironmentName, 1024);
        }

        using (file)
        {
            using (MemoryMappedViewAccessor accessor = file.CreateViewAccessor())
            {
                nint handle = accessor.SafeMemoryMappedViewHandle.DangerousGetHandle();
                InitializeIslandEnvironment(handle, context.LaunchOptions, context.IsOversea);
                if (!resume)
                {
                    if (context.Process is not FullTrustProcess fullTrustProcess)
                    {
                        throw HutaoException.InvalidOperation("Process is not full trust");
                    }

                    ArgumentException.ThrowIfNullOrEmpty(islandPath);
                    if (!File.Exists(islandPath))
                    {
                        throw HutaoException.InvalidOperation(SH.ServiceGameIslandTargetVersionFileNotExists);
                    }

                    if (OfflineContentDelivery.IsEnabled)
                    {
                        // Recheck the package after preflight, before using its existing module.
                        islandPath = OfflineContentDelivery.RequireFile(Path.GetFileName(islandPath));
                    }
                    fullTrustProcess.LoadLibrary(FullTrustLoadLibraryRequest.Create("Island", islandPath));
                    // Preserve the existing v1 game-library extension point. The approved
                    // package determines the payload; no arbitrary PID/path ABI is exposed.
                    foreach (PluginGameLibrary library in gameLibraries)
                    {
                        using FileStream verified = library.OpenVerified();
                        fullTrustProcess.LoadLibrary(FullTrustLoadLibraryRequest.Create(
                            $"{library.PluginName}::{Path.GetFileName(library.RelativePath)}", library.FullPath));
                    }
                    fullTrustProcess.ResumeMainThread();
                }

                await PeriodicUpdateIslandEnvironmentAsync(context, handle, token).ConfigureAwait(false);
            }
        }
    }

    private static unsafe void InitializeIslandEnvironment(nint handle, LaunchOptions options, bool isOversea)
    {
        IslandEnvironment* pIslandEnvironment = (IslandEnvironment*)handle;

        pIslandEnvironment->IsOversea = isOversea;
        pIslandEnvironment->ProvideOffsets = Win32.Foundation.BOOL.FALSE;

        if (LocalSetting.Get(SettingKeys.LaunchForceUsingTouchScreen, false))
        {
            pIslandEnvironment->UsingTouchScreen = IsIntegratedTouchPresent();
        }
        else
        {
            pIslandEnvironment->UsingTouchScreen = options.UsingTouchScreen.Value;
        }

        UpdateIslandEnvironment(handle, options);
    }

    private static unsafe IslandEnvironmentView UpdateIslandEnvironment(nint handle, LaunchOptions options)
    {
        IslandEnvironment* pIslandEnvironment = (IslandEnvironment*)handle;
        pIslandEnvironment->ProvideOffsets = Win32.Foundation.BOOL.FALSE;

        pIslandEnvironment->EnableSetFieldOfView = options.IsSetFieldOfViewEnabled.Value;
        pIslandEnvironment->FieldOfView = options.TargetFov.Value;
        pIslandEnvironment->DisablePlayerPerspective = options.DisablePlayerPerspective.Value;
        pIslandEnvironment->DisablePlayerDiveMosaic = options.DisablePlayerDiveMosaic.Value;
        pIslandEnvironment->DisableFog = options.DisableFog.Value;
        // Frame-rate unlocking is handled exclusively by the standalone genshin-fps-unlock helper
        // to avoid conflicts and minimize injection risk when only FPS unlock is needed.
        pIslandEnvironment->EnableSetTargetFrameRate = false;
        pIslandEnvironment->TargetFrameRate = 60;
        pIslandEnvironment->RemoveOpenTeamProgress = options.RemoveOpenTeamProgress.Value;
        pIslandEnvironment->HideQuestBanner = options.HideQuestBanner.Value;
        pIslandEnvironment->DisableEventCameraMove = options.DisableEventCameraMove.Value;
        pIslandEnvironment->DisableShowDamageText = options.DisableShowDamageText.Value;
        pIslandEnvironment->RedirectCombineEntry = options.RedirectCombineEntry.Value;
        pIslandEnvironment->ResinListItemId000106Allowed = options.ResinListItemId000106Allowed.Value;
        pIslandEnvironment->ResinListItemId000201Allowed = options.ResinListItemId000201Allowed.Value;
        pIslandEnvironment->ResinListItemId107009Allowed = options.ResinListItemId107009Allowed.Value;
        pIslandEnvironment->ResinListItemId107012Allowed = options.ResinListItemId107012Allowed.Value;
        pIslandEnvironment->ResinListItemId220007Allowed = options.ResinListItemId220007Allowed.Value;
        pIslandEnvironment->DisplayPaimon = options.DisplayPaimon.Value;
        pIslandEnvironment->HideGrass = options.HideGrass.Value;
        pIslandEnvironment->DebugMode = options.DebugMode.Value;
        pIslandEnvironment->HidePlayerInfo = options.HidePlayerInfo.Value;
        pIslandEnvironment->GamepadHotSwitchEnabled = options.GamepadHotSwitchEnabled.Value;
        pIslandEnvironment->EnableInLevelClockPageSpeedUp = options.EnableInLevelClockPageSpeedUp.Value;
        pIslandEnvironment->CombineHotkey = options.CombineMenuHotkey.Value;
        pIslandEnvironment->WeakMapCheck = options.WeakMapCheck.Value;
        pIslandEnvironment->FastSkipTalk = options.FastSkipTalk.Value;
        pIslandEnvironment->RedirectCatherine = options.RedirectCatherine.Value;
        pIslandEnvironment->LegacyPaimonMenu = options.LegacyPaimonMenu.Value;

        return pIslandEnvironment->View;
    }

    private static bool IsIntegratedTouchPresent()
    {
        IReadOnlyList<PointerDevice> devices = PointerDevice.GetPointerDevices();

        // ReSharper disable once ForCanBeConvertedToForeach
        // https://github.com/microsoft/CsWinRT/issues/747
        for (int i = 0; i < devices.Count; i++)
        {
            PointerDevice device = devices[i];
            if (device is { PointerDeviceType: PointerDeviceType.Touch, IsIntegrated: true })
            {
                return true;
            }
        }

        return false;
    }

    private async ValueTask PeriodicUpdateIslandEnvironmentAsync(LaunchExecutionContext context, nint handle, CancellationToken token)
    {
        using (PeriodicTimer timer = new(TimeSpan.FromMilliseconds(500)))
        {
            while (await timer.WaitForNextTickAsync(token).ConfigureAwait(false))
            {
                if (!context.Process.IsRunning)
                {
                    break;
                }

                IslandEnvironmentView view = UpdateIslandEnvironment(handle, context.LaunchOptions);

                if (view.State is IslandState.None or IslandState.Stopped)
                {
                    if (Interlocked.Increment(ref accumulatedBadStateCount) >= 10)
                    {
                        HutaoException.Throw($"UnlockerIsland in bad state for too long, last state: {view.State}");
                    }
                }
                else
                {
                    unsafe
                    {
                        // Size 由 DLL 写入（DLL 侧不再校验 Provider 的大小），这里只由 UI 判断版本是否匹配
                        if (view.State is IslandState.Started && view.Size < sizeof(IslandEnvironment))
                        {
                            HutaoException.Throw("IslandEnvironment size mismatch");
                        }
                    }

                    Interlocked.Exchange(ref accumulatedBadStateCount, 0);
                }
            }
        }
    }

    private static LaunchGuidanceException CreateMissingIslandGuidance(
        Version gameVersion,
        string islandName,
        string enabledFeatures,
        string scanDirectory,
        Exception? innerException)
    {
        ImmutableArray<string> availableVersions = OfflineContentDelivery.ListAvailableIslandVersions(scanDirectory);
        string availableText = availableVersions.Length > 0 ? string.Join("、", availableVersions) : "无";

        return new LaunchGuidanceException(
            $"旧版注入不支持当前游戏版本（v{gameVersion}）",
            $"检测到已启用旧版注入功能：{enabledFeatures}\n\n"
            + $"当前游戏版本需要组件 {islandName}，但本地未找到匹配版本（当前目录已检测到版本：{availableText}）。\n"
            + "注意：原上游已停止公开更新，7.4 及以上版本已无对应旧版 Island DLL；仅「帧率限制解除」会随 genshin-fps-unlock 接力更新。\n\n"
            + "解决方式：\n"
            + "1. 【推荐】请关闭「注入选项」总开关，并在独立的「帧率解锁」页面开启帧率解锁（内置 genshin-fps-unlock，无需开启注入总开关）。\n"
            + $"2. 若确需在旧版本使用上述功能，请将与游戏版本匹配的 {islandName} 放入 Snap.Hutao.Data\\Repository\\Snap.ContentDelivery 后重试。",
            innerException);
    }
}
