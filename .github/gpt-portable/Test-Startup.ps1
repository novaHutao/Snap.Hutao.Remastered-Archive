# Start our packaged build with the normal first-run profile on the hosted worker.
$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted') { throw 'Requires a hosted test worker' }
. "$PSScriptRoot/LocalSyncFixture.ps1"
$root = (Resolve-Path "$PSScriptRoot/package").Path
$exe = "$root\App\Snap.Hutao.Remastered.exe"
$start = Get-Date
$window = $null
$state = ''
$stable = 0
try {
    New-LocalSyncFixture $root
    $p = Start-Process "$root/Snap.Hutao.Portable.exe" -ArgumentList '--skip-update-check' -PassThru -WorkingDirectory $root
    if (!$p.WaitForExit(60000) -or $p.ExitCode -ne 0) { throw 'Launcher failed' }
    Confirm-LocalSyncFixture $root
    Write-Output '::notice::First-run local recovery succeeded with inert fixtures and a pinned updater'
    # A splash or changelog window can lose the main-window handle. Require
    # ten consecutive samples of the actual application window on the same PID.
    for ($i = 0; $i -lt 65; $i++) {
        Start-Sleep 1
        if ($window -and $window.HasExited) {
            Write-Output "::notice::First-run process $($window.Id) exited with $($window.ExitCode)"
            if ($stable -gt 0) { throw 'First-run application exited after showing the versioned window' }
            $window = $null
            $stable = 0
        }
        if (!$window) {
            $window = Get-Process -Name Snap.Hutao.Remastered -ErrorAction SilentlyContinue |
                Where-Object { $_.Path -eq $exe } | Select-Object -First 1
            if (!$window) { continue }
        }
        $window.Refresh()
        $hasWindow = $window.MainWindowHandle -ne 0
        $correct = $hasWindow -and $window.MainWindowTitle.Contains('Snap.Hutao.Remastered-Archive') -and $window.MainWindowTitle.Contains('2.0.0.101')
        $responsive = $hasWindow -and $window.Responding
        $hasDb = Test-Path "$root/Snap.Hutao.Data/Userdata.db"
        $next = "PID=$($window.Id) window=$hasWindow version=$correct responding=$responsive profile=$hasDb"
        if ($state -ne $next) {
            Write-Output "::notice::Startup sample $i $next"
            $state = $next
        }
        if ($correct -and $responsive -and $hasDb) {
            $stable++
            if ($stable -ge 10) { break }
        } else { $stable = 0 }
    }
    if ($stable -lt 10) { throw "No stable 2.0.0.101 window with isolated profile. Last sample $state" }
    Write-Output '::notice::Window 2.0.0.101 stayed responsive with isolated profile for ten consecutive samples'
} catch {
    Write-Output "::error::Startup line $($_.InvocationInfo.ScriptLineNumber) $($_.Exception.Message -replace '[\r\n]+',' ')"
    Start-Sleep 2
    $events = Get-WinEvent -FilterHashtable @{LogName='Application';Id=1000,1001,1026;StartTime=$start} -ErrorAction SilentlyContinue
    foreach ($event in $events) {
        if ($event.Message -notmatch 'Snap\.Hutao\.Remastered') { continue }
        if ($event.Id -eq 1000) {
            $values = $event.Properties.Value
            Write-Output "::notice::Module $($values[3]) error $($values[6]) offset $($values[7])"
            continue
        }
        $codes = [regex]::Matches($event.Message,'(?i)\b(?:0x)?[0-9a-f]{8}\b|[\w.]+Exception\b|[\w.]+\.dll\b').Value |
            Select-Object -Unique -First 12
        Write-Output "::notice::Application event $($event.Id) $($codes -join ' ')"
    }
    exit 1
} finally {
    if ($window -and !$window.HasExited) {
        $null = $window.CloseMainWindow()
        if (!$window.WaitForExit(8000)) { $window.Kill(); $null = $window.WaitForExit(5000) }
    }
}
