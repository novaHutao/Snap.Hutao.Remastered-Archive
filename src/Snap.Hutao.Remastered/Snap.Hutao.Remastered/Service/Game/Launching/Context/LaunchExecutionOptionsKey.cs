// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.

using Snap.Hutao.Remastered.Core.Diagnostics;
using System.Collections.Immutable;

namespace Snap.Hutao.Remastered.Service.Game.Launching.Context;

public readonly struct LaunchExecutionOptionsKey<TValue>
{
    public LaunchExecutionOptionsKey(string key)
    {
        Key = key;
    }

    public string Key { get; }
}

public sealed class LaunchExecutionOptionsKey
{
    public static readonly LaunchExecutionOptionsKey<bool> ChannelOptionsChanged = new(nameof(ChannelOptionsChanged));
    public static readonly LaunchExecutionOptionsKey<string> LoginAuthTicket = new(nameof(LoginAuthTicket));
    public static readonly LaunchExecutionOptionsKey<IProcess> RunningProcess = new(nameof(RunningProcess));
    public static readonly LaunchExecutionOptionsKey<string> FufuIslandLauncherPath = new(nameof(FufuIslandLauncherPath));
    public static readonly LaunchExecutionOptionsKey<string> FufuIslandDllPath = new(nameof(FufuIslandDllPath));
    public static readonly LaunchExecutionOptionsKey<string> FufuIslandConfigPath = new(nameof(FufuIslandConfigPath));
    public static readonly LaunchExecutionOptionsKey<ImmutableArray<string>> FufuIslandPluginDllPaths = new(nameof(FufuIslandPluginDllPaths));
}