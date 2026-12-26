using System.Diagnostics;
using System.Net.Http;
using System.Runtime.InteropServices;

internal static class Program
{
    private static readonly Version CurrentVersion = new(0, 1, 1, 1226);
    private const string ReleaseLatestUrl = "https://github.com/novaHutao/Snap.Hutao.Remastered-Archive/releases/latest";

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int MessageBoxW(nint window, string text, string caption, uint type);

    private static int Main(string[] args)
    {
        try
        {
            string folder = Path.GetDirectoryName(Environment.ProcessPath!)!;
            string app = Path.Combine(folder, "App");
            string executable = Path.Combine(app, "Snap.Hutao.Remastered.exe");
            string profile = Path.Combine(folder, "Snap.Hutao.Data");
            if (!File.Exists(executable) || !File.Exists(Path.Combine(app, "resources.pri")))
            {
                throw new FileNotFoundException("未找到 App 目录下的程序或资源文件，请完整解压便携包后运行。", executable);
            }

            bool skipUpdateCheck = string.Equals(Environment.GetEnvironmentVariable("SNAP_HUTAO_SKIP_UPDATE_CHECK"), "1", StringComparison.Ordinal);
            List<string> forwardArgs = [];
            foreach (string arg in args)
            {
                if (string.Equals(arg, "--skip-update-check", StringComparison.OrdinalIgnoreCase))
                {
                    skipUpdateCheck = true;
                }
                else
                {
                    forwardArgs.Add(arg);
                }
            }

            if (!skipUpdateCheck && OperatingSystem.IsWindows() && TryOfferUpdate(folder))
            {
                return 0;
            }

            Directory.CreateDirectory(profile);
            var start = new ProcessStartInfo(executable)
            {
                WorkingDirectory = app,
                UseShellExecute = false,
            };
            start.Environment["SNAP_HUTAO_PROFILE_ROOT"] = profile;
            foreach (string arg in forwardArgs)
            {
                start.ArgumentList.Add(arg);
            }

            using Process? child = Process.Start(start);
            if (child is null)
            {
                throw new InvalidOperationException("无法启动 Snap Hutao Remastered。");
            }

            return 0;
        }
        catch (Exception ex)
        {
            if (OperatingSystem.IsWindows())
            {
                MessageBoxW(0, ex.Message, "Snap.Hutao.Remastered-Archive (0.1.1.1226)", 0x10);
            }
            else
            {
                Console.Error.WriteLine(ex);
            }

            return 1;
        }
    }

    private static bool TryOfferUpdate(string folder)
    {
        try
        {
            string updaterPath = Path.Combine(folder, "Update-Portable.cmd");
            if (!File.Exists(updaterPath))
            {
                return false;
            }

            using HttpClientHandler handler = new() { AllowAutoRedirect = false };
            using HttpClient client = new(handler) { Timeout = TimeSpan.FromMilliseconds(2500) };
            using HttpRequestMessage request = new(HttpMethod.Head, ReleaseLatestUrl);
            request.Headers.UserAgent.ParseAdd("Snap-Hutao-Portable-Launcher/1.0");
            using HttpResponseMessage response = client.SendAsync(request).GetAwaiter().GetResult();

            Uri? location = response.Headers.Location;
            if (location is null)
            {
                return false;
            }

            string path = location.IsAbsoluteUri ? location.AbsolutePath : location.OriginalString;
            int slash = path.LastIndexOf('/');
            string tag = (slash >= 0 ? path[(slash + 1)..] : path).Trim().TrimStart('v', 'V');
            if (!Version.TryParse(tag, out Version? remoteVersion) || remoteVersion <= CurrentVersion)
            {
                return false;
            }

            // MB_YESNO (0x4) | MB_ICONINFORMATION (0x40) | MB_SETFOREGROUND (0x10000)
            int choice = MessageBoxW(
                0,
                $"检测到新版本 v{remoteVersion}（当前版本 {CurrentVersion}）。\n\n是否立即启动更新脚本更新到最新版本？\n（个人数据 Snap.Hutao.Data 会完整保留）",
                "Snap.Hutao.Remastered-Archive 更新",
                0x00010044);

            if (choice == 6) // IDYES
            {
                ProcessStartInfo updater = new(updaterPath)
                {
                    WorkingDirectory = folder,
                    UseShellExecute = true,
                };
                Process.Start(updater);
                return true;
            }
        }
        catch
        {
            // Never block or delay launching when offline or unreachable.
        }

        return false;
    }
}
