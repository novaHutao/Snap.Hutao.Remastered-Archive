// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.

using Snap.Hutao.Remastered.Core;
using Snap.Hutao.Remastered.Core.Diagnostics;
using Snap.Hutao.Remastered.Core.ExceptionService;
using Snap.Hutao.Remastered.Core.Setting;
using Snap.Hutao.Remastered.Service.Game.Configuration;
using Snap.Hutao.Remastered.Service.Game.ContentDelivery;
using Snap.Hutao.Remastered.Service.Game.FileSystem;
using Snap.Hutao.Remastered.Service.Game.Launching.Context;
using Snap.Hutao.Remastered.Service.Git;
using Snap.Hutao.Remastered.Service.Notification;
using Snap.Hutao.Remastered.Win32.Foundation;
using System.IO;

namespace Snap.Hutao.Remastered.Service.Game.Launching.Handler;

public sealed class LaunchExecutionGameProcessStartHandler : AbstractLaunchExecutionHandler
{
    public override async ValueTask BeforeAsync(BeforeLaunchExecutionContext context)
    {
        // Only legacy Island injection starts the game through FullTrust.exe / UnlockerIsland_*.dll.
        if (!context.LaunchOptions.RequiresLegacyIslandInjection)
        {
            return;
        }

        GameInstallationInfo installation = GameInstallationReader.Read(
            context.FileSystem.GameFilePath,
            context.FileSystem.GameConfigurationFilePath,
            context.FileSystem.ScriptVersionFilePath,
            context.FileSystem.IsExecutableOversea);
        string? targetIslandName = installation.InstalledVersion is { } gameVersion
            ? OfflineContentDelivery.IslandFileName(gameVersion)
            : null;
        string enabledFeatures = string.Join("、", context.LaunchOptions.EnabledLegacyIslandFeatures);

        bool alreadyComplete = OfflineContentDelivery.IsEnabled
            && OfflineContentDelivery.TryValidateFile(OfflineContentDelivery.DirectoryPath, OfflineContentDelivery.FullTrustFileName, out _)
            && (targetIslandName is null || OfflineContentDelivery.TryValidateFile(OfflineContentDelivery.DirectoryPath, targetIslandName, out _));

        if (!alreadyComplete)
        {
            OfflineContentDeliveryImportResult importResult = OfflineContentDelivery.TryAutoImportFromLocalInstallations(
                HutaoRuntime.DataDirectory,
                LocalSetting.Get(SettingKeys.DataDirectory, string.Empty),
                targetIslandName);

            if (importResult.Imported)
            {
                context.Messenger.Send(InfoBarMessage.Success(
                    "已自动合入本机旧版注入组件",
                    $"已从本地目录 {importResult.SourceDirectory} 自动检测到并合入 {string.Join("、", importResult.ImportedFiles)} 至 App\\OfflineContentDelivery。"));
            }
        }

        if (OfflineContentDelivery.IsEnabled)
        {
            try
            {
                _ = OfflineContentDelivery.RequireFile(OfflineContentDelivery.FullTrustFileName);
                return;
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
            catch (FileNotFoundException ex)
            {
                throw new LaunchGuidanceException(
                    "旧版注入功能缺少本地组件",
                    $"检测到已启用旧版注入功能：{enabledFeatures}\n\n"
                    + $"当前 App\\OfflineContentDelivery 中缺少必需文件：{OfflineContentDelivery.FullTrustFileName}（且自动扫描本机目录未找到可用副本）。\n\n"
                    + "解决方式：\n"
                    + "1. 若仅需启动游戏或解锁帧率，请关闭「注入选项」总开关，并在独立的「帧率解锁」页面开启帧率解锁（内置 genshin-fps-unlock，无需开启注入总开关）。\n"
                    + "2. 若需在 7.3 版本继续使用上述功能，请将本机旧版 Snap.Hutao.Remastered.FullTrust.exe 与对应版本 UnlockerIsland_*.dll 放入 Snap.Hutao.Data\\Repository\\Snap.ContentDelivery 后重试。",
                    ex);
            }
        }

        bool allowRemoteSync = LocalSetting.Get("Snap::Hutao::Git::Repository::Override", false)
            || string.Equals(Environment.GetEnvironmentVariable("SNAP_HUTAO_ALLOW_REMOTE_CONTENT_DELIVERY"), "1", StringComparison.Ordinal);

        if (allowRemoteSync)
        {
            try
            {
                (bool result, _) = await context.ServiceProvider
                    .GetRequiredService<IGitRepositoryService>()
                    .EnsureRepositoryAsync("Snap.ContentDelivery")
                    .ConfigureAwait(false);

                if (result)
                {
                    return;
                }
            }
            catch (Exception ex)
            {
                throw new LaunchGuidanceException(
                    "启动失败：旧版注入组件同步失败",
                    $"检测到已启用旧版注入功能：{enabledFeatures}\n\n"
                    + "已尝试同步 Snap.ContentDelivery 仓库，但远端不可访问或需要鉴权，且本机未检测到可用离线组件。\n\n"
                    + "解决方式：\n"
                    + "1. 若仅需启动游戏或解锁帧率，请关闭「注入选项」总开关，并在独立的「帧率解锁」页面开启帧率解锁（内置 genshin-fps-unlock，无需开启注入总开关）。\n"
                    + "2. 若需在 7.3 版本继续使用上述功能，请将 Snap.Hutao.Remastered.FullTrust.exe 与对应版本 UnlockerIsland_*.dll 放入 Snap.Hutao.Data\\Repository\\Snap.ContentDelivery，启动时将自动检测并合入。",
                    ex);
            }
        }

        throw new LaunchGuidanceException(
            "启动失败：旧版注入功能缺少本地组件",
            $"检测到您开启了以下依赖旧版注入组件的功能：{enabledFeatures}\n\n"
            + "程序已自动扫描本机常见胡桃目录，但未找到可用的 Snap.Hutao.Remastered.FullTrust.exe。由于原上游 Snap.ContentDelivery 仓库已转私有/不可公开访问，本便携版无法再联网下载旧版注入组件。\n\n"
            + "解决方式：\n"
            + "1. 【推荐】若仅需启动游戏或解锁帧率：请关闭「注入选项」总开关（若使用启动预设请一并检查），并在独立的「帧率解锁」页面开启帧率解锁，即可直接使用随包内置的 genshin-fps-unlock 启动。\n"
            + "2. 若需在 7.3 版本继续使用上述旧版功能：请将旧版安装目录中的 Snap.Hutao.Remastered.FullTrust.exe 与对应游戏版本的 UnlockerIsland_*.dll 放入 Snap.Hutao.Data\\Repository\\Snap.ContentDelivery，或使用根目录 Prepare-OfflineContentDelivery.py 导入后重试（7.4 起仅帧率解除会随 genshin-fps-unlock 接力更新）。");
    }

    public override async ValueTask ExecuteAsync(LaunchExecutionContext context)
    {
        using SentrySpanScope span = SentrySpanScope.StartChild("game.process_start", "Launch game process");
        try
        {
            context.Process.Start();
            span.SetData("game.process_id", context.Process.Id);
            await context.TaskContext.SwitchToMainThreadAsync();
            GameLifeCycle.IsGameRunningProperty.Value = true;
        }
        catch (Win32Exception ex)
        {
            if (ex.HResult is HRESULT.E_FAIL)
            {
                return;
            }

            throw;
        }

        context.Progress.Report(new(SH.ServiceGameLaunchPhaseProcessStarted));
    }
}