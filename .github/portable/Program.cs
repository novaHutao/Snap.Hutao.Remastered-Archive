using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;

internal static class Program
{
    private const string RepoFull = "novaHutao/Snap.Hutao.Remastered-Archive";
    private const string RepoId = "1512115161";
    private const string ReleaseLatestUrl = $"https://github.com/{RepoFull}/releases/latest";
    private const string ReleasesApiUrl = $"https://api.github.com/repos/{RepoFull}/releases?per_page=30";
    private const string RepoIdReleasesApiUrl = $"https://api.github.com/repositories/{RepoId}/releases?per_page=30";
    private const string ReleasesAtomUrl = $"https://github.com/{RepoFull}/releases.atom";
    private const string UserAgent = "Snap-Hutao-Portable-Launcher/1.1";

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int MessageBoxW(nint window, string text, string caption, uint type);

    private static int Main(string[] args)
    {
        Version currentVersion = new(0, 0, 0, 0);
        try
        {
            string folder = Path.GetDirectoryName(Environment.ProcessPath!)!;
            currentVersion = ResolveCurrentVersion(folder);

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

            if (!skipUpdateCheck && OperatingSystem.IsWindows() && TrySilentUpdate(folder, currentVersion))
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
                throw new InvalidOperationException("无法启动 Snap.Hutao.Remastered-Archive。");
            }

            return 0;
        }
        catch (Exception ex)
        {
            if (OperatingSystem.IsWindows())
            {
                MessageBoxW(0, ex.Message, $"Snap.Hutao.Remastered-Archive ({currentVersion})", 0x10);
            }
            else
            {
                Console.Error.WriteLine(ex);
            }

            return 1;
        }
    }

    private static Version ResolveCurrentVersion(string folder)
    {
        Version? fileVersion = null;
        try
        {
            string versionFile = Path.Combine(folder, "portable-version.txt");
            if (File.Exists(versionFile))
            {
                string raw = File.ReadAllText(versionFile).Trim().TrimStart('v', 'V');
                int plus = raw.IndexOf('+');
                if (plus >= 0)
                {
                    raw = raw[..plus];
                }

                if (Version.TryParse(raw, out Version? parsed))
                {
                    fileVersion = parsed;
                }
            }
        }
        catch
        {
        }

        Version? asmVersion = null;
        try
        {
            string? info = typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            if (!string.IsNullOrWhiteSpace(info))
            {
                string cleaned = info.Trim().TrimStart('v', 'V');
                int plus = cleaned.IndexOf('+');
                if (plus >= 0)
                {
                    cleaned = cleaned[..plus];
                }

                if (Version.TryParse(cleaned, out Version? parsed))
                {
                    asmVersion = parsed;
                }
            }
        }
        catch
        {
        }

        if (fileVersion is not null && asmVersion is not null)
        {
            if (fileVersion.Major == asmVersion.Major)
            {
                return fileVersion >= asmVersion ? fileVersion : asmVersion;
            }

            return fileVersion;
        }

        return fileVersion ?? asmVersion ?? new Version(0, 0, 0, 0);
    }

    private static bool TrySilentUpdate(string folder, Version currentVersion)
    {
        try
        {
            if (currentVersion.Major == 0 && currentVersion.Minor == 0 && currentVersion.Build == 0 && currentVersion.Revision == 0)
            {
                return false;
            }

            string updaterPath = Path.Combine(folder, "Update-Portable.cmd");
            if (!File.Exists(updaterPath))
            {
                return false;
            }

            Version? remoteVersion = currentVersion.Major >= 1
                ? ResolveTrackLatestVersion(currentVersion.Major)
                : ResolvePrimaryLatestVersion();

            if (remoteVersion is null || remoteVersion.Major != currentVersion.Major || remoteVersion <= currentVersion)
            {
                return false;
            }

            ProcessStartInfo updater = new("cmd.exe")
            {
                Arguments = $"/c \"\"{updaterPath}\" -Silent\"",
                WorkingDirectory = folder,
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
            };
            Process.Start(updater);
            return true;
        }
        catch
        {
            // Never block or delay launching when offline or unreachable.
        }

        return false;
    }

    private static Version? ResolvePrimaryLatestVersion()
    {
        using HttpClientHandler handler = new() { AllowAutoRedirect = false };
        using HttpClient client = new(handler) { Timeout = TimeSpan.FromMilliseconds(3000) };
        string? tag = ResolveLatestTag(client, new Uri(ReleaseLatestUrl));
        return TryParseTagVersion(tag, out Version? v) && v!.Major == 0 ? v : null;
    }

    private static Version? ResolveTrackLatestVersion(int expectedMajor)
    {
        using HttpClientHandler handler = new() { AllowAutoRedirect = true };
        using HttpClient client = new(handler) { Timeout = TimeSpan.FromMilliseconds(3000) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");

        foreach (string apiUrl in (string[])[ReleasesApiUrl, RepoIdReleasesApiUrl])
        {
            try
            {
                using CancellationTokenSource cts = new(TimeSpan.FromMilliseconds(3000));
                using HttpResponseMessage response = client.GetAsync(apiUrl, cts.Token).GetAwaiter().GetResult();
                if (!response.IsSuccessStatusCode)
                {
                    continue;
                }

                string json = response.Content.ReadAsStringAsync(cts.Token).GetAwaiter().GetResult();
                if (TryParseLatestVersionFromReleasesJson(json, expectedMajor, out Version? v))
                {
                    return v;
                }
            }
            catch
            {
            }
        }

        // Zero-rate-limit Atom feed fallback (never falls back to /releases/latest which is 0.1.x).
        try
        {
            using CancellationTokenSource cts = new(TimeSpan.FromMilliseconds(3000));
            using HttpRequestMessage request = new(HttpMethod.Get, ReleasesAtomUrl);
            request.Headers.Accept.Clear();
            request.Headers.Accept.ParseAdd("application/atom+xml, application/xml, text/xml");
            using HttpResponseMessage response = client.SendAsync(request, cts.Token).GetAwaiter().GetResult();
            if (response.IsSuccessStatusCode)
            {
                string xml = response.Content.ReadAsStringAsync(cts.Token).GetAwaiter().GetResult();
                if (TryParseLatestVersionFromAtom(xml, expectedMajor, out Version? v))
                {
                    return v;
                }
            }
        }
        catch
        {
        }

        return null;
    }

    private static bool TryParseLatestVersionFromReleasesJson(string json, int expectedMajor, out Version? version)
    {
        version = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            Version? best = null;
            foreach (JsonElement item in doc.RootElement.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                if (item.TryGetProperty("draft", out JsonElement draft) && draft.ValueKind == JsonValueKind.True)
                {
                    continue;
                }

                if (item.TryGetProperty("prerelease", out JsonElement prerelease) && prerelease.ValueKind == JsonValueKind.True)
                {
                    continue;
                }

                if (!item.TryGetProperty("tag_name", out JsonElement tagEl) || tagEl.ValueKind != JsonValueKind.String)
                {
                    continue;
                }

                if (TryParseTagVersion(tagEl.GetString(), out Version? parsed)
                    && parsed!.Major == expectedMajor
                    && (best is null || parsed > best))
                {
                    best = parsed;
                }
            }

            version = best;
            return best is not null;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool TryParseLatestVersionFromAtom(string xml, int expectedMajor, out Version? version)
    {
        version = null;
        if (string.IsNullOrWhiteSpace(xml))
        {
            return false;
        }

        Version? best = null;
        foreach (Match match in Regex.Matches(xml, @"/releases/tag/v?(\d+\.\d+\.\d+(?:\.\d+)?)", RegexOptions.IgnoreCase))
        {
            if (Version.TryParse(match.Groups[1].Value, out Version? parsed)
                && parsed.Major == expectedMajor
                && (best is null || parsed > best))
            {
                best = parsed;
            }
        }

        version = best;
        return best is not null;
    }

    private static bool TryParseTagVersion(string? tag, out Version? version)
    {
        version = null;
        if (string.IsNullOrWhiteSpace(tag))
        {
            return false;
        }

        string cleaned = tag.Trim().TrimStart('v', 'V');
        int dash = cleaned.IndexOf('-');
        if (dash > 0)
        {
            cleaned = cleaned[..dash];
        }

        return Version.TryParse(cleaned, out version);
    }

    private static string? ResolveLatestTag(HttpClient client, Uri startUri)
    {
        using CancellationTokenSource cts = new(TimeSpan.FromMilliseconds(3000));
        Uri currentUri = startUri;
        for (int hop = 0; hop < 5; hop++)
        {
            using HttpRequestMessage request = new(HttpMethod.Head, currentUri);
            request.Headers.UserAgent.ParseAdd(UserAgent);
            using HttpResponseMessage response = client.SendAsync(request, cts.Token).GetAwaiter().GetResult();

            if ((int)response.StatusCode is not (301 or 302 or 303 or 307 or 308) || response.Headers.Location is not Uri location)
            {
                return null;
            }

            Uri nextUri = location.IsAbsoluteUri ? location : new Uri(currentUri, location);
            if (!string.Equals(nextUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(nextUri.Host, "github.com", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            const string marker = "/releases/tag/";
            string absPath = nextUri.AbsolutePath;
            int markerIndex = absPath.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (markerIndex >= 0)
            {
                string rawTag = absPath[(markerIndex + marker.Length)..];
                int nextSlash = rawTag.IndexOf('/');
                if (nextSlash >= 0)
                {
                    rawTag = rawTag[..nextSlash];
                }

                return Uri.UnescapeDataString(rawTag).Trim().TrimStart('v', 'V');
            }

            currentUri = nextUri;
        }

        return null;
    }
}
