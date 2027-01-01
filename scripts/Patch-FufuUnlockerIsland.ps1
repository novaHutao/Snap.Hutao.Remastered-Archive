[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$SourceDirectory
)

$ErrorActionPreference = 'Stop'
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
$root = (Resolve-Path -LiteralPath $SourceDirectory).Path

function Replace-Exact {
    param(
        [string]$FilePath,
        [string]$OldValue,
        [string]$NewValue,
        [string]$Description
    )

    $content = [IO.File]::ReadAllText($FilePath, $utf8NoBom)
    $normalizedContent = $content.Replace("`r`n", "`n")
    $normalizedOld = $OldValue.Replace("`r`n", "`n")
    $normalizedNew = $NewValue.Replace("`r`n", "`n")

    $index = $normalizedContent.IndexOf($normalizedOld, [StringComparison]::Ordinal)
    if ($index -lt 0) {
        throw "Patch failed ($Description): target snippet not found in $FilePath"
    }
    $second = $normalizedContent.IndexOf($normalizedOld, $index + $normalizedOld.Length, [StringComparison]::Ordinal)
    if ($second -ge 0) {
        throw "Patch failed ($Description): target snippet matched multiple times in $FilePath"
    }

    $updated = $normalizedContent.Substring(0, $index) + $normalizedNew + $normalizedContent.Substring($index + $normalizedOld.Length)
    $lineEnding = if ($content.Contains("`r`n")) { "`r`n" } else { "`n" }
    if ($lineEnding -eq "`r`n") {
        $updated = $updated.Replace("`n", "`r`n")
    }
    [IO.File]::WriteAllText($FilePath, $updated, $utf8NoBom)
    Write-Host "Patched: $Description ($FilePath)"
}

# 1. Core/Hooks.cpp: skip SetFrameCount and SetSyncCountImpl MinHooks when FpsUnlock=0 / VSync=0
#    so 34736384/genshin-fps-unlock (UnlockerStub.dll) can resolve SetFrameCount without collision.
$hooksPath = Join-Path $root 'FufuLauncher.UnlockerIsland\Core\Hooks.cpp'

Replace-Exact -FilePath $hooksPath -Description 'DynamicFallback GFU coexistence guard' -OldValue @'
        InstallGameHook("GetFrameCount", Offsets::DynamicGetFrameCount, hk_GetFrameCount, o_GetFrameCount);
        if (Offsets::DynamicSetFrameCount)
        {
            InstallGameHook("SetFrameCount", Offsets::DynamicSetFrameCount, hk_SetFrameCount, o_SetFrameCount);
            if (o_SetFrameCount.load() != nullptr)
                g_SetFrameCountHooked.store(true, std::memory_order_relaxed);
        }
        if (Offsets::DynamicSetSyncCountImpl)
        {
            InstallGameHook("SetSyncCountImpl", Offsets::DynamicSetSyncCountImpl, hk_SetSyncCountImpl, o_SetSyncCountImpl);
            if (o_SetSyncCountImpl.load() != nullptr)
                g_SetSyncCountHooked.store(true, std::memory_order_relaxed);
        }
        InstallGameHook("ChangeFOV", Offsets::DynamicChangeFOV, hk_ChangeFov, o_ChangeFov);
'@ -NewValue @'
        InstallGameHook("GetFrameCount", Offsets::DynamicGetFrameCount, hk_GetFrameCount, o_GetFrameCount);
        if (Config::Get().enable_fps_override && Offsets::DynamicSetFrameCount)
        {
            InstallGameHook("SetFrameCount", Offsets::DynamicSetFrameCount, hk_SetFrameCount, o_SetFrameCount);
            if (o_SetFrameCount.load() != nullptr)
                g_SetFrameCountHooked.store(true, std::memory_order_relaxed);
        }
        if (Config::Get().enable_vsync_override && Offsets::DynamicSetSyncCountImpl)
        {
            InstallGameHook("SetSyncCountImpl", Offsets::DynamicSetSyncCountImpl, hk_SetSyncCountImpl, o_SetSyncCountImpl);
            if (o_SetSyncCountImpl.load() != nullptr)
                g_SetSyncCountHooked.store(true, std::memory_order_relaxed);
        }
        InstallGameHook("ChangeFOV", Offsets::DynamicChangeFOV, hk_ChangeFov, o_ChangeFov);
'@

Replace-Exact -FilePath $hooksPath -Description 'Game73 SetFrameCount GFU coexistence guard' -OldValue @'
    void* setFrameTarget = FollowJumpThunk(Game73::SetFrameCount.Resolve());
    if (setFrameTarget)
    {
        InstallGameHook("SetFrameCount", setFrameTarget, hk_SetFrameCount, o_SetFrameCount);
        if (o_SetFrameCount.load() != nullptr)
            g_SetFrameCountHooked.store(true, std::memory_order_relaxed);
    }
    InstallGameHook("ChangeFOV", Game73::ChangeFOV.Resolve(), hk_ChangeFov, o_ChangeFov);
'@ -NewValue @'
    if (Config::Get().enable_fps_override)
    {
        void* setFrameTarget = FollowJumpThunk(Game73::SetFrameCount.Resolve());
        if (setFrameTarget)
        {
            InstallGameHook("SetFrameCount", setFrameTarget, hk_SetFrameCount, o_SetFrameCount);
            if (o_SetFrameCount.load() != nullptr)
                g_SetFrameCountHooked.store(true, std::memory_order_relaxed);
        }
    }
    InstallGameHook("ChangeFOV", Game73::ChangeFOV.Resolve(), hk_ChangeFov, o_ChangeFov);
'@

Replace-Exact -FilePath $hooksPath -Description 'Game73 SetSyncCountImpl GFU coexistence guard' -OldValue @'
    void* setSyncWrapper = Game73::SetSyncCount.Resolve();
    StoreGameAddress("SetSyncCount", setSyncWrapper, o_SetSyncCount);
    void* setSyncImpl = FollowJumpAtOffset(setSyncWrapper, 0x17);
    if (setSyncImpl)
    {
        InstallGameHook("SetSyncCountImpl", setSyncImpl, hk_SetSyncCountImpl, o_SetSyncCountImpl);
        if (o_SetSyncCountImpl.load() != nullptr)
            g_SetSyncCountHooked.store(true, std::memory_order_relaxed);
    }
'@ -NewValue @'
    void* setSyncWrapper = Game73::SetSyncCount.Resolve();
    StoreGameAddress("SetSyncCount", setSyncWrapper, o_SetSyncCount);
    if (Config::Get().enable_vsync_override)
    {
        void* setSyncImpl = FollowJumpAtOffset(setSyncWrapper, 0x17);
        if (setSyncImpl)
        {
            InstallGameHook("SetSyncCountImpl", setSyncImpl, hk_SetSyncCountImpl, o_SetSyncCountImpl);
            if (o_SetSyncCountImpl.load() != nullptr)
                g_SetSyncCountHooked.store(true, std::memory_order_relaxed);
        }
    }
'@

# 2. Config/Config.h & Config/Config.cpp: use Unicode Win32 APIs (GetModuleFileNameW + GetPrivateProfile*W)
#    so portable installations in Chinese/Japanese/arbitrary Unicode paths always read config.ini cleanly.
$configHPath = Join-Path $root 'FufuLauncher.UnlockerIsland\Config\Config.h'
Replace-Exact -FilePath $configHPath -Description 'Declare Config::GetConfigPathW' -OldValue @'
    std::string GetConfigPath();
}
'@ -NewValue @'
    std::string GetConfigPath();
    std::wstring GetConfigPathW();
}
'@

$configCppPath = Join-Path $root 'FufuLauncher.UnlockerIsland\Config\Config.cpp'
Replace-Exact -FilePath $configCppPath -Description 'Unicode config.ini reader helpers' -OldValue @'
    int ReadInt(LPCSTR section, int defaultVal, LPCSTR file)
    {
        return GetPrivateProfileIntA(section, "Value", defaultVal, file);
    }

    float ReadFloat(LPCSTR section, float defaultVal, LPCSTR file)
    {
        char buf[32];
        char defStr[32];
        snprintf(defStr, sizeof(defStr), "%f", defaultVal);
        GetPrivateProfileStringA(section, "Value", defStr, buf, 32, file);
        return (float)atof(buf);
    }

    void ReadString(LPCSTR section, LPCSTR defaultVal, char* outBuf, int size, LPCSTR file)
    {
        GetPrivateProfileStringA(section, "Value", defaultVal, outBuf, size, file);
    }

    void WriteFloat(LPCSTR section, float value, LPCSTR file)
    {
        char buf[32];
        snprintf(buf, sizeof(buf), "%.1f", value);
        WritePrivateProfileStringA(section, "Value", buf, file);
    }

    void WriteInt(LPCSTR section, int value, LPCSTR file)
    {
        char buf[32];
        snprintf(buf, sizeof(buf), "%d", value);
        WritePrivateProfileStringA(section, "Value", buf, file);
    }

    std::string GetConfigPath()
    {
        char path[MAX_PATH];
        HMODULE hm = NULL;
        GetModuleHandleExA(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT,
                           (LPCSTR)&g_Config, &hm);
        GetModuleFileNameA(hm, path, sizeof(path));

        std::string fullPath = path;
        std::string dirPath;
        size_t lastSlash = fullPath.find_last_of("\\/");
        if (lastSlash != std::string::npos)
        {
            dirPath = fullPath.substr(0, lastSlash);
        }
        else
        {
            dirPath = ".";
        }
        return dirPath + "\\config.ini";
    }

    void Load()
    {
        char path[MAX_PATH];
        HMODULE hm = NULL;
        GetModuleHandleExA(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT,
                           (LPCSTR)&g_Config, &hm);
        GetModuleFileNameA(hm, path, sizeof(path));

        std::string fullPath = path;
        std::string dirPath;

        size_t lastSlash = fullPath.find_last_of("\\/");
        if (lastSlash != std::string::npos)
        {
            dirPath = fullPath.substr(0, lastSlash);
        }
        else
        {
            dirPath = ".";
        }

        std::string cfgPath = dirPath + "\\config.ini";
        LPCSTR file = cfgPath.c_str();
'@ -NewValue @'
    static std::wstring AsciiToWide(LPCSTR text)
    {
        if (!text) return L"";
        std::wstring result;
        for (const unsigned char* p = reinterpret_cast<const unsigned char*>(text); *p; ++p)
        {
            result.push_back(static_cast<wchar_t>(*p));
        }
        return result;
    }

    int ReadInt(LPCSTR section, int defaultVal, LPCWSTR file)
    {
        std::wstring wSection = AsciiToWide(section);
        return static_cast<int>(GetPrivateProfileIntW(wSection.c_str(), L"Value", defaultVal, file));
    }

    float ReadFloat(LPCSTR section, float defaultVal, LPCWSTR file)
    {
        std::wstring wSection = AsciiToWide(section);
        wchar_t buf[64] = {};
        wchar_t defStr[64] = {};
        swprintf_s(defStr, L"%f", defaultVal);
        GetPrivateProfileStringW(wSection.c_str(), L"Value", defStr, buf, 64, file);
        return static_cast<float>(_wtof(buf));
    }

    void ReadString(LPCSTR section, LPCSTR defaultVal, char* outBuf, int size, LPCWSTR file)
    {
        if (!outBuf || size <= 0) return;
        std::wstring wSection = AsciiToWide(section);
        std::wstring wDefault = AsciiToWide(defaultVal);
        wchar_t wBuf[512] = {};
        GetPrivateProfileStringW(wSection.c_str(), L"Value", wDefault.c_str(), wBuf, 512, file);
        int written = WideCharToMultiByte(CP_UTF8, 0, wBuf, -1, outBuf, size, nullptr, nullptr);
        if (written <= 0)
        {
            outBuf[0] = '\0';
        }
    }

    void WriteFloat(LPCSTR section, float value, LPCWSTR file)
    {
        std::wstring wSection = AsciiToWide(section);
        wchar_t buf[32] = {};
        swprintf_s(buf, L"%.1f", value);
        WritePrivateProfileStringW(wSection.c_str(), L"Value", buf, file);
    }

    void WriteInt(LPCSTR section, int value, LPCWSTR file)
    {
        std::wstring wSection = AsciiToWide(section);
        wchar_t buf[32] = {};
        swprintf_s(buf, L"%d", value);
        WritePrivateProfileStringW(wSection.c_str(), L"Value", buf, file);
    }

    std::wstring GetConfigPathW()
    {
        wchar_t path[MAX_PATH] = {};
        HMODULE hm = NULL;
        GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT,
                           reinterpret_cast<LPCWSTR>(&g_Config), &hm);
        GetModuleFileNameW(hm, path, MAX_PATH);

        std::wstring fullPath = path;
        std::wstring dirPath;
        size_t lastSlash = fullPath.find_last_of(L"\\/");
        if (lastSlash != std::wstring::npos)
        {
            dirPath = fullPath.substr(0, lastSlash);
        }
        else
        {
            dirPath = L".";
        }
        return dirPath + L"\\config.ini";
    }

    std::string GetConfigPath()
    {
        std::wstring wide = GetConfigPathW();
        int uLen = WideCharToMultiByte(CP_UTF8, 0, wide.c_str(), -1, nullptr, 0, nullptr, nullptr);
        if (uLen <= 1) return "config.ini";
        std::string utf8(static_cast<size_t>(uLen - 1), '\0');
        WideCharToMultiByte(CP_UTF8, 0, wide.c_str(), -1, utf8.data(), uLen, nullptr, nullptr);
        return utf8;
    }

    void Load()
    {
        std::wstring cfgPath = GetConfigPathW();
        LPCWSTR file = cfgPath.c_str();
'@

# 3. Core/dllmain.cpp: Unicode heartbeat.log path and GetFileAttributesExW hot-reload polling.
$dllMainPath = Join-Path $root 'FufuLauncher.UnlockerIsland\Core\dllmain.cpp'
Replace-Exact -FilePath $dllMainPath -Description 'Unicode g_LogPath declaration' -OldValue @'
static std::string g_LogPath;
'@ -NewValue @'
static std::filesystem::path g_LogPath;
'@

Replace-Exact -FilePath $dllMainPath -Description 'Unicode GetFileLastWriteTime' -OldValue @'
inline FILETIME GetFileLastWriteTime(const std::string& path)
{
    FILETIME lastWriteTime = {0, 0};
    WIN32_FILE_ATTRIBUTE_DATA fileInfo;
    if (GetFileAttributesExA(path.c_str(), GetFileExInfoStandard, &fileInfo))
    {
        lastWriteTime = fileInfo.ftLastWriteTime;
    }
    return lastWriteTime;
}
'@ -NewValue @'
inline FILETIME GetFileLastWriteTime(const std::wstring& path)
{
    FILETIME lastWriteTime = {0, 0};
    WIN32_FILE_ATTRIBUTE_DATA fileInfo;
    if (GetFileAttributesExW(path.c_str(), GetFileExInfoStandard, &fileInfo))
    {
        lastWriteTime = fileInfo.ftLastWriteTime;
    }
    return lastWriteTime;
}
'@

Replace-Exact -FilePath $dllMainPath -Description 'Unicode MainWorker log & config polling' -OldValue @'
void MainWorker(HMODULE hMod)
{
    char dllPath[MAX_PATH];
    GetModuleFileNameA(hMod, dllPath, MAX_PATH);
    g_LogPath = dllPath;
    size_t lastSlash = g_LogPath.find_last_of("\\/");
    if (lastSlash != std::string::npos)
        g_LogPath = g_LogPath.substr(0, lastSlash + 1);
    g_LogPath += "heartbeat.log";
    LogToFile("=== DLL Loaded (local-only build) ===");
'@ -NewValue @'
void MainWorker(HMODULE hMod)
{
    wchar_t dllPath[MAX_PATH] = {};
    GetModuleFileNameW(hMod, dllPath, MAX_PATH);
    std::filesystem::path modulePath(dllPath);
    g_LogPath = modulePath.has_parent_path() ? (modulePath.parent_path() / L"heartbeat.log") : std::filesystem::path(L"heartbeat.log");
    LogToFile("=== DLL Loaded (local-only build) ===");
'@

Replace-Exact -FilePath $dllMainPath -Description 'Unicode configPath polling variable' -OldValue @'
    std::string configPath = Config::GetConfigPath();
    FILETIME lastConfigWriteTime = GetFileLastWriteTime(configPath);
'@ -NewValue @'
    std::wstring configPath = Config::GetConfigPathW();
    FILETIME lastConfigWriteTime = GetFileLastWriteTime(configPath);
'@

Write-Host 'PASS: All FufuLauncher.UnlockerIsland-Lite patches applied cleanly.'
