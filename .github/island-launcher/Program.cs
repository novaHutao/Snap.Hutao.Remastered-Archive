using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;

// Open-source suspended-process launcher & QueueUserAPC DLL injector modeled on
// LOKOP10/FufuLauncher.UnlockerIsland-Lite (Launcher_2). Never contacts any network endpoint.
internal static unsafe class Program
{
    private const uint CREATE_SUSPENDED = 0x00000004;
    private const uint CREATE_UNICODE_ENVIRONMENT = 0x00000400;
    private const uint MEM_COMMIT = 0x1000;
    private const uint MEM_RESERVE = 0x2000;
    private const uint MEM_RELEASE = 0x8000;
    private const uint PAGE_READWRITE = 0x04;
    private const uint WAIT_OBJECT_0 = 0x00000000;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct STARTUPINFOW
    {
        public int cb;
        public nint lpReserved;
        public nint lpDesktop;
        public nint lpTitle;
        public int dwX;
        public int dwY;
        public int dwXSize;
        public int dwYSize;
        public int dwXCountChars;
        public int dwYCountChars;
        public int dwFillAttribute;
        public int dwFlags;
        public short wShowWindow;
        public short cbReserved2;
        public nint lpReserved2;
        public nint hStdInput;
        public nint hStdOutput;
        public nint hStdError;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PROCESS_INFORMATION
    {
        public nint hProcess;
        public nint hThread;
        public uint dwProcessId;
        public uint dwThreadId;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CreateProcessW(
        string? lpApplicationName,
        char[]? lpCommandLine,
        nint lpProcessAttributes,
        nint lpThreadAttributes,
        bool bInheritHandles,
        uint dwCreationFlags,
        nint lpEnvironment,
        string? lpCurrentDirectory,
        ref STARTUPINFOW lpStartupInfo,
        out PROCESS_INFORMATION lpProcessInformation);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint VirtualAllocEx(
        nint hProcess,
        nint lpAddress,
        nuint dwSize,
        uint flAllocationType,
        uint flProtect);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool VirtualFreeEx(
        nint hProcess,
        nint lpAddress,
        nuint dwSize,
        uint dwFreeType);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool WriteProcessMemory(
        nint hProcess,
        nint lpBaseAddress,
        byte[] lpBuffer,
        nuint nSize,
        out nuint lpNumberOfBytesWritten);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint GetModuleHandleW(string lpModuleName);

    [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
    private static extern nint GetProcAddress(nint hModule, string lpProcName);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint QueueUserAPC(nint pfnAPC, nint hThread, nuint dwData);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint ResumeThread(nint hThread);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint WaitForSingleObject(nint hHandle, uint dwMilliseconds);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetExitCodeProcess(nint hProcess, out uint lpExitCode);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool TerminateProcess(nint hProcess, uint uExitCode);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(nint hObject);

    private static int Main(string[] args)
    {
        string? requestPath = null;
        string? resultPath = null;

        for (int i = 0; i < args.Length - 1; i++)
        {
            switch (args[i])
            {
                case "--request":
                    requestPath = args[++i];
                    break;
                case "--result":
                    resultPath = args[++i];
                    break;
            }
        }

        if (string.IsNullOrWhiteSpace(requestPath) || string.IsNullOrWhiteSpace(resultPath))
        {
            return 2;
        }

        nint hProcess = 0;
        nint hThread = 0;
        bool resumed = false;

        try
        {
            if (!File.Exists(requestPath))
            {
                WriteResult(resultPath, $"error:Launch request file missing ({requestPath})");
                return 3;
            }

            string[] lines = File.ReadAllLines(requestPath, Encoding.UTF8);
            TryDeleteFile(requestPath);

            string? gamePath = null;
            string? workDir = null;
            string commandArgs = string.Empty;
            List<string> dllPaths = [];

            foreach (string rawLine in lines)
            {
                int eq = rawLine.IndexOf('=');
                if (eq <= 0)
                {
                    continue;
                }

                string key = rawLine[..eq].Trim();
                string value = rawLine[(eq + 1)..];
                switch (key)
                {
                    case "game":
                        gamePath = value.Trim();
                        break;
                    case "workdir":
                        workDir = value.Trim();
                        break;
                    case "args":
                        commandArgs = value;
                        break;
                    case "dll":
                        if (!string.IsNullOrWhiteSpace(value))
                        {
                            dllPaths.Add(value.Trim());
                        }
                        break;
                }
            }

            if (string.IsNullOrWhiteSpace(gamePath) || !File.Exists(gamePath))
            {
                WriteResult(resultPath, $"error:Game executable not found ({gamePath})");
                return 4;
            }

            if (dllPaths.Count == 0)
            {
                WriteResult(resultPath, "error:No DLL specified for injection");
                return 5;
            }

            foreach (string dll in dllPaths)
            {
                if (!File.Exists(dll))
                {
                    WriteResult(resultPath, $"error:Injection DLL missing ({dll})");
                    return 6;
                }

                if (!IsValidX64PeDll(dll))
                {
                    WriteResult(resultPath, $"error:Injection DLL is not a valid x64 PE DLL ({dll})");
                    return 7;
                }
            }

            workDir = string.IsNullOrWhiteSpace(workDir) ? Path.GetDirectoryName(gamePath) : workDir;
            string fullCmdLine = string.IsNullOrWhiteSpace(commandArgs)
                ? $"\"{gamePath}\""
                : $"\"{gamePath}\" {commandArgs}";

            char[] cmdLineBuffer = new char[fullCmdLine.Length + 1];
            fullCmdLine.CopyTo(0, cmdLineBuffer, 0, fullCmdLine.Length);
            cmdLineBuffer[fullCmdLine.Length] = '\0';

            STARTUPINFOW startupInfo = new()
            {
                cb = Marshal.SizeOf<STARTUPINFOW>(),
            };

            if (!CreateProcessW(
                gamePath,
                cmdLineBuffer,
                0,
                0,
                false,
                CREATE_SUSPENDED | CREATE_UNICODE_ENVIRONMENT,
                0,
                workDir,
                ref startupInfo,
                out PROCESS_INFORMATION procInfo))
            {
                int err = Marshal.GetLastWin32Error();
                WriteResult(resultPath, $"error:CreateProcessW failed (Win32={err})");
                return 8;
            }

            hProcess = procInfo.hProcess;
            hThread = procInfo.hThread;

            nint hKernel32 = GetModuleHandleW("kernel32.dll");
            nint pLoadLibraryW = hKernel32 != 0 ? GetProcAddress(hKernel32, "LoadLibraryW") : 0;
            if (pLoadLibraryW == 0)
            {
                int err = Marshal.GetLastWin32Error();
                WriteResult(resultPath, $"error:Failed to resolve kernel32!LoadLibraryW (Win32={err})");
                return 9;
            }

            foreach (string dll in dllPaths)
            {
                string fullDllPath = Path.GetFullPath(dll);
                byte[] pathBytes = Encoding.Unicode.GetBytes(fullDllPath + "\0");
                nint remoteMem = VirtualAllocEx(hProcess, 0, (nuint)pathBytes.Length, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);
                if (remoteMem == 0)
                {
                    int err = Marshal.GetLastWin32Error();
                    WriteResult(resultPath, $"error:VirtualAllocEx failed for {Path.GetFileName(dll)} (Win32={err})");
                    return 10;
                }

                if (!WriteProcessMemory(hProcess, remoteMem, pathBytes, (nuint)pathBytes.Length, out _))
                {
                    int err = Marshal.GetLastWin32Error();
                    _ = VirtualFreeEx(hProcess, remoteMem, 0, MEM_RELEASE);
                    WriteResult(resultPath, $"error:WriteProcessMemory failed for {Path.GetFileName(dll)} (Win32={err})");
                    return 11;
                }

                if (QueueUserAPC(pLoadLibraryW, hThread, (nuint)remoteMem) == 0)
                {
                    int err = Marshal.GetLastWin32Error();
                    _ = VirtualFreeEx(hProcess, remoteMem, 0, MEM_RELEASE);
                    WriteResult(resultPath, $"error:QueueUserAPC failed for {Path.GetFileName(dll)} (Win32={err})");
                    return 12;
                }
            }

            if (ResumeThread(hThread) == uint.MaxValue)
            {
                int err = Marshal.GetLastWin32Error();
                WriteResult(resultPath, $"error:ResumeThread failed (Win32={err})");
                return 13;
            }

            resumed = true;

            if (WaitForSingleObject(hProcess, 150) == WAIT_OBJECT_0)
            {
                _ = GetExitCodeProcess(hProcess, out uint exitCode);
                WriteResult(resultPath, $"error:Game process exited immediately after resume (exitCode=0x{exitCode:X8})");
                return 14;
            }

            WriteResult(resultPath, $"ok:{procInfo.dwProcessId}");
            return 0;
        }
        catch (Exception ex)
        {
            WriteResult(resultPath, $"error:{ex.Message}");
            return 1;
        }
        finally
        {
            if (hProcess != 0 && !resumed)
            {
                _ = TerminateProcess(hProcess, 1);
            }

            if (hThread != 0)
            {
                _ = CloseHandle(hThread);
            }

            if (hProcess != 0)
            {
                _ = CloseHandle(hProcess);
            }

            TryDeleteFile(requestPath);
        }
    }

    private static bool IsValidX64PeDll(string path)
    {
        try
        {
            using FileStream fs = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (fs.Length < 64)
            {
                return false;
            }

            Span<byte> dos = stackalloc byte[64];
            if (fs.Read(dos) < 64 || dos[0] != (byte)'M' || dos[1] != (byte)'Z')
            {
                return false;
            }

            int peOffset = BinaryPrimitives.ReadInt32LittleEndian(dos[60..64]);
            if (peOffset < 64 || peOffset > fs.Length - 24)
            {
                return false;
            }

            fs.Position = peOffset;
            Span<byte> pe = stackalloc byte[24];
            if (fs.Read(pe) < 24)
            {
                return false;
            }

            if (pe[0] != (byte)'P' || pe[1] != (byte)'E' || pe[2] != 0 || pe[3] != 0)
            {
                return false;
            }

            ushort machine = BinaryPrimitives.ReadUInt16LittleEndian(pe[4..6]);
            ushort chars = BinaryPrimitives.ReadUInt16LittleEndian(pe[22..24]);
            return machine == 0x8664 && (chars & 0x2000) != 0;
        }
        catch
        {
            return false;
        }
    }

    private static void WriteResult(string path, string content)
    {
        try
        {
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string tmp = path + ".tmp";
            File.WriteAllText(tmp, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            File.Move(tmp, path, overwrite: true);
        }
        catch
        {
        }
    }

    private static void TryDeleteFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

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
