// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.

using Snap.Hutao.Remastered.Core;
using Snap.Hutao.Remastered.Core.Diagnostics;
using Snap.Hutao.Remastered.Factory.Process;
using Snap.Hutao.Remastered.Service.Game.FileSystem;
using Snap.Hutao.Remastered.Service.Game.Island;
using Snap.Hutao.Remastered.Service.Game.Launching.Context;
using System.Collections.Immutable;
using System.IO;

namespace Snap.Hutao.Remastered.Service.Game.Launching;

public sealed class GameProcessFactory
{
    public static IProcess CreateForDefault(BeforeLaunchExecutionContext context)
    {
        LaunchOptions launchOptions = context.LaunchOptions;

        string commandLine = string.Empty;
        if (launchOptions.AreCommandLineArgumentsEnabled.Value)
        {
            string? authTicket = default;
            bool useAuthTicket = launchOptions.UsingHoyolabAccount.Value
                && context.TryGetOption(LaunchExecutionOptionsKey.LoginAuthTicket, out authTicket)
                && !string.IsNullOrEmpty(authTicket);

            // https://docs.unity.cn/cn/current/Manual/PlayerCommandLineArguments.html
            // https://docs.unity3d.com/2017.4/Documentation/Manual/CommandLineArguments.html
            commandLine = new CommandLineBuilder()
                .AppendIf(launchOptions.IsBorderless.Value, "-popupwindow")
                .AppendIf(launchOptions.IsExclusive.Value, "-window-mode", "exclusive")
                .Append("-screen-fullscreen", launchOptions.IsFullScreen.Value ? "1" : "0")
                .AppendIf(launchOptions.IsScreenWidthEnabled.Value, "-screen-width", launchOptions.ScreenWidth.Value)
                .AppendIf(launchOptions.IsScreenHeightEnabled.Value, "-screen-height", launchOptions.ScreenHeight.Value)
                .AppendIf(launchOptions.IsMonitorEnabled.Value, "-monitor", launchOptions.Monitor.Value?.Value ?? 1)
                .AppendIf(launchOptions.IsPlatformTypeEnabled.Value, "-platform_type", $"{launchOptions.PlatformType.Value:G}")
                .AppendIf(useAuthTicket, "login_auth_ticket", authTicket, CommandLineArgumentPrefix.Equal)
                .ToString();

            context.TaskContext.InvokeOnMainThread(() =>
            {
                launchOptions.AspectRatios.Add(new(launchOptions.ScreenWidth.Value, launchOptions.ScreenHeight.Value));
            });
        }

        string gameFilePath = context.FileSystem.GameFilePath;
        string gameDirectory = context.FileSystem.GameDirectory;

        if (launchOptions.RequiresOpenIslandInjection)
        {
            string runtimeDir = Path.Combine(HutaoRuntime.DataDirectory, FufuIslandConfigFormatter.FolderName);
            string launcherPath = context.TryGetOption(LaunchExecutionOptionsKey.FufuIslandLauncherPath, out string? resolvedLauncher) && !string.IsNullOrEmpty(resolvedLauncher)
                ? resolvedLauncher
                : Path.Combine(InstalledLocation.GetAbsolutePath(FufuIslandConfigFormatter.FolderName), FufuIslandConfigFormatter.LauncherFileName);
            string dllPath = context.TryGetOption(LaunchExecutionOptionsKey.FufuIslandDllPath, out string? resolvedDll) && !string.IsNullOrEmpty(resolvedDll)
                ? resolvedDll
                : Path.Combine(runtimeDir, FufuIslandConfigFormatter.DllFileName);
            ImmutableArray<string> pluginDlls = context.TryGetOption(LaunchExecutionOptionsKey.FufuIslandPluginDllPaths, out ImmutableArray<string> resolvedPlugins) && !resolvedPlugins.IsDefault
                ? resolvedPlugins
                : [];

            return new FufuIslandProcess(launcherPath, gameFilePath, gameDirectory, commandLine, dllPath, pluginDlls, runtimeDir);
        }

        return ProcessFactory.CreateUsingShellExecuteRunAs(commandLine, gameFilePath, gameDirectory);
    }

    public static IProcess CreateForEmbeddedYae(BeforeLaunchExecutionContext context)
    {
        LaunchOptions launchOptions = context.LaunchOptions;

        string? authTicket = default;
        bool useAuthTicket = launchOptions.AreCommandLineArgumentsEnabled.Value
            && launchOptions.UsingHoyolabAccount.Value
            && context.TryGetOption(LaunchExecutionOptionsKey.LoginAuthTicket, out authTicket)
            && !string.IsNullOrEmpty(authTicket);

        string commandLine = new CommandLineBuilder()
            .Append("-screen-fullscreen", 0)
            .Append("-screen-width", 800)
            .Append("-screen-height", 450)
            .AppendIf(useAuthTicket, "login_auth_ticket", authTicket, CommandLineArgumentPrefix.Equal)
            .ToString();

        return ProcessFactory.CreateSuspended(commandLine, context.FileSystem.GameFilePath, context.FileSystem.GameDirectory);
    }
}