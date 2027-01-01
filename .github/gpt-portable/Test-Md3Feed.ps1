$ErrorActionPreference = 'Stop'
$RepoFull = 'novaHutao/Snap.Hutao.Remastered-Archive'
$text = [IO.File]::ReadAllText("$PSScriptRoot/Update-Portable.cmd")
$first = $text.IndexOf('function Select-Md3Release')
$last = $text.IndexOf('function Get-LatestReleaseInfo')
. ([scriptblock]::Create($text.Substring($first, $last-$first)))

function New-TestRelease([string]$Version) {
    [pscustomobject]@{
        tag_name="$Version"; draft=$false; prerelease=$false
        html_url="https://github.com/$RepoFull/releases/tag/$Version"
        assets=@(
            @{name="Snap.Hutao.Remastered-Archive-$Version-Portable-Full-win-x64.zip";state='uploaded';size=999}
            @{name='SHA256SUMS.txt';state='uploaded';size=222}
        )
    }
}
$winui=New-TestRelease '0.1.3'
$agyMd3=New-TestRelease '1.0.0'
$md3=New-TestRelease '2.0.0'
$next=New-TestRelease '2.0.1'
$draft=New-TestRelease '2.0.5'
$draft.draft=$true
$preview=New-TestRelease '2.0.4'
$preview.prerelease=$true
$missing=New-TestRelease '2.0.3'
$missing.assets=$missing.assets[0]
$wrong=New-TestRelease '2.0.2'
$wrong.html_url=$winui.html_url
$prefixed=New-TestRelease '2.0.6'
$prefixed.tag_name='v2.0.6'
$invalid=@($winui,$agyMd3,$draft,$preview,$missing,$wrong,$prefixed,(New-TestRelease '2.0.0.101'))
$blocked=$false
try { $null=Select-Md3Release $invalid } catch { $blocked=$true }
if (!$blocked) { throw 'Invalid packages offered' }
$selected=Select-Md3Release ($invalid+@($next,$md3))
if ($selected.Version -ne '2.0.1') { throw 'Incorrect channel or ordering' }
Write-Output 'MD3 updater isolation passed'