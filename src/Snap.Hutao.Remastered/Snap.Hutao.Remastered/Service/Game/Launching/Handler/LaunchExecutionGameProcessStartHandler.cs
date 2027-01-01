// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.

using Snap.Hutao.Remastered.Core.Diagnostics;
using Snap.Hutao.Remastered.Service.Game.Launching.Context;
using Snap.Hutao.Remastered.Win32.Foundation;

namespace Snap.Hutao.Remastered.Service.Game.Launching.Handler;

public sealed class LaunchExecutionGameProcessStartHandler : AbstractLaunchExecutionHandler
{
    public override ValueTask BeforeAsync(BeforeLaunchExecutionContext context)
    {
        // Pure local launch uses ShellExecute("runas"), FPS-only uses genshin-fps-unlock,
        // and other injection features use the bundled open-source FufuLauncher.UnlockerIsland-Lite
        // (validated by LaunchExecutionGameIslandHandler.BeforeAsync). Legacy FullTrust.exe is no longer required.
        return ValueTask.CompletedTask;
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
            if (ex.HResult is HRESULT.E_FAIL || ex.NativeErrorCode == 1223)
            {
                return;
            }

            throw;
        }

        context.Progress.Report(new(SH.ServiceGameLaunchPhaseProcessStarted));
    }
}
