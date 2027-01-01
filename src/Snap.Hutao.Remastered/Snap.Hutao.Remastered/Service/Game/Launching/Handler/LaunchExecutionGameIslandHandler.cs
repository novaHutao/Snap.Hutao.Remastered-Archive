// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.

using Snap.Hutao.Remastered.Core.Diagnostics;
using Snap.Hutao.Remastered.Service.Game.Island;
using Snap.Hutao.Remastered.Service.Game.Launching.Context;
using Snap.Hutao.Remastered.Service.Notification;
using System.Collections.Immutable;

namespace Snap.Hutao.Remastered.Service.Game.Launching.Handler;

public sealed class LaunchExecutionGameIslandHandler : AbstractLaunchExecutionHandler
{
    private readonly bool resume;
    private GameIslandInterop? interop;

    public LaunchExecutionGameIslandHandler(bool resume)
    {
        this.resume = resume;
    }

    public override ValueTask BeforeAsync(BeforeLaunchExecutionContext context)
    {
        if (!resume)
        {
            ImmutableArray<string> unsupported = context.LaunchOptions.UnsupportedLegacyIslandFeatures;
            if (unsupported.Length > 0)
            {
                string unsupportedText = string.Join("、", unsupported);
                context.Messenger.Send(InfoBarMessage.Warning(
                    "部分旧版注入项暂未由开源模块支持",
                    $"以下开关暂未由 LOKOP10/FufuLauncher.UnlockerIsland-Lite 实现并已忽略：{unsupportedText}。其余已启用功能及独立帧率解锁（genshin-fps-unlock）仍正常工作。"));
            }
        }

        if (context.LaunchOptions.RequiresOpenIslandInjection)
        {
            interop = new(resume);
            return interop.BeforeAsync(context);
        }

        return ValueTask.CompletedTask;
    }

    public override ValueTask ExecuteAsync(LaunchExecutionContext context)
    {
        if (!context.LaunchOptions.RequiresOpenIslandInjection || !context.Process.IsRunning)
        {
            return ValueTask.CompletedTask;
        }

        ExecuteCoreAsync(context).SafeForget();
        return ValueTask.CompletedTask;
    }

    private async ValueTask ExecuteCoreAsync(LaunchExecutionContext context)
    {
        try
        {
            ArgumentNullException.ThrowIfNull(interop);

            await context.TaskContext.SwitchToMainThreadAsync();
            GameLifeCycle.IsIslandConnected.Value = true;

            await context.TaskContext.SwitchToBackgroundAsync();
            await interop.WaitForExitAsync(context).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            // Never kill the user's running game on non-fatal config sync issues.
            context.Messenger.Send(InfoBarMessage.Warning($"开源注入配置同步异常（FufuLauncher.UnlockerIsland-Lite）：{ex.Message}"));
        }
        finally
        {
            await context.TaskContext.SwitchToMainThreadAsync();
            GameLifeCycle.IsIslandConnected.Value = false;
        }
    }
}
