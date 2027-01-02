using System.Diagnostics;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Text;

// Standalone helper implementing the MIT-licensed 34736384/genshin-fps-unlock (v3.6.1)
// IPC and WH_GETMESSAGE attach protocol against UnlockerStub.dll.
internal static class Program
{
    private const string SharedMemoryName = @"Global\2DE95FDC-6AB7-4593-BFE6-760DD4AB422B";
    private const int SharedMemorySize = 4096;
    private const long StatusOffset = 0;       // byte (IPCStatus: 0=None, 1=Error, 2=Ready)
    private const long FramerateOffset = 4;    // int32
    private const long PowerSaveOffset = 8;    // bool
    private const long UseMobileUIOffset = 9;  // bool

    private const byte IpcNone = 0;
    private const byte IpcError = 1;
    private const byte IpcReady = 2;

    private const int WH_GETMESSAGE = 3;
    private const uint WM_NULL = 0x0000;
    private const string UnityWindowClass = "UnityWndClass";
    private static readonly string[] GameProcessNames = ["YuanShen", "GenshinImpact"];
    private static readonly TimeSpan AttachTimeout = TimeSpan.FromSeconds(90);
    private static readonly TimeSpan StubTimeout = TimeSpan.FromSeconds(20);

    private delegate bool EnumWindowsProc(nint hWnd, nint lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, nint lParam);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassNameW(nint hWnd, StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(nint hWnd);

    [DllImport("user32.dll")]
    private static extern bool RedrawWindow(nint hWnd, nint lprcUpdate, nint hrgnUpdate, uint flags);

    [DllImport("user32.dll")]
    private static extern bool UpdateWindow(nint hWnd);

    [DllImport("user32.dll")]
    private static extern nint GetDC(nint hWnd);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(nint hWnd, nint hDC);

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern nint SetWindowsHookExW(int idHook, nint lpfn, nint hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnhookWindowsHookEx(nint hhk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool PostThreadMessageW(uint idThread, uint msg, nint wParam, nint lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint LoadLibraryW(string lpFileName);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool FreeLibrary(nint hModule);

    [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
    private static extern nint GetProcAddress(nint hModule, string procName);

    private readonly record struct UnlockerState(bool Enabled, int TargetFps, bool BgEnabled, int BgFps, bool Stop, string Priority)
    {
        public static UnlockerState Default { get; } = new(true, 120, false, 10, false, "normal");
    }

    private static int Main(string[] args)
    {
        int targetPid = 0;
        string? statePath = null;
        string? statusPath = null;
        string? stubPath = null;

        for (int i = 0; i < args.Length - 1; i++)
        {
            switch (args[i])
            {
                case "--pid":
                    _ = int.TryParse(args[++i], out targetPid);
                    break;
                case "--state":
                    statePath = args[++i];
                    break;
                case "--status":
                    statusPath = args[++i];
                    break;
                case "--stub":
                    stubPath = args[++i];
                    break;
            }
        }

        if (string.IsNullOrWhiteSpace(statePath) || string.IsNullOrWhiteSpace(statusPath))
        {
            return 2;
        }

        stubPath ??= Path.Combine(AppContext.BaseDirectory, "UnlockerStub.dll");
        if (!File.Exists(stubPath))
        {
            WriteStatus(statusPath, $"error:UnlockerStub.dll missing at {stubPath}");
            return 3;
        }

        nint hStub = 0;
        MemoryMappedFile? mmf = null;
        MemoryMappedViewAccessor? accessor = null;

        try
        {
            WriteStatus(statusPath, "starting");
            UnlockerState state = ReadState(statePath, UnlockerState.Default);

            using Process? gameProcess = WaitForGameProcess(targetPid, statePath, AttachTimeout);
            if (gameProcess is null)
            {
                WriteStatus(statusPath, "error:Game process not found before timeout");
                return 4;
            }

            nint gameWindow = WaitForDrawingUnityWindow(gameProcess, statePath, AttachTimeout);
            if (gameWindow == 0)
            {
                WriteStatus(statusPath, gameProcess.HasExited ? "exited" : "error:UnityWndClass window not ready");
                return gameProcess.HasExited ? 0 : 5;
            }

            mmf = MemoryMappedFile.CreateOrOpen(SharedMemoryName, SharedMemorySize, MemoryMappedFileAccess.ReadWrite);
            accessor = mmf.CreateViewAccessor();

            string? appliedPriority = null;
            ApplyProcessPriority(gameProcess, state.Priority, ref appliedPriority);

            int initialFps = ComputeEffectiveFps(ReadState(statePath, state), gameProcess.Id);
            accessor.Write(FramerateOffset, initialFps);
            accessor.Write(PowerSaveOffset, false);
            accessor.Write(UseMobileUIOffset, false);

            if (accessor.ReadByte(StatusOffset) != IpcReady)
            {
                accessor.Write(StatusOffset, IpcNone);

                hStub = LoadLibraryW(stubPath);
                if (hStub == 0)
                {
                    WriteStatus(statusPath, $"error:LoadLibraryW failed ({Marshal.GetLastWin32Error()})");
                    return 6;
                }

                nint wndProc = GetProcAddress(hStub, "WndProc");
                uint threadId = GetWindowThreadProcessId(gameWindow, out _);
                if (wndProc == 0 || threadId == 0)
                {
                    WriteStatus(statusPath, "error:Failed to resolve WndProc or game window thread");
                    return 7;
                }

                nint hook = SetWindowsHookExW(WH_GETMESSAGE, wndProc, hStub, threadId);
                if (hook == 0)
                {
                    WriteStatus(statusPath, $"error:SetWindowsHookExW failed ({Marshal.GetLastWin32Error()})");
                    return 8;
                }

                try
                {
                    _ = PostThreadMessageW(threadId, WM_NULL, 0, 0);
                    Stopwatch sw = Stopwatch.StartNew();
                    while (true)
                    {
                        byte ipcStatus = accessor.ReadByte(StatusOffset);
                        if (ipcStatus == IpcReady)
                        {
                            break;
                        }

                        if (ipcStatus == IpcError)
                        {
                            WriteStatus(statusPath, "error:UnlockerStub reported an error");
                            return 9;
                        }

                        if (gameProcess.HasExited)
                        {
                            WriteStatus(statusPath, "exited");
                            return 0;
                        }

                        if (sw.Elapsed > StubTimeout)
                        {
                            WriteStatus(statusPath, "error:Timed out waiting for UnlockerStub ready status");
                            return 10;
                        }

                        Thread.Sleep(250);
                    }
                }
                finally
                {
                    _ = UnhookWindowsHookEx(hook);
                }
            }

            WriteStatus(statusPath, "ready");

            while (!gameProcess.HasExited)
            {
                state = ReadState(statePath, state);
                if (state.Stop)
                {
                    accessor.Write(FramerateOffset, 60);
                    accessor.Write(PowerSaveOffset, false);
                    accessor.Write(UseMobileUIOffset, false);
                    break;
                }

                int effectiveFps = ComputeEffectiveFps(state, gameProcess.Id);
                accessor.Write(FramerateOffset, effectiveFps);
                accessor.Write(PowerSaveOffset, false);
                accessor.Write(UseMobileUIOffset, false);
                ApplyProcessPriority(gameProcess, state.Priority, ref appliedPriority);

                Thread.Sleep(62);
            }

            accessor.Write(StatusOffset, IpcNone);
            WriteStatus(statusPath, "exited");
            return 0;
        }
        catch (Exception ex)
        {
            WriteStatus(statusPath, $"error:{ex.Message}");
            return 1;
        }
        finally
        {
            accessor?.Dispose();
            mmf?.Dispose();
            if (hStub != 0)
            {
                _ = FreeLibrary(hStub);
            }
        }
    }

    private static void ApplyProcessPriority(Process gameProcess, string priority, ref string? appliedPriority)
    {
        string normalized = string.IsNullOrWhiteSpace(priority) ? "normal" : priority.Trim();
        if (string.Equals(appliedPriority, normalized, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        ProcessPriorityClass target = normalized.ToLowerInvariant() switch
        {
            "high" => ProcessPriorityClass.High,
            "abovenormal" => ProcessPriorityClass.AboveNormal,
            "normal" => ProcessPriorityClass.Normal,
            "belownormal" => ProcessPriorityClass.BelowNormal,
            "idle" => ProcessPriorityClass.Idle,
            _ => ProcessPriorityClass.Normal,
        };

        try
        {
            if (!gameProcess.HasExited)
            {
                gameProcess.PriorityClass = target;
                appliedPriority = normalized;
            }
        }
        catch
        {
            // Non-fatal: keep FPS unlocking running even if OS priority change is rejected.
            appliedPriority = normalized;
        }
    }

    private static int ComputeEffectiveFps(UnlockerState state, int gamePid)
    {
        if (!state.Enabled)
        {
            return 60;
        }

        if (state.BgEnabled)
        {
            nint fg = GetForegroundWindow();
            if (fg != 0)
            {
                _ = GetWindowThreadProcessId(fg, out uint fgPid);
                if (fgPid != 0 && fgPid != (uint)gamePid)
                {
                    return Math.Clamp(state.BgFps, 10, 240);
                }
            }
        }

        return Math.Clamp(state.TargetFps, 10, 240);
    }

    private static Process? WaitForGameProcess(int targetPid, string statePath, TimeSpan timeout)
    {
        Stopwatch sw = Stopwatch.StartNew();
        while (sw.Elapsed < timeout)
        {
            if (ReadState(statePath, UnlockerState.Default).Stop)
            {
                return null;
            }

            if (targetPid > 0)
            {
                try
                {
                    Process p = Process.GetProcessById(targetPid);
                    if (!p.HasExited && IsGameProcessName(p.ProcessName))
                    {
                        return p;
                    }

                    p.Dispose();
                }
                catch
                {
                    // Process may not exist yet or may have relaunched under a new PID.
                }
            }

            foreach (string name in GameProcessNames)
            {
                Process[] matches = Process.GetProcessesByName(name);
                for (int i = 1; i < matches.Length; i++)
                {
                    matches[i].Dispose();
                }

                if (matches.Length > 0)
                {
                    return matches[0];
                }
            }

            Thread.Sleep(500);
        }

        return null;
    }

    private static bool IsGameProcessName(string name)
    {
        foreach (string candidate in GameProcessNames)
        {
            if (string.Equals(name, candidate, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static nint WaitForDrawingUnityWindow(Process gameProcess, string statePath, TimeSpan timeout)
    {
        Stopwatch sw = Stopwatch.StartNew();
        while (sw.Elapsed < timeout)
        {
            if (gameProcess.HasExited || ReadState(statePath, UnlockerState.Default).Stop)
            {
                return 0;
            }

            nint hwnd = FindUnityWindow(gameProcess.Id);
            if (IsWindowDrawing(hwnd))
            {
                return hwnd;
            }

            Thread.Sleep(1000);
        }

        return 0;
    }

    private static nint FindUnityWindow(int processId)
    {
        nint found = 0;
        StringBuilder className = new(256);
        _ = EnumWindows((hWnd, lParam) =>
        {
            _ = GetWindowThreadProcessId(hWnd, out uint pid);
            if (pid != (uint)processId)
            {
                return true;
            }

            _ = className.Clear();
            _ = GetClassNameW(hWnd, className, className.Capacity);
            if (className.ToString() != UnityWindowClass)
            {
                return true;
            }

            found = hWnd;
            return false;
        }, 0);
        return found;
    }

    private static bool IsWindowDrawing(nint hWnd)
    {
        if (hWnd == 0 || !IsWindowVisible(hWnd))
        {
            return false;
        }

        _ = RedrawWindow(hWnd, 0, 0, 0x122); // RDW_INTERNALPAINT | RDW_NOERASE | RDW_UPDATENOW
        _ = UpdateWindow(hWnd);

        nint hdc = GetDC(hWnd);
        if (hdc == 0)
        {
            return false;
        }

        _ = ReleaseDC(hWnd, hdc);
        return true;
    }

    private static UnlockerState ReadState(string statePath, UnlockerState fallback)
    {
        try
        {
            if (!File.Exists(statePath))
            {
                return fallback;
            }

            bool enabled = fallback.Enabled;
            int targetFps = fallback.TargetFps;
            bool bgEnabled = fallback.BgEnabled;
            int bgFps = fallback.BgFps;
            bool stop = false;
            string priority = fallback.Priority;

            using FileStream fs = new(statePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using StreamReader sr = new(fs, Encoding.UTF8);
            while (sr.ReadLine() is { } line)
            {
                int eq = line.IndexOf('=');
                if (eq <= 0)
                {
                    continue;
                }

                string key = line[..eq].Trim();
                string value = line[(eq + 1)..].Trim();
                switch (key)
                {
                    case "enabled":
                        enabled = value == "1";
                        break;
                    case "targetFps":
                        if (int.TryParse(value, out int t)) targetFps = t;
                        break;
                    case "bgEnabled":
                        bgEnabled = value == "1";
                        break;
                    case "bgFps":
                        if (int.TryParse(value, out int b)) bgFps = b;
                        break;
                    case "stop":
                        stop = value == "1";
                        break;
                    case "priority":
                        priority = value;
                        break;
                }
            }

            return new(enabled, targetFps, bgEnabled, bgFps, stop, priority);
        }
        catch (IOException)
        {
            return fallback;
        }
        catch (UnauthorizedAccessException)
        {
            return fallback;
        }
    }

    private static void WriteStatus(string statusPath, string status)
    {
        try
        {
            string? dir = Path.GetDirectoryName(statusPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string tmp = statusPath + ".tmp";
            File.WriteAllText(tmp, status, Encoding.UTF8);
            File.Move(tmp, statusPath, overwrite: true);
        }
        catch
        {
            // Non-fatal status reporting failure
        }
    }
}
