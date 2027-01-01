@echo off
setlocal
chcp 65001 >nul
set "HUTAO_UPDATER_SCRIPT=%~f0"
set "HUTAO_UPDATER_DIR=%~dp0"
set "HUTAO_UPDATER_ARGS=%*"
(powershell.exe -NoProfile -ExecutionPolicy Bypass -Command "[Console]::InputEncoding=[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false); $raw=[IO.File]::ReadAllText($env:HUTAO_UPDATER_SCRIPT,(New-Object System.Text.UTF8Encoding($false))); $m='#__HUTAO_'+'PS_PAYLOAD__'; $i=$raw.IndexOf($m); if($i -lt 0){throw 'Updater payload missing'}; & ([scriptblock]::Create($raw.Substring($i+$m.Length)))" & exit /b)
#__HUTAO_PS_PAYLOAD__
$ErrorActionPreference = 'Stop'
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
try {
    [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
} catch {
}

$RepoOwner = 'novaHutao'
$RepoName = 'Snap.Hutao.Remastered-Archive'
$RepoId = '1512115161'
$RepoFull = "$RepoOwner/$RepoName"
$ApiLatestUrl = "https://api.github.com/repos/$RepoFull/releases/latest"
$ApiRepoIdLatestUrl = "https://api.github.com/repositories/$RepoId/releases/latest"
$ApiReleasesUrl = "https://api.github.com/repos/$RepoFull/releases?per_page=30"
$ApiRepoIdReleasesUrl = "https://api.github.com/repositories/$RepoId/releases?per_page=30"
$WebLatestUrl = "https://github.com/$RepoFull/releases/latest"
$WebReleasesAtomUrl = "https://github.com/$RepoFull/releases.atom"
$UserAgent = 'Snap-Hutao-Portable-Updater/1.1'

# Parse arguments passed through the batch wrapper (silent & non-interactive by default)
$checkOnly = $false
$force = $false
$forceFull = $false
$noLaunch = $false
$silent = $true
$nonInteractive = $true
$channelOverride = $null

$rawArgs = ''
if ($null -ne $env:HUTAO_UPDATER_ARGS) {
    $rawArgs = $env:HUTAO_UPDATER_ARGS.Trim()
}
if ($rawArgs.Length -gt 0) {
    $tokens = @($rawArgs -split '\s+')
    for ($ti = 0; $ti -lt $tokens.Count; $ti++) {
        $t = $tokens[$ti].Trim('"').Trim("'").ToLowerInvariant()
        switch ($t) {
            '-checkonly'        { $checkOnly = $true }
            '--check-only'      { $checkOnly = $true }
            '/checkonly'        { $checkOnly = $true }
            '-force'            { $force = $true }
            '--force'           { $force = $true }
            '/force'            { $force = $true }
            '-full'             { $forceFull = $true }
            '--full'            { $forceFull = $true }
            '/full'             { $forceFull = $true }
            '-nolaunch'         { $noLaunch = $true }
            '--no-launch'       { $noLaunch = $true }
            '/nolaunch'         { $noLaunch = $true }
            '-silent'           { $silent = $true; $nonInteractive = $true }
            '--silent'          { $silent = $true; $nonInteractive = $true }
            '/silent'           { $silent = $true; $nonInteractive = $true }
            '-noninteractive'   { $nonInteractive = $true }
            '--non-interactive' { $nonInteractive = $true }
            '-y'                { $nonInteractive = $true }
            '/y'                { $nonInteractive = $true }
            '-interactive'      { $silent = $false; $nonInteractive = $false }
            '--interactive'     { $silent = $false; $nonInteractive = $false }
            '-channel'          {
                if ($ti + 1 -lt $tokens.Count) {
                    $ti++
                    $channelOverride = $tokens[$ti].Trim('"').Trim("'").ToLowerInvariant()
                }
            }
            '--channel'         {
                if ($ti + 1 -lt $tokens.Count) {
                    $ti++
                    $channelOverride = $tokens[$ti].Trim('"').Trim("'").ToLowerInvariant()
                }
            }
        }
    }
}

if ($silent) {
    $ProgressPreference = 'SilentlyContinue'
}

$script:UpdaterLogFile = $null
function Write-UpdaterLog {
    param([string]$Message)
    if (-not $checkOnly -and -not [string]::IsNullOrWhiteSpace($script:UpdaterLogFile)) {
        try {
            $dirPath = Split-Path -Parent $script:UpdaterLogFile
            if (-not (Test-Path -LiteralPath $dirPath)) {
                New-Item -ItemType Directory -Force -Path $dirPath | Out-Null
            }
            $line = "[$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')] $Message`n"
            [IO.File]::AppendAllText($script:UpdaterLogFile, $line, $utf8NoBom)
        } catch {
        }
    }
}

function Pause-IfInteractive {
    param([string]$Message = '按回车键退出...')
    if (-not $silent -and -not $nonInteractive -and -not $checkOnly) {
        try {
            Write-Host ''
            $null = Read-Host $Message
        } catch {
        }
    }
}

function Extract-VersionString {
    param([string]$Text)
    if ([string]::IsNullOrWhiteSpace($Text)) {
        return $null
    }
    $m = [regex]::Match($Text, '(\d+\.\d+\.\d+(?:\.\d+)?)')
    if ($m.Success) {
        return $m.Groups[1].Value
    }
    return $null
}

function Get-LocalVersionString {
    param([string]$Dir)

    $verFile = Join-Path $Dir 'portable-version.txt'
    if (Test-Path -LiteralPath $verFile) {
        try {
            $v = Extract-VersionString ([IO.File]::ReadAllText($verFile, $utf8NoBom))
            if ($v) { return $v }
        } catch {
        }
    }

    $launcherExe = Join-Path $Dir 'Snap.Hutao.Portable.exe'
    if (Test-Path -LiteralPath $launcherExe) {
        try {
            $vi = (Get-Item -LiteralPath $launcherExe).VersionInfo
            $v = Extract-VersionString $vi.ProductVersion
            if ($v) { return $v }
            $v = Extract-VersionString $vi.FileVersion
            if ($v) { return $v }
        } catch {
        }
    }

    $readmeFile = Join-Path $Dir 'README-PORTABLE.txt'
    if (Test-Path -LiteralPath $readmeFile) {
        try {
            $headLines = @(Get-Content -LiteralPath $readmeFile -TotalCount 5 -Encoding UTF8 -ErrorAction Stop)
            $v = Extract-VersionString ($headLines -join "`n")
            if ($v) { return $v }
        } catch {
        }
    }

    $leaf = Split-Path -Leaf $Dir
    $v = Extract-VersionString $leaf
    if ($v) { return $v }

    return '0.0.0.0'
}

function Test-RemoteAssetUrl {
    param([string]$Url)
    try {
        $req = [Net.HttpWebRequest]::Create($Url)
        $req.Method = 'HEAD'
        $req.AllowAutoRedirect = $true
        $req.Timeout = 15000
        $req.UserAgent = $UserAgent
        $resp = $req.GetResponse()
        try {
            $code = [int]$resp.StatusCode
            $len = [long]$resp.ContentLength
            if ($code -ge 200 -and $code -lt 300) {
                return [pscustomobject]@{ Exists = $true; Size = $len }
            }
        } finally {
            $resp.Close()
        }
    } catch {
        $errResp = $_.Exception.Response
        if ($null -ne $errResp) {
            try { $errResp.Close() } catch {}
        }
    }
    return [pscustomobject]@{ Exists = $false; Size = [long]0 }
}

function Resolve-ReleaseAssetsByTag {
    param(
        [string]$CanonicalRepoUrl,
        [string]$Tag,
        [string]$VerStr
    )
    $baseDl = "$CanonicalRepoUrl/releases/download/$Tag"
    $assetMap = @{}
    foreach ($pair in @(
        @("Snap.Hutao.Remastered-Archive-$VerStr-Portable-Update-win-x64.zip", "Snap.Hutao.Remastered-$VerStr-Portable-Update-win-x64.zip"),
        @("Snap.Hutao.Remastered-Archive-$VerStr-Portable-Full-win-x64.zip", "Snap.Hutao.Remastered-$VerStr-Portable-Full-win-x64.zip"),
        @('SHA256SUMS.txt')
    )) {
        foreach ($name in $pair) {
            $url = "$baseDl/$name"
            $probe = Test-RemoteAssetUrl $url
            if ($probe.Exists) {
                $assetMap[$name] = [pscustomobject]@{
                    Name = $name
                    Url  = $url
                    Size = $probe.Size
                }
                break
            }
        }
    }
    return $assetMap
}

function Get-TrackLatestReleaseInfo {
    param([int]$ExpectedMajor)

    $apiHeaders = @{
        'User-Agent' = $UserAgent
        'Accept'     = 'application/vnd.github+json'
    }
    $apiCandidates = @(
        @{ Source = 'api-list'; Url = $ApiReleasesUrl },
        @{ Source = 'api-id-list'; Url = $ApiRepoIdReleasesUrl }
    )
    $lastApiError = $null
    foreach ($ep in $apiCandidates) {
        try {
            $list = Invoke-RestMethod -Uri $ep.Url -Headers $apiHeaders -TimeoutSec 20
            if ($null -ne $list) {
                $bestRel = $null
                $bestVer = $null
                $bestVerStr = $null
                foreach ($rel in @($list)) {
                    if ($null -eq $rel) { continue }
                    if ($rel.draft -eq $true -or $rel.prerelease -eq $true) { continue }
                    $verStr = Extract-VersionString $rel.tag_name
                    if (-not $verStr) { continue }
                    $parsedVer = [Version]$verStr
                    if ($parsedVer.Major -ne $ExpectedMajor) { continue }
                    if ($null -eq $bestVer -or $parsedVer -gt $bestVer) {
                        $bestRel = $rel
                        $bestVer = $parsedVer
                        $bestVerStr = $verStr
                    }
                }
                if ($null -ne $bestRel) {
                    $assetMap = @{}
                    if ($null -ne $bestRel.assets) {
                        foreach ($a in $bestRel.assets) {
                            $assetMap[$a.name] = [pscustomobject]@{
                                Name = [string]$a.name
                                Url  = [string]$a.browser_download_url
                                Size = [long]$a.size
                            }
                        }
                    }
                    return [pscustomobject]@{
                        Source  = [string]$ep.Source
                        Tag     = [string]$bestRel.tag_name
                        Version = $bestVerStr
                        Assets  = $assetMap
                        HtmlUrl = [string]$bestRel.html_url
                    }
                }
            }
        } catch {
            $lastApiError = $_.Exception.Message
        }
    }
    if ($lastApiError) {
        Write-Host "[提示] GitHub API 暂不可用（$lastApiError），尝试使用 Releases Atom 源检测..." -ForegroundColor Yellow
    }

    # Zero-rate-limit Atom feed fallback (never falls back to /releases/latest).
    try {
        $resp = Invoke-WebRequest -Uri $WebReleasesAtomUrl -UseBasicParsing -TimeoutSec 20 -Headers @{ 'User-Agent' = $UserAgent }
        $xmlText = [string]$resp.Content
        $bestTag = $null
        $bestVer = $null
        $bestVerStr = $null
        $matches = [regex]::Matches($xmlText, '/releases/tag/(v?(\d+\.\d+\.\d+(?:\.\d+)?))', [Text.RegularExpressions.RegexOptions]::IgnoreCase)
        foreach ($m in $matches) {
            $tagCandidate = $m.Groups[1].Value
            $verStrCandidate = $m.Groups[2].Value
            $parsedVer = [Version]$verStrCandidate
            if ($parsedVer.Major -ne $ExpectedMajor) { continue }
            if ($null -eq $bestVer -or $parsedVer -gt $bestVer) {
                $bestTag = $tagCandidate
                $bestVer = $parsedVer
                $bestVerStr = $verStrCandidate
            }
        }
        if ($bestTag) {
            $canonicalRepoUrl = "https://github.com/$RepoFull"
            $assetMap = Resolve-ReleaseAssetsByTag -CanonicalRepoUrl $canonicalRepoUrl -Tag $bestTag -VerStr $bestVerStr
            return [pscustomobject]@{
                Source  = 'atom'
                Tag     = $bestTag
                Version = $bestVerStr
                Assets  = $assetMap
                HtmlUrl = "$canonicalRepoUrl/releases/tag/$bestTag"
            }
        }
    } catch {
        throw "无法从 GitHub Releases 检测该分支轨道的最新版本（$($_.Exception.Message)）。"
    }

    throw "未找到匹配当前版本轨道（Major=$ExpectedMajor）的已发布版本。"
}

function Get-LatestReleaseInfo {
    param([int]$ExpectedMajor = 0)

    if ($ExpectedMajor -ge 1) {
        return Get-TrackLatestReleaseInfo -ExpectedMajor $ExpectedMajor
    }

    # Primary: GitHub REST API (owner/repo, then permanent repository ID fallback)
    $apiHeaders = @{
        'User-Agent' = $UserAgent
        'Accept'     = 'application/vnd.github+json'
    }
    $apiCandidates = @(
        @{ Source = 'api'; Url = $ApiLatestUrl },
        @{ Source = 'api-id'; Url = $ApiRepoIdLatestUrl }
    )
    $lastApiError = $null
    foreach ($ep in $apiCandidates) {
        try {
            $rel = Invoke-RestMethod -Uri $ep.Url -Headers $apiHeaders -TimeoutSec 20
            if ($null -ne $rel -and -not [string]::IsNullOrWhiteSpace($rel.tag_name)) {
                $verStr = Extract-VersionString $rel.tag_name
                if ($verStr -and ([Version]$verStr).Major -eq 0) {
                    $assetMap = @{}
                    if ($null -ne $rel.assets) {
                        foreach ($a in $rel.assets) {
                            $assetMap[$a.name] = [pscustomobject]@{
                                Name = [string]$a.name
                                Url  = [string]$a.browser_download_url
                                Size = [long]$a.size
                            }
                        }
                    }
                    return [pscustomobject]@{
                        Source  = [string]$ep.Source
                        Tag     = [string]$rel.tag_name
                        Version = $verStr
                        Assets  = $assetMap
                        HtmlUrl = [string]$rel.html_url
                    }
                }
            }
        } catch {
            $lastApiError = $_.Exception.Message
        }
    }
    if ($lastApiError) {
        Write-Host "[提示] GitHub API 暂不可用（$lastApiError），尝试使用 Releases 重定向方式检测..." -ForegroundColor Yellow
    }

    # Fallback: HEAD redirect on releases/latest (avoids API rate limits; follows repo rename redirects)
    $currentUrl = $WebLatestUrl
    $canonicalRepoUrl = "https://github.com/$RepoFull"
    $tag = $null
    for ($hop = 0; $hop -lt 5; $hop++) {
        $statusCode = 0
        $location = $null
        try {
            $req = [Net.HttpWebRequest]::Create($currentUrl)
            $req.Method = 'HEAD'
            $req.AllowAutoRedirect = $false
            $req.Timeout = 20000
            $req.UserAgent = $UserAgent
            $resp = $req.GetResponse()
            try {
                $statusCode = [int]$resp.StatusCode
                $location = $resp.Headers['Location']
            } finally {
                $resp.Close()
            }
        } catch {
            $errResp = $_.Exception.Response
            if ($null -ne $errResp) {
                try {
                    $statusCode = [int]$errResp.StatusCode
                    $location = $errResp.Headers['Location']
                } finally {
                    try { $errResp.Close() } catch {}
                }
            }
            if (-not $location) {
                throw "无法连接 GitHub Releases（$($_.Exception.Message)）。"
            }
        }

        if ($statusCode -notin @(301, 302, 303, 307, 308) -or [string]::IsNullOrWhiteSpace($location)) {
            break
        }

        $nextUri = New-Object System.Uri ([Uri]$currentUrl, $location)
        if ($nextUri.Scheme -ine 'https' -or $nextUri.Host -ine 'github.com') {
            throw "GitHub Releases 返回了不受信任的跳转地址：$($nextUri.AbsoluteUri)"
        }

        $absPath = $nextUri.AbsolutePath
        $marker = '/releases/tag/'
        $markerIdx = $absPath.IndexOf($marker, [StringComparison]::OrdinalIgnoreCase)
        if ($markerIdx -ge 0) {
            $repoPath = $absPath.Substring(0, $markerIdx).TrimEnd('/')
            if (-not [string]::IsNullOrWhiteSpace($repoPath)) {
                $canonicalRepoUrl = "https://github.com$repoPath"
            }
            $rawTag = $absPath.Substring($markerIdx + $marker.Length)
            $nextSlash = $rawTag.IndexOf('/')
            if ($nextSlash -ge 0) {
                $rawTag = $rawTag.Substring(0, $nextSlash)
            }
            $tag = [Uri]::UnescapeDataString($rawTag).Trim()
            break
        }

        $currentUrl = $nextUri.AbsoluteUri
    }

    if ([string]::IsNullOrWhiteSpace($tag)) {
        throw 'GitHub Releases 未返回最新版本跳转地址。'
    }

    $verStr = Extract-VersionString $tag
    if (-not $verStr) {
        throw "无法从标签名解析版本号：$tag"
    }

    $assetMap = Resolve-ReleaseAssetsByTag -CanonicalRepoUrl $canonicalRepoUrl -Tag $tag -VerStr $verStr

    return [pscustomobject]@{
        Source  = 'redirect'
        Tag     = $tag
        Version = $verStr
        Assets  = $assetMap
        HtmlUrl = "$canonicalRepoUrl/releases/tag/$tag"
    }
}

function Get-AssetByPattern {
    param(
        [hashtable]$Assets,
        [string]$Pattern
    )
    foreach ($key in $Assets.Keys) {
        if ($key -like $Pattern) {
            return $Assets[$key]
        }
    }
    return $null
}

function Invoke-FileDownload {
    param(
        [string]$Url,
        [string]$Destination,
        [bool]$AllowResume = $true
    )
    $curlCmd = Get-Command 'curl.exe' -ErrorAction SilentlyContinue
    if ($null -ne $curlCmd) {
        $curlModeArgs = if ($silent) { @('-fsSL') } else { @('-fL', '--progress-bar') }
        $curlArgs = @() + $curlModeArgs + @('--retry', '3', '--retry-delay', '3')
        if ($AllowResume) {
            $curlArgs += @('-C', '-')
        }
        $curlArgs += @('-A', $UserAgent, '-o', $Destination, $Url)
        & $curlCmd.Source @curlArgs
        $code = $LASTEXITCODE
        if ($code -eq 33 -and $AllowResume) {
            Write-Host '[提示] 断点续传不支持，改为重新完整下载...' -ForegroundColor Yellow
            if (Test-Path -LiteralPath $Destination) {
                Remove-Item -LiteralPath $Destination -Force -ErrorAction SilentlyContinue
            }
            $retryArgs = @() + $curlModeArgs + @('--retry', '3', '--retry-delay', '3', '-A', $UserAgent, '-o', $Destination, $Url)
            & $curlCmd.Source @retryArgs
            $code = $LASTEXITCODE
        }
        if ($code -ne 0) {
            throw "curl.exe 下载失败（退出码 $code）：$Url"
        }
        return
    }

    Write-Host '[提示] 未找到 curl.exe，使用 PowerShell 内置下载...' -ForegroundColor Yellow
    Invoke-WebRequest -Uri $Url -OutFile $Destination -UseBasicParsing -Headers @{ 'User-Agent' = $UserAgent }
}

function Get-ExpectedSha256 {
    param(
        [string]$SumsPath,
        [string]$FileName
    )
    if (-not (Test-Path -LiteralPath $SumsPath)) {
        return $null
    }
    $lines = Get-Content -LiteralPath $SumsPath -ErrorAction SilentlyContinue
    foreach ($line in $lines) {
        $trimmed = $line.Trim()
        if ($trimmed -match '^([0-9a-fA-F]{64})\s+\*?(.+)$') {
            $hash = $Matches[1].ToLowerInvariant()
            $name = $Matches[2].Trim()
            if ($name -ieq $FileName) {
                return $hash
            }
        }
    }
    return $null
}

function Stop-PortableProcesses {
    param([string]$RootDir)
    $prefix = $RootDir.TrimEnd('\', '/') + '\'
    $dataDir = Join-Path $RootDir 'Snap.Hutao.Data'

    # 1. Gracefully close main UI processes running from this directory
    $mainProcs = @()
    try {
        $mainProcs = @(Get-CimInstance Win32_Process -Filter "Name = 'Snap.Hutao.Remastered.exe'" -ErrorAction SilentlyContinue |
            Where-Object { $_.ExecutablePath -and $_.ExecutablePath.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase) })
    } catch {
    }
    foreach ($mp in $mainProcs) {
        try {
            $p = Get-Process -Id $mp.ProcessId -ErrorAction SilentlyContinue
            if ($null -ne $p -and -not $p.HasExited) {
                Write-Host "正在关闭运行中的主程序（PID $($p.Id)）..."
                $null = $p.CloseMainWindow()
                $null = $p.WaitForExit(10000)
            }
        } catch {
        }
    }

    # 2. Force-stop remaining processes strictly inside this portable folder
    $names = @('Snap.Hutao.Remastered.exe', 'Snap.Hutao.Portable.exe', 'Snap.Hutao.FpsUnlocker.exe', 'Snap.Hutao.IslandLauncher.exe', 'Snap.Hutao.Remastered.FullTrust.exe')
    foreach ($name in $names) {
        $procs = @()
        try {
            $procs = @(Get-CimInstance Win32_Process -Filter "Name = '$name'" -ErrorAction SilentlyContinue |
                Where-Object { $_.ExecutablePath -and $_.ExecutablePath.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase) })
        } catch {
        }
        foreach ($proc in $procs) {
            try {
                Stop-Process -Id $proc.ProcessId -Force -ErrorAction SilentlyContinue
            } catch {
            }
        }
    }

    # 3. Stop WebView2 helper processes whose profile points to this folder's Snap.Hutao.Data
    try {
        $wv2 = @(Get-CimInstance Win32_Process -Filter "Name = 'msedgewebview2.exe'" -ErrorAction SilentlyContinue |
            Where-Object { $_.CommandLine -and $_.CommandLine.IndexOf($dataDir, [StringComparison]::OrdinalIgnoreCase) -ge 0 })
        foreach ($w in $wv2) {
            try {
                Stop-Process -Id $w.ProcessId -Force -ErrorAction SilentlyContinue
            } catch {
            }
        }
    } catch {
    }

    Start-Sleep -Milliseconds 800
}

function Expand-ArchiveFast {
    param(
        [string]$ZipPath,
        [string]$DestinationDir
    )
    if (Test-Path -LiteralPath $DestinationDir) {
        Remove-Item -LiteralPath $DestinationDir -Recurse -Force
    }
    New-Item -ItemType Directory -Force -Path $DestinationDir | Out-Null

    $sevenZip = Get-Command '7z.exe' -ErrorAction SilentlyContinue
    if ($null -eq $sevenZip) {
        foreach ($cand in @("$env:ProgramFiles\7-Zip\7z.exe", "${env:ProgramFiles(x86)}\7-Zip\7z.exe")) {
            if (Test-Path -LiteralPath $cand) {
                $sevenZip = Get-Item -LiteralPath $cand
                break
            }
        }
    }
    if ($null -ne $sevenZip) {
        $exe = if ($sevenZip.PSObject.Properties['Source']) { $sevenZip.Source } else { $sevenZip.FullName }
        & $exe x $ZipPath "-o$DestinationDir" -y | Out-Null
        if ($LASTEXITCODE -eq 0) {
            return
        }
    }

    $tarCmd = Get-Command 'tar.exe' -ErrorAction SilentlyContinue
    if ($null -ne $tarCmd) {
        & $tarCmd.Source -xf $ZipPath -C $DestinationDir 2>$null
        if ($LASTEXITCODE -eq 0) {
            return
        }
        Remove-Item -LiteralPath $DestinationDir -Recurse -Force -ErrorAction SilentlyContinue
        New-Item -ItemType Directory -Force -Path $DestinationDir | Out-Null
    }

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::ExtractToDirectory($ZipPath, $DestinationDir)
}

function Test-X64PeFile {
    param(
        [string]$FilePath,
        [bool]$ExpectDll
    )
    try {
        if (-not (Test-Path -LiteralPath $FilePath -PathType Leaf)) {
            return $false
        }
        $fs = [IO.File]::OpenRead($FilePath)
        try {
            if ($fs.Length -lt 512) { return $false }
            $buf = New-Object byte[] 4096
            $read = $fs.Read($buf, 0, [Math]::Min($buf.Length, [int]$fs.Length))
            if ($read -lt 64 -or $buf[0] -ne 0x4D -or $buf[1] -ne 0x5A) { return $false }
            $peOffset = [BitConverter]::ToInt32($buf, 0x3C)
            if ($peOffset -lt 0 -or ($peOffset + 24) -gt $fs.Length) { return $false }
            if (($peOffset + 24) -gt $read) {
                $null = $fs.Seek($peOffset, [IO.SeekOrigin]::Begin)
                $hdr = New-Object byte[] 24
                if ($fs.Read($hdr, 0, 24) -lt 24) { return $false }
                $sig = [BitConverter]::ToUInt32($hdr, 0)
                $machine = [BitConverter]::ToUInt16($hdr, 4)
                $chars = [BitConverter]::ToUInt16($hdr, 22)
            } else {
                $sig = [BitConverter]::ToUInt32($buf, $peOffset)
                $machine = [BitConverter]::ToUInt16($buf, $peOffset + 4)
                $chars = [BitConverter]::ToUInt16($buf, $peOffset + 22)
            }
            if ($sig -ne 0x4550 -or $machine -ne 0x8664) { return $false }
            $isDll = (($chars -band 0x2000) -ne 0)
            if ($ExpectDll -and -not $isDll) { return $false }
            if ((-not $ExpectDll) -and $isDll) { return $false }
            return $true
        } finally {
            $fs.Dispose()
        }
    } catch {
        return $false
    }
}

function Test-AllowedContentDeliveryFileName {
    param([string]$FileName)
    if ([string]::IsNullOrWhiteSpace($FileName)) { return $false }
    if ($FileName -ieq 'Snap.Hutao.Remastered.FullTrust.exe') { return $true }
    if ($FileName.StartsWith('Snap.Hutao.Remastered.UnlockerIsland_', [StringComparison]::OrdinalIgnoreCase) -and
        $FileName.EndsWith('.dll', [StringComparison]::OrdinalIgnoreCase)) {
        return $true
    }
    return $false
}

function Merge-LocalContentDelivery {
    param([string]$RootDir)
    $destDir = Join-Path (Join-Path $RootDir 'App') 'OfflineContentDelivery'
    $destFull = [IO.Path]::GetFullPath($destDir)
    $destExists = Test-Path -LiteralPath $destFull -PathType Container

    $seen = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
    $candidates = New-Object System.Collections.Generic.List[string]
    function Add-CandidateDir {
        param([string]$DirPath)
        if ([string]::IsNullOrWhiteSpace($DirPath)) { return }
        try {
            $full = [IO.Path]::GetFullPath($DirPath)
            if ($full -ieq $destFull) { return }
            if ((Test-Path -LiteralPath $full -PathType Container) -and $seen.Add($full)) {
                $candidates.Add($full)
            }
        } catch {
        }
    }

    Add-CandidateDir (Join-Path (Join-Path (Join-Path $RootDir 'Snap.Hutao.Data') 'Repository') 'Snap.ContentDelivery')
    Add-CandidateDir (Join-Path (Join-Path $RootDir 'Repository') 'Snap.ContentDelivery')

    $localAppData = $env:LOCALAPPDATA
    if (-not [string]::IsNullOrWhiteSpace($localAppData)) {
        Add-CandidateDir (Join-Path (Join-Path (Join-Path $localAppData 'Hutao') 'Repository') 'Snap.ContentDelivery')
        $packagesDir = Join-Path $localAppData 'Packages'
        if (Test-Path -LiteralPath $packagesDir -PathType Container) {
            try {
                $pkgDirs = @(Get-ChildItem -LiteralPath $packagesDir -Directory -Filter '*E8B6E2B3-D2A0-4435-A81D-2A16AAF405C8*' -ErrorAction SilentlyContinue)
                foreach ($pd in $pkgDirs) {
                    Add-CandidateDir (Join-Path (Join-Path (Join-Path $pd.FullName 'LocalCache') 'Local\Hutao\Repository') 'Snap.ContentDelivery')
                    Add-CandidateDir (Join-Path (Join-Path (Join-Path $pd.FullName 'LocalState') 'Repository') 'Snap.ContentDelivery')
                }
            } catch {
            }
        }
    }

    $myDocs = [Environment]::GetFolderPath('MyDocuments')
    if (-not [string]::IsNullOrWhiteSpace($myDocs)) {
        Add-CandidateDir (Join-Path (Join-Path (Join-Path $myDocs 'Hutao') 'Repository') 'Snap.ContentDelivery')
    }

    try {
        $parent = Split-Path -Parent $RootDir
        if (-not [string]::IsNullOrWhiteSpace($parent) -and (Test-Path -LiteralPath $parent -PathType Container)) {
            $siblings = @(Get-ChildItem -LiteralPath $parent -Directory -Filter '*Hutao*' -ErrorAction SilentlyContinue)
            foreach ($sib in $siblings) {
                Add-CandidateDir (Join-Path (Join-Path $sib.FullName 'App') 'OfflineContentDelivery')
                Add-CandidateDir (Join-Path (Join-Path (Join-Path $sib.FullName 'Snap.Hutao.Data') 'Repository') 'Snap.ContentDelivery')
                Add-CandidateDir (Join-Path (Join-Path $sib.FullName 'Repository') 'Snap.ContentDelivery')
            }
        }
    } catch {
    }

    $existingValid = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
    if ($destExists) {
        try {
            $curFiles = @(Get-ChildItem -LiteralPath $destFull -File -ErrorAction SilentlyContinue)
            foreach ($cf in $curFiles) {
                if (-not (Test-AllowedContentDeliveryFileName $cf.Name)) { continue }
                $isDll = $cf.Name.EndsWith('.dll', [StringComparison]::OrdinalIgnoreCase)
                if (Test-X64PeFile -FilePath $cf.FullName -ExpectDll $isDll) {
                    $null = $existingValid.Add($cf.Name)
                }
            }
        } catch {
        }
    }

    $imported = New-Object System.Collections.Generic.List[string]
    $firstSource = $null

    foreach ($cand in $candidates) {
        try {
            $files = @(Get-ChildItem -LiteralPath $cand -File -ErrorAction SilentlyContinue)
            foreach ($f in $files) {
                if (-not (Test-AllowedContentDeliveryFileName $f.Name)) { continue }
                if ($existingValid.Contains($f.Name)) { continue }
                $isDll = $f.Name.EndsWith('.dll', [StringComparison]::OrdinalIgnoreCase)
                if (-not (Test-X64PeFile -FilePath $f.FullName -ExpectDll $isDll)) { continue }

                if (-not $destExists) {
                    New-Item -ItemType Directory -Force -Path $destFull | Out-Null
                    $destExists = $true
                }

                $dstFile = Join-Path $destFull $f.Name
                $tmpFile = $dstFile + '.tmp'
                $srcHash = (Get-FileHash -LiteralPath $f.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
                Copy-Item -LiteralPath $f.FullName -Destination $tmpFile -Force
                $tmpHash = (Get-FileHash -LiteralPath $tmpFile -Algorithm SHA256).Hash.ToLowerInvariant()
                if ($srcHash -ne $tmpHash) {
                    Remove-Item -LiteralPath $tmpFile -Force -ErrorAction SilentlyContinue
                    continue
                }
                Move-Item -LiteralPath $tmpFile -Destination $dstFile -Force
                $null = $existingValid.Add($f.Name)
                $imported.Add($f.Name)
                if (-not $firstSource) { $firstSource = $cand }
            }
        } catch {
        }
    }

    if ($destExists -and $existingValid.Count -gt 0) {
        $manifestPath = Join-Path $destFull 'SHA256SUMS.txt'
        if (($imported.Count -gt 0) -or (-not (Test-Path -LiteralPath $manifestPath))) {
            $allValid = @(Get-ChildItem -LiteralPath $destFull -File -ErrorAction SilentlyContinue |
                Where-Object { (Test-AllowedContentDeliveryFileName $_.Name) -and (Test-X64PeFile -FilePath $_.FullName -ExpectDll ($_.Name.EndsWith('.dll', [StringComparison]::OrdinalIgnoreCase))) } |
                Sort-Object Name)
            $sb = New-Object System.Text.StringBuilder
            foreach ($vf in $allValid) {
                $h = (Get-FileHash -LiteralPath $vf.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
                $null = $sb.Append($h).Append('  ').Append($vf.Name).Append("`n")
            }
            $tmpManifest = $manifestPath + '.tmp'
            [IO.File]::WriteAllText($tmpManifest, $sb.ToString(), $utf8NoBom)
            Move-Item -LiteralPath $tmpManifest -Destination $manifestPath -Force
        }
    }

    if ($imported.Count -gt 0) {
        Write-Host "已自动检测到并合入本机旧版注入组件（来源: $firstSource）: $($imported -join '、')" -ForegroundColor Green
    }
}

$updaterMutex = $null
$mutexOwned = $false
$baseDir = $null
try {
    $rawDir = $env:HUTAO_UPDATER_DIR
    if ([string]::IsNullOrWhiteSpace($rawDir)) {
        $rawDir = (Get-Location).Path
    }
    $baseDir = $rawDir.TrimEnd('\', '/')
    if ($baseDir -match '^[A-Za-z]:$') {
        $baseDir = $baseDir + '\'
    }

    if (-not $checkOnly) {
        $script:UpdaterLogFile = Join-Path (Join-Path $baseDir 'Snap.Hutao.Data') 'updater.log'
        try {
            $createdNew = $false
            $updaterMutex = New-Object System.Threading.Mutex($true, 'Local\SnapHutaoPortableUpdater', [ref]$createdNew)
            if (-not $createdNew) {
                Write-UpdaterLog 'Another silent update instance is already running; exiting.'
                exit 0
            }
            $mutexOwned = $true
        } catch {
        }
        Write-UpdaterLog "Updater started (silent=$silent, force=$force, channel=$channelOverride, baseDir=$baseDir)"
    }

    Write-Host '============================================================' -ForegroundColor Cyan
    Write-Host '  Snap.Hutao.Remastered-Archive 便携版在线更新器' -ForegroundColor Cyan
    Write-Host "  仓库: $RepoFull" -ForegroundColor Cyan
    Write-Host "  目录: $baseDir" -ForegroundColor Cyan
    Write-Host '============================================================' -ForegroundColor Cyan

    $currentVerStr = Get-LocalVersionString $baseDir
    $currentVer = [Version]$currentVerStr
    Write-Host "当前本地版本: $currentVerStr"

    $expectedMajor = if ($channelOverride -eq 'md3') {
        1
    } elseif ($channelOverride -eq 'primary') {
        0
    } elseif ($currentVer.Major -ge 1) {
        $currentVer.Major
    } else {
        0
    }
    $trackLabel = if ($expectedMajor -ge 1) { 'Material Design 3 重制版' } else { 'WinUI 3 原版主线' }
    Write-Host "更新轨道    : $trackLabel"

    Write-Host '正在检查 GitHub Releases 最新版本...'
    $release = Get-LatestReleaseInfo -ExpectedMajor $expectedMajor
    $latestVerStr = $release.Version
    $latestVer = [Version]$latestVerStr
    Write-Host "远端最新版本: $($release.Tag)（来源: $($release.Source)）"

    $appDir = Join-Path $baseDir 'App'
    $metaCheck = Join-Path (Join-Path (Join-Path $appDir 'BundledMetadata') 'CHS') 'GenshinMetadata.hutaobin'
    $imgCheck = Join-Path (Join-Path $appDir 'BundledImages') 'manifest.json'
    $hasLocalResources = (Test-Path -LiteralPath $metaCheck) -and (Test-Path -LiteralPath $imgCheck)

    $updateAsset = Get-AssetByPattern $release.Assets '*-Portable-Update-win-x64.zip'
    $fullAsset = Get-AssetByPattern $release.Assets '*-Portable-Full-win-x64.zip'
    $sumsAsset = Get-AssetByPattern $release.Assets 'SHA256SUMS.txt'

    $selectedAsset = $null
    $isIncremental = $false
    if ($hasLocalResources -and (-not $forceFull) -and ($null -ne $updateAsset)) {
        $selectedAsset = $updateAsset
        $isIncremental = $true
    } elseif ($null -ne $fullAsset) {
        $selectedAsset = $fullAsset
        $isIncremental = $false
    } elseif ($null -ne $updateAsset) {
        $selectedAsset = $updateAsset
        $isIncremental = $true
    } else {
        throw "在 $($release.Tag) 中未找到可下载的便携版压缩包。"
    }

    $sizeText = ''
    if ($selectedAsset.Size -gt 0) {
        $sizeText = " ($([math]::Round($selectedAsset.Size / 1MB, 2)) MB)"
    }
    $modeLabel = if ($isIncremental) { '增量更新包（保留本地离线元数据与图标资源）' } else { '完整便携包（含全部离线元数据与图标资源）' }

    if (($latestVer.Major -eq $currentVer.Major) -and ($latestVer -le $currentVer) -and (-not $force)) {
        Write-Host ''
        Write-Host "当前已经是最新版本（$currentVerStr）。" -ForegroundColor Green
        Write-UpdaterLog "Already up to date ($currentVerStr vs $($release.Tag))."
        if ($checkOnly) {
            exit 0
        }
        $launcherExe = Join-Path $baseDir 'Snap.Hutao.Portable.exe'
        if ((Test-Path -LiteralPath $launcherExe) -and (-not $noLaunch)) {
            if ($silent -or $nonInteractive) {
                Start-Process -FilePath $launcherExe -WorkingDirectory $baseDir -ArgumentList '--skip-update-check' | Out-Null
            } else {
                $ans = Read-Host '是否直接启动程序？[Y/n]'
                if ([string]::IsNullOrWhiteSpace($ans) -or $ans.Trim().StartsWith('y', [StringComparison]::OrdinalIgnoreCase)) {
                    Start-Process -FilePath $launcherExe -WorkingDirectory $baseDir -ArgumentList '--skip-update-check' | Out-Null
                }
            }
        }
        exit 0
    }

    Write-Host ''
    Write-Host "发现可安装版本: $($release.Tag)" -ForegroundColor Green
    Write-Host "将使用: $($selectedAsset.Name)$sizeText"
    Write-Host "模式  : $modeLabel"
    Write-Host "地址  : $($selectedAsset.Url)"

    if ($checkOnly) {
        exit 0
    }

    $hasExistingInstall = (Test-Path -LiteralPath (Join-Path $baseDir 'Snap.Hutao.Portable.exe')) -or (Test-Path -LiteralPath (Join-Path $appDir 'Snap.Hutao.Remastered.exe'))
    if (-not $hasExistingInstall -and -not $nonInteractive) {
        Write-Host ''
        Write-Host '提示: 当前目录似乎尚未安装 Snap.Hutao.Remastered-Archive 便携版。' -ForegroundColor Yellow
        $ans = Read-Host "是否在当前目录下载并解压 $($release.Tag)？[y/N]"
        if (-not $ans -or -not $ans.Trim().StartsWith('y', [StringComparison]::OrdinalIgnoreCase)) {
            Write-Host '已取消。'
            exit 0
        }
    }

    $tmpDir = Join-Path $baseDir '_update_tmp'
    $stageDir = Join-Path $tmpDir 'stage'
    $backupAppDir = Join-Path $tmpDir 'App.old'
    $zipPath = Join-Path $tmpDir $selectedAsset.Name
    $sumsPath = Join-Path $tmpDir 'SHA256SUMS.txt'

    New-Item -ItemType Directory -Force -Path $tmpDir | Out-Null

    if ($null -ne $sumsAsset) {
        Write-Host '正在下载校验文件 SHA256SUMS.txt ...'
        Invoke-FileDownload -Url $sumsAsset.Url -Destination $sumsPath -AllowResume $false
    }

    $expectedHash = Get-ExpectedSha256 $sumsPath $selectedAsset.Name
    $needDownload = $true
    if ((Test-Path -LiteralPath $zipPath) -and $expectedHash) {
        $existingHash = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($existingHash -eq $expectedHash) {
            Write-Host '检测到已缓存且校验通过的安装包，跳过下载。' -ForegroundColor Green
            $needDownload = $false
        }
    }

    if ($needDownload) {
        Write-Host "正在下载 $($selectedAsset.Name)$sizeText ..."
        Invoke-FileDownload -Url $selectedAsset.Url -Destination $zipPath -AllowResume $true

        if ($expectedHash) {
            Write-Host '正在校验 SHA-256 ...'
            $actualHash = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
            if ($actualHash -ne $expectedHash) {
                Write-Host "[警告] SHA-256 不匹配（期望 $expectedHash，实际 $actualHash），删除后重新完整下载..." -ForegroundColor Yellow
                Remove-Item -LiteralPath $zipPath -Force -ErrorAction SilentlyContinue
                Invoke-FileDownload -Url $selectedAsset.Url -Destination $zipPath -AllowResume $false
                $actualHash = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
                if ($actualHash -ne $expectedHash) {
                    throw "SHA-256 校验失败（期望 $expectedHash，实际 $actualHash），已中止更新，原程序未被修改。"
                }
            }
            Write-Host 'SHA-256 校验通过。' -ForegroundColor Green
        } else {
            Write-Host '[提示] 未获取到该包的 SHA-256 校验项，跳过哈希比对。' -ForegroundColor Yellow
        }
    }

    Write-Host '正在解压更新包到临时目录...'
    Expand-ArchiveFast -ZipPath $zipPath -DestinationDir $stageDir

    $stageAppDir = Join-Path $stageDir 'App'
    $stageExe = Join-Path $stageAppDir 'Snap.Hutao.Remastered.exe'
    $stagePri = Join-Path $stageAppDir 'resources.pri'
    $stageLauncher = Join-Path $stageDir 'Snap.Hutao.Portable.exe'
    if (-not (Test-Path -LiteralPath $stageExe) -or -not (Test-Path -LiteralPath $stagePri) -or -not (Test-Path -LiteralPath $stageLauncher)) {
        throw '更新包结构校验失败（缺少 App\Snap.Hutao.Remastered.exe、resources.pri 或 Snap.Hutao.Portable.exe），已中止更新。'
    }

    Stop-PortableProcesses -RootDir $baseDir

    if (Test-Path -LiteralPath $backupAppDir) {
        Remove-Item -LiteralPath $backupAppDir -Recurse -Force
    }

    $preserveNames = @('OfflineContentDelivery')
    if ($isIncremental) {
        $preserveNames += @('BundledMetadata', 'BundledImages')
    }

    $movedPreserve = @()
    $oldAppBackedUp = $false
    $newAppInstalled = $false

    try {
        # Preserve local folders before replacing App
        if (Test-Path -LiteralPath $appDir) {
            foreach ($name in $preserveNames) {
                $src = Join-Path $appDir $name
                $dst = Join-Path $stageAppDir $name
                if (Test-Path -LiteralPath $src) {
                    if (Test-Path -LiteralPath $dst) {
                        Remove-Item -LiteralPath $dst -Recurse -Force
                    }
                    Write-Host "保留本地目录: App\$name"
                    Move-Item -LiteralPath $src -Destination $dst
                    $movedPreserve += $name
                }
            }

            $renamed = $false
            for ($attempt = 1; $attempt -le 5; $attempt++) {
                try {
                    Move-Item -LiteralPath $appDir -Destination $backupAppDir
                    $renamed = $true
                    break
                } catch {
                    if ($attempt -eq 5) { throw }
                    Write-Host "等待文件句柄释放（第 $attempt/5 次）..." -ForegroundColor Yellow
                    Stop-PortableProcesses -RootDir $baseDir
                    Start-Sleep -Seconds 1
                }
            }
            $oldAppBackedUp = $renamed
        }

        Move-Item -LiteralPath $stageAppDir -Destination $appDir
        $newAppInstalled = $true

        # Copy root files (never touch Snap.Hutao.Data or App)
        $rootItems = @(Get-ChildItem -LiteralPath $stageDir -Force)
        foreach ($item in $rootItems) {
            if ($item.Name -ieq 'App' -or $item.Name -ieq 'Snap.Hutao.Data') {
                continue
            }
            $target = Join-Path $baseDir $item.Name
            if ($item.PSIsContainer) {
                Copy-Item -LiteralPath $item.FullName -Destination $target -Recurse -Force
            } else {
                Copy-Item -LiteralPath $item.FullName -Destination $target -Force
            }
        }

        $verFile = Join-Path $baseDir 'portable-version.txt'
        $keepStageVer = $false
        if (Test-Path -LiteralPath $verFile) {
            $copiedVerStr = Extract-VersionString ([IO.File]::ReadAllText($verFile, $utf8NoBom))
            if ($copiedVerStr) {
                $copiedVer = [Version]$copiedVerStr
                if ($copiedVer.Major -eq $latestVer.Major -and $copiedVer.Minor -eq $latestVer.Minor -and $copiedVer.Build -eq $latestVer.Build -and $copiedVer -ge $latestVer) {
                    $keepStageVer = $true
                }
            }
        }
        if (-not $keepStageVer) {
            [IO.File]::WriteAllText($verFile, $latestVerStr, $utf8NoBom)
        }
    } catch {
        Write-Host "[错误] 替换文件失败，正在自动回滚: $($_.Exception.Message)" -ForegroundColor Red
        try {
            if ($newAppInstalled -and (Test-Path -LiteralPath $appDir)) {
                Move-Item -LiteralPath $appDir -Destination $stageAppDir -Force
            }
            if ($oldAppBackedUp -and (Test-Path -LiteralPath $backupAppDir)) {
                Move-Item -LiteralPath $backupAppDir -Destination $appDir -Force
            }
            foreach ($name in $movedPreserve) {
                $backSrc = Join-Path $stageAppDir $name
                $backDst = Join-Path $appDir $name
                if ((Test-Path -LiteralPath $backSrc) -and (Test-Path -LiteralPath $appDir) -and (-not (Test-Path -LiteralPath $backDst))) {
                    Move-Item -LiteralPath $backSrc -Destination $backDst -Force
                }
            }
        } catch {
            Write-Host "[严重] 自动回滚时发生异常: $($_.Exception.Message)" -ForegroundColor Red
            Write-Host "请手动检查 $tmpDir 目录。" -ForegroundColor Red
        }
        throw
    }

    Write-Host '正在清理临时更新文件...'
    try {
        Remove-Item -LiteralPath $tmpDir -Recurse -Force -ErrorAction SilentlyContinue
    } catch {
        Write-Host "[提示] 部分临时文件未能立即清理，可稍后手动删除 _update_tmp。" -ForegroundColor Yellow
    }

    try {
        Merge-LocalContentDelivery -RootDir $baseDir
    } catch {
        Write-Host "[提示] 扫描本机旧版注入组件时跳过异常: $($_.Exception.Message)" -ForegroundColor Yellow
    }

    Write-Host ''
    Write-Host "更新完成！已从 $currentVerStr 更新到 $latestVerStr。" -ForegroundColor Green
    Write-Host '个人数据目录 Snap.Hutao.Data 已完整保留。' -ForegroundColor Green
    Write-UpdaterLog "Update succeeded: $currentVerStr -> $latestVerStr ($($selectedAsset.Name))"

    if (-not $noLaunch) {
        $launcherExe = Join-Path $baseDir 'Snap.Hutao.Portable.exe'
        if (Test-Path -LiteralPath $launcherExe) {
            Write-Host '正在启动 Snap.Hutao.Remastered-Archive ...'
            Start-Process -FilePath $launcherExe -WorkingDirectory $baseDir -ArgumentList '--skip-update-check' | Out-Null
        }
    }
    exit 0
} catch {
    Write-Host ''
    Write-Host "[失败] $($_.Exception.Message)" -ForegroundColor Red
    Write-UpdaterLog "Update failed: $($_.Exception.Message)"
    if ($silent -and (-not $checkOnly) -and (-not $noLaunch) -and (-not [string]::IsNullOrWhiteSpace($baseDir))) {
        $launcherExe = Join-Path $baseDir 'Snap.Hutao.Portable.exe'
        $mainExe = Join-Path (Join-Path $baseDir 'App') 'Snap.Hutao.Remastered.exe'
        if ((Test-Path -LiteralPath $launcherExe) -and (Test-Path -LiteralPath $mainExe)) {
            try {
                Write-UpdaterLog 'Fallback: launching existing version with --skip-update-check.'
                Start-Process -FilePath $launcherExe -WorkingDirectory $baseDir -ArgumentList '--skip-update-check' | Out-Null
            } catch {
            }
        }
    }
    Pause-IfInteractive '更新未完成，按回车键退出...'
    exit 1
} finally {
    if ($null -ne $updaterMutex) {
        try {
            if ($mutexOwned) { $updaterMutex.ReleaseMutex() }
            $updaterMutex.Dispose()
        } catch {
        }
    }
}
