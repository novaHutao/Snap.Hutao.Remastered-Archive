// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.

using Snap.Hutao.Remastered.Core;
using Snap.Hutao.Remastered.Core.Diagnostics;
using Snap.Hutao.Remastered.Core.Setting;
using Snap.Hutao.Remastered.Service.Game.ContentDelivery;
using Snap.Hutao.Remastered.Service.Game.Launching;
using Snap.Hutao.Remastered.Service.Game.Launching.Context;
using Snap.Hutao.Remastered.Service.Plugin;
using System.Collections.Immutable;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Windows.Devices.Input;

namespace Snap.Hutao.Remastered.Service.Game.Island;

/// <summary>
/// Open-source, telemetry-free injection adapter backed by LOKOP10/FufuLauncher.UnlockerIsland-Lite (AGPL-3.0).
/// Frame-rate unlocking remains exclusively owned by the standalone genshin-fps-unlock (GFU) driver.
/// </summary>
public sealed class GameIslandInterop : IGameIslandInterop
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    private readonly bool resume;
    private string? stagedDllPath;
    private string? configPath;

    public GameIslandInterop(bool resume)
    {
        this.resume = resume;
    }

    public async ValueTask BeforeAsync(BeforeLaunchExecutionContext context)
    {
        string runtimeDir = Path.Combine(HutaoRuntime.DataDirectory, FufuIslandConfigFormatter.FolderName);
        stagedDllPath = Path.Combine(runtimeDir, FufuIslandConfigFormatter.DllFileName);
        configPath = Path.Combine(runtimeDir, FufuIslandConfigFormatter.ConfigFileName);

        if (resume)
        {
            return;
        }

        string enabledFeatures = string.Join("、", context.LaunchOptions.EnabledOpenIslandFeatures);
        string appIslandDir = InstalledLocation.GetAbsolutePath(FufuIslandConfigFormatter.FolderName);
        string sourceDllPath = Path.Combine(appIslandDir, FufuIslandConfigFormatter.DllFileName);
        string launcherPath = Path.Combine(appIslandDir, FufuIslandConfigFormatter.LauncherFileName);

        if (!File.Exists(launcherPath) || !OfflineContentDelivery.IsValidX64Pe(launcherPath, expectDll: false))
        {
            throw new LaunchGuidanceException(
                "开源注入启动器组件缺失或已损坏",
                $"检测到已启用注入功能：{enabledFeatures}\n\n"
                + $"但未找到有效的开源注入启动器：{launcherPath}\n\n"
                + "常见原因与解决方式：\n"
                + "1. 请检查压缩包是否完整解压，或是否被 Windows 安全中心 / 杀毒软件误报隔离（若已隔离请恢复并添加信任）。\n"
                + "2. 可运行根目录 Update-Portable.cmd -Force 重新修复补全组件。\n"
                + "3. 若仅需启动游戏或解锁帧率，请关闭「注入选项」总开关（帧率解锁已独立至「帧率解锁」页面，由 genshin-fps-unlock 驱动）。");
        }

        if (!File.Exists(sourceDllPath) || !OfflineContentDelivery.IsValidX64Pe(sourceDllPath, expectDll: true))
        {
            throw new LaunchGuidanceException(
                "开源注入模块（FufuLauncher.UnlockerIsland-Lite）缺失或已损坏",
                $"检测到已启用注入功能：{enabledFeatures}\n\n"
                + $"但未找到有效的开源注入模块：{sourceDllPath}\n\n"
                + "常见原因与解决方式：\n"
                + "1. 请检查压缩包是否完整解压，或是否被 Windows 安全中心 / 杀毒软件误报隔离（若已隔离请恢复并添加信任）。\n"
                + "2. 可运行根目录 Update-Portable.cmd -Force 重新修复补全组件。\n"
                + "3. 若仅需启动游戏或解锁帧率，请关闭「注入选项」总开关（帧率解锁已独立至「帧率解锁」页面，由 genshin-fps-unlock 驱动）。");
        }

        Directory.CreateDirectory(runtimeDir);
        StageDllIfNeeded(sourceDllPath, stagedDllPath);

        // Write initial config.ini BEFORE the game process starts so init-time hooks
        // (such as DisableUnderwaterMask, DebugConsole, and FpsUnlock=0/VSync=0) take effect immediately.
        string initialConfig = BuildConfigPayload(context.LaunchOptions);
        WriteConfigAtomic(configPath, initialConfig);

        // Snapshot only approved active plugin game libraries before creating the game process.
        await context.TaskContext.SwitchToMainThreadAsync();
        PluginGameLibrary[] gameLibraries = context.ServiceProvider.GetRequiredService<PluginService>().GetGameLibrariesForLaunch();
        await context.TaskContext.SwitchToBackgroundAsync();

        ImmutableArray<string>.Builder pluginPaths = ImmutableArray.CreateBuilder<string>(gameLibraries.Length);
        foreach (PluginGameLibrary library in gameLibraries)
        {
            using FileStream verified = library.OpenVerified();
            pluginPaths.Add(library.FullPath);
        }

        context.SetOption(LaunchExecutionOptionsKey.FufuIslandLauncherPath, launcherPath);
        context.SetOption(LaunchExecutionOptionsKey.FufuIslandDllPath, stagedDllPath);
        context.SetOption(LaunchExecutionOptionsKey.FufuIslandConfigPath, configPath);
        context.SetOption(LaunchExecutionOptionsKey.FufuIslandPluginDllPaths, pluginPaths.ToImmutable());
    }

    public async ValueTask WaitForExitAsync(LaunchExecutionContext context, CancellationToken token = default)
    {
        string runtimeDir = Path.Combine(HutaoRuntime.DataDirectory, FufuIslandConfigFormatter.FolderName);
        string activeConfigPath = configPath ?? Path.Combine(runtimeDir, FufuIslandConfigFormatter.ConfigFileName);
        string activeDllPath = stagedDllPath ?? Path.Combine(runtimeDir, FufuIslandConfigFormatter.DllFileName);

        if (resume && (!File.Exists(activeConfigPath) || !File.Exists(activeDllPath)))
        {
            // Simply return if the game is running without FufuLauncher.UnlockerIsland-Lite injected previously.
            return;
        }

        string lastPayload = BuildConfigPayload(context.LaunchOptions);
        TryWriteConfigAtomic(activeConfigPath, lastPayload);

        using PeriodicTimer timer = new(TimeSpan.FromMilliseconds(250));
        while (await timer.WaitForNextTickAsync(token).ConfigureAwait(false))
        {
            if (!context.Process.IsRunning)
            {
                break;
            }

            string nextPayload = BuildConfigPayload(context.LaunchOptions);
            if (!string.Equals(nextPayload, lastPayload, StringComparison.Ordinal))
            {
                if (TryWriteConfigAtomic(activeConfigPath, nextPayload))
                {
                    lastPayload = nextPayload;
                }
            }
        }
    }

    private static string BuildConfigPayload(LaunchOptions options)
    {
        bool touchScreen = LocalSetting.Get(SettingKeys.LaunchForceUsingTouchScreen, false)
            ? IsIntegratedTouchPresent()
            : options.UsingTouchScreen.Value;

        FufuIslandOptionsSnapshot snapshot = new(
            IsIslandEnabled: options.IsIslandEnabled.Value,
            IsSetFieldOfViewEnabled: options.IsSetFieldOfViewEnabled.Value,
            TargetFov: options.TargetFov.Value,
            DisablePlayerPerspective: options.DisablePlayerPerspective.Value,
            DisablePlayerDiveMosaic: options.DisablePlayerDiveMosaic.Value,
            DisableFog: options.DisableFog.Value,
            RemoveOpenTeamProgress: options.RemoveOpenTeamProgress.Value,
            EnableInLevelClockPageSpeedUp: options.EnableInLevelClockPageSpeedUp.Value,
            HideQuestBanner: options.HideQuestBanner.Value,
            DisableEventCameraMove: options.DisableEventCameraMove.Value,
            DisableShowDamageText: options.DisableShowDamageText.Value,
            UsingTouchScreen: touchScreen,
            RedirectCombineEntry: options.RedirectCombineEntry.Value,
            CombineMenuHotkey: options.CombineMenuHotkey.Value,
            WeakMapCheck: options.WeakMapCheck.Value,
            ResinListItemId000106Allowed: options.ResinListItemId000106Allowed.Value,
            ResinListItemId000201Allowed: options.ResinListItemId000201Allowed.Value,
            ResinListItemId107009Allowed: options.ResinListItemId107009Allowed.Value,
            ResinListItemId107012Allowed: options.ResinListItemId107012Allowed.Value,
            ResinListItemId220007Allowed: options.ResinListItemId220007Allowed.Value,
            DisplayPaimon: options.DisplayPaimon.Value,
            HideGrass: options.HideGrass.Value,
            DebugMode: options.DebugMode.Value,
            HidePlayerInfo: options.HidePlayerInfo.Value);

        return FufuIslandConfigFormatter.FormatConfig(in snapshot);
    }

    private static void StageDllIfNeeded(string sourcePath, string targetPath)
    {
        if (File.Exists(targetPath)
            && OfflineContentDelivery.IsValidX64Pe(targetPath, expectDll: true)
            && FilesHaveSameSha256(sourcePath, targetPath))
        {
            return;
        }

        string tempPath = targetPath + ".tmp";
        try
        {
            File.Copy(sourcePath, tempPath, overwrite: true);
            File.Move(tempPath, targetPath, overwrite: true);
        }
        catch (IOException) when (File.Exists(targetPath) && OfflineContentDelivery.IsValidX64Pe(targetPath, expectDll: true))
        {
            // Target DLL is already loaded in an existing process; keep using the valid staged image.
        }
        finally
        {
            try
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
            catch
            {
            }
        }
    }

    private static bool FilesHaveSameSha256(string leftPath, string rightPath)
    {
        try
        {
            FileInfo leftInfo = new(leftPath);
            FileInfo rightInfo = new(rightPath);
            if (leftInfo.Length != rightInfo.Length)
            {
                return false;
            }

            using FileStream left = new(leftPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using FileStream right = new(rightPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return SHA256.HashData(left).AsSpan().SequenceEqual(SHA256.HashData(right));
        }
        catch
        {
            return false;
        }
    }

    private static void WriteConfigAtomic(string path, string content)
    {
        string? directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string tempPath = path + ".tmp";
        File.WriteAllText(tempPath, content, Utf8NoBom);
        File.Move(tempPath, path, overwrite: true);
    }

    private static bool TryWriteConfigAtomic(string path, string content)
    {
        try
        {
            WriteConfigAtomic(path, content);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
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
}
