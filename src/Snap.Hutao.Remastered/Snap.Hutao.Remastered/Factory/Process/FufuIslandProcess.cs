// Licensed under the MIT license.

using Snap.Hutao.Remastered.Core.Diagnostics;
using Snap.Hutao.Remastered.Core.ExceptionService;
using Snap.Hutao.Remastered.Service.Game.Island;
using Snap.Hutao.Remastered.Service.Game.Launching;
using Snap.Hutao.Remastered.Win32.Foundation;
using System.Collections.Immutable;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace Snap.Hutao.Remastered.Factory.Process;

/// <summary>
/// Launches the game suspended via the open-source Snap.Hutao.IslandLauncher.exe helper,
/// queues FufuLauncher.UnlockerIsland.dll (and approved plugin libraries) via QueueUserAPC,
/// resumes the main thread, and exposes the resulting game process as <see cref="IProcess"/>.
/// </summary>
public sealed partial class FufuIslandProcess : IProcess
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);
    private static readonly TimeSpan LauncherTimeout = TimeSpan.FromSeconds(30);

    private readonly string launcherFilePath;
    private readonly string gameFilePath;
    private readonly string workingDirectory;
    private readonly string commandLine;
    private readonly string primaryDllPath;
    private readonly ImmutableArray<string> pluginDllPaths;
    private readonly string runtimeDataDirectory;

    private DiagnosticsProcess? innerProcess;

    public FufuIslandProcess(
        string launcherFilePath,
        string gameFilePath,
        string workingDirectory,
        string commandLine,
        string primaryDllPath,
        ImmutableArray<string> pluginDllPaths,
        string runtimeDataDirectory)
    {
        this.launcherFilePath = launcherFilePath;
        this.gameFilePath = gameFilePath;
        this.workingDirectory = workingDirectory;
        this.commandLine = commandLine;
        this.primaryDllPath = primaryDllPath;
        this.pluginDllPaths = pluginDllPaths;
        this.runtimeDataDirectory = runtimeDataDirectory;
    }

    public int Id { get => innerProcess?.Id ?? throw HutaoException.InvalidOperation("Process not created"); }

    public nint Handle { get => innerProcess?.Handle ?? throw HutaoException.InvalidOperation("Process not created"); }

    public HWND MainWindowHandle { get => innerProcess?.MainWindowHandle ?? throw HutaoException.InvalidOperation("Process not created"); }

    public bool HasExited { get => innerProcess?.HasExited ?? true; }

    public int ExitCode { get => innerProcess?.ExitCode ?? 0; }

    public void Start()
    {
        Directory.CreateDirectory(runtimeDataDirectory);
        string token = Guid.NewGuid().ToString("N");
        string requestPath = Path.Combine(runtimeDataDirectory, $"launch-{token}.req");
        string resultPath = Path.Combine(runtimeDataDirectory, $"launch-{token}.res");

        List<string> dllPaths = [primaryDllPath];
        foreach (string pluginDll in pluginDllPaths)
        {
            if (!string.IsNullOrWhiteSpace(pluginDll))
            {
                dllPaths.Add(pluginDll);
            }
        }

        try
        {
            string payload = FufuIslandConfigFormatter.FormatLaunchRequest(gameFilePath, workingDirectory, commandLine, dllPaths);
            File.WriteAllText(requestPath, payload, Utf8NoBom);
            TryDeleteFile(resultPath);

            string arguments = $"--request \"{requestPath}\" --result \"{resultPath}\"";
            ProcessStartInfo startInfo = Environment.IsPrivilegedProcess
                ? new()
                {
                    FileName = launcherFilePath,
                    Arguments = arguments,
                    WorkingDirectory = Path.GetDirectoryName(launcherFilePath)!,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                }
                : new()
                {
                    FileName = launcherFilePath,
                    Arguments = arguments,
                    WorkingDirectory = Path.GetDirectoryName(launcherFilePath)!,
                    UseShellExecute = true,
                    Verb = "runas",
                    WindowStyle = ProcessWindowStyle.Hidden,
                };

            using global::System.Diagnostics.Process? helper = global::System.Diagnostics.Process.Start(startInfo);
            if (helper is null)
            {
                throw new LaunchGuidanceException(
                    "开源注入启动器未能启动",
                    $"无法启动开源注入辅助程序：{launcherFilePath}\n\n"
                    + "解决方式：\n"
                    + "1. 请检查杀毒软件 / Windows 安全中心是否拦截或隔离了 App\\UnlockerIsland 目录。\n"
                    + "2. 可运行根目录 Update-Portable.cmd -Force 补全组件，或关闭非帧率注入选项以普通模式启动。");
            }

            if (!helper.WaitForExit((int)LauncherTimeout.TotalMilliseconds))
            {
                try
                {
                    helper.Kill(entireProcessTree: true);
                }
                catch
                {
                }

                throw new LaunchGuidanceException(
                    "开源注入启动器响应超时",
                    "等待 Snap.Hutao.IslandLauncher.exe 启动游戏超时（30 秒）。请检查 UAC 提权提示或杀毒软件拦截情况后重试。");
            }

            string resultText = File.Exists(resultPath) ? File.ReadAllText(resultPath, Utf8NoBom).Trim() : string.Empty;
            if (resultText.StartsWith("ok:", StringComparison.OrdinalIgnoreCase)
                && int.TryParse(resultText["ok:".Length..].Trim(), out int gamePid)
                && gamePid > 0)
            {
                innerProcess = new DiagnosticsProcess(global::System.Diagnostics.Process.GetProcessById(gamePid));
                return;
            }

            string detail = resultText.StartsWith("error:", StringComparison.OrdinalIgnoreCase)
                ? resultText["error:".Length..].Trim()
                : $"辅助程序退出代码：{helper.ExitCode}";

            throw new LaunchGuidanceException(
                "开源注入模块（FufuLauncher.UnlockerIsland-Lite）启动失败",
                $"注入启动失败：{detail}\n\n"
                + "常见原因与解决方式：\n"
                + "1. 请检查 Windows 安全中心或杀毒软件是否误报隔离了 App\\UnlockerIsland\\FufuLauncher.UnlockerIsland.dll 或 Snap.Hutao.IslandLauncher.exe。\n"
                + "2. 可运行根目录 Update-Portable.cmd -Force 修复补全组件。\n"
                + "3. 若仅需启动游戏或解锁帧率，请关闭除「帧率限制解除」外的其他注入开关（帧率解锁由独立 genshin-fps-unlock 驱动）。");
        }
        finally
        {
            TryDeleteFile(requestPath);
            TryDeleteFile(resultPath);
        }
    }

    public void ResumeMainThread()
    {
        // Main thread is already resumed atomically by Snap.Hutao.IslandLauncher.exe after QueueUserAPC.
    }

    public void WaitForExit()
    {
        if (innerProcess is null)
        {
            return;
        }

        innerProcess.WaitForExit();
    }

    public void Kill()
    {
        if (innerProcess is null)
        {
            throw HutaoException.InvalidOperation("Process not created");
        }

        innerProcess.Kill();
    }

    public void Dispose()
    {
        innerProcess?.Dispose();
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
        }
    }
}
