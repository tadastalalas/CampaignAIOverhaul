# Keeps the Nexus page of the mod up to date. Used by .github\workflows\release.yml.
#   -Step Check : is the version of the csproj newer than the one on Nexus, and is everything ready for it? Changes nothing.
#   -Step Page  : adds the changelog of that version and updates the description. Does only what is missing, so it can run again.
# The key comes from the environment variable NEXUSMODS_API_KEY. -DryRun only says what would be sent and needs no key.
param(
    [Parameter(Mandatory)] [ValidateSet('Check', 'Page')] [string]$Step,
    [Parameter(Mandatory)] [string]$Version,   # 1.5.7.3
    [Parameter(Mandatory)] [string]$PageUrl,   # ModuleUrl of the csproj
    [string]$FileId,                           # Check: the main file on Nexus
    [switch]$Uploaded,                         # Page: this run has just uploaded the version
    [switch]$DryRun
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$api = if ($env:NEXUSMODS_API_BASE) { $env:NEXUSMODS_API_BASE } else { 'https://api.nexusmods.com/v3' }   # another one only for tests
$root = Split-Path (Split-Path $PSScriptRoot)

function Invoke-Nexus([string]$Method, [string]$Path, $Body) {
    $call = @{ Method = $Method; Uri = "$api$Path"; Headers = @{ 'User-Agent' = 'mod-release-script' }; UseBasicParsing = $true }
    if ($env:NEXUSMODS_API_KEY) { $call.Headers.apikey = $env:NEXUSMODS_API_KEY }
    if ($Body) {
        $call.Body = [Text.Encoding]::UTF8.GetBytes(($Body | ConvertTo-Json -Compress))
        $call.ContentType = 'application/json; charset=utf-8'
    }
    (Invoke-RestMethod @call).data
}

# The lines below "CAI v1.5.7.3 :" up to the next version. Nexus makes one entry of every line.
function Get-Changelog {
    $lines = [IO.File]::ReadAllLines((Join-Path $root '_Module\Changelog.txt'))
    $isInside = $false
    $found = foreach ($line in $lines) {
        if ($line -match '^\S+ v([\d.]+) ?:\s*$') { $isInside = $Matches[1] -eq $Version; continue }
        if ($isInside -and $line.Trim()) { $line.Trim() }
    }
    if (-not $found) { throw "_Module\Changelog.txt has nothing for v$Version" }
    $found -join "`n"
}

function Get-Description { [IO.File]::ReadAllText((Join-Path $root 'NexusDescription.txt')).Replace("`r`n", "`n").Trim() }

# Nexus stores line breaks its own way and leaves out the normal size 3.
function Get-Plain([string]$Text) {
    $plain = [Net.WebUtility]::HtmlDecode($Text) -replace '<br ?/?>', "`n" -replace '\[size=3\]|\[/size\]', ''
    ($plain -split "`n" | ForEach-Object { ($_ -replace '[\s\u00a0]+', ' ').Trim() } | Where-Object { $_ }) -join "`n"
}

if ($PageUrl -notmatch 'nexusmods\.com/([^/]+)/mods/(\d+)') { throw "Not a mod page on Nexus: $PageUrl" }
$mod = Invoke-Nexus GET "/games/$($Matches[1])/mods/$($Matches[2])"
$online = [version]$mod.version.TrimStart('v')
$ours = [version]$Version
Write-Host "$($mod.name): v$online on Nexus, v$ours here."

if ($Step -eq 'Check') {
    $isNew = $ours -gt $online
    if ($isNew) {
        # Everything is looked at before anything is changed.
        $null = Get-Changelog
        if (-not (Get-Description).Contains("v$Version")) { throw "NexusDescription.txt does not mention v$Version" }
        if ($DryRun) { Write-Host 'Dry run: the key and the file id are not checked.' }
        elseif (-not $env:NEXUSMODS_API_KEY) {
            Write-Host '::warning::The secret NEXUSMODS_API_KEY is missing, so nothing is published.'
            $isNew = $false
        }
        else {
            $files = @((Invoke-Nexus GET "/mods/$($mod.id)/files").mod_files)
            if ($files.id -notcontains $FileId) { throw "File $FileId is not on this page. Files there: $($files.id -join ', ')" }
        }
    }
    Write-Host "Upload: $isNew"
    if ($env:GITHUB_OUTPUT) { "upload=$("$isNew".ToLower())" >> $env:GITHUB_OUTPUT }
    return
}

if (-not $Uploaded -and $ours -ne $online) { Write-Host 'This version is not the one on Nexus, so the page stays as it is.'; return }
if (-not $DryRun -and -not $env:NEXUSMODS_API_KEY) { Write-Host 'No key, so the page stays as it is.'; return }

$known = @(Invoke-Nexus GET "/mods/$($mod.id)/changelogs") | Where-Object { $_.version -eq $Version }
if ($known) { Write-Host 'Changelog: already there.' }
else {
    $changelog = Get-Changelog
    if ($DryRun) { Write-Host "Changelog, would be added:`n$changelog" }
    else {
        $null = Invoke-Nexus POST "/mods/$($mod.id)/changelogs" @{ version = $Version; changelog = $changelog }
        Write-Host 'Changelog: added.'
    }
}

$description = Get-Description
if ((Get-Plain $description) -ceq (Get-Plain $mod.description)) { Write-Host 'Description: no change.' }
elseif ($DryRun) { Write-Host "Description, would be replaced ($($description.Length) characters)." }
else {
    $null = Invoke-Nexus PATCH "/mods/$($mod.id)" @{ description = $description }
    Write-Host 'Description: updated.'
}
