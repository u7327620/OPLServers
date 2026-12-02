<#
.SYNOPSIS  CHANGES THE SERVER (only with -Apply). Uploads a file to one or more servers.
           Without -Apply it is a dry run: shows the diff (text) or hash/size change (binary) vs. the live file.
           With -Apply: backs up the live file to backups\<alias>\<timestamp>\..., uploads, re-downloads and verifies the hash,
           and copies the deployed file into mirror\<alias>\... . Does NOT restart - use power.ps1 for that.
.PARAMETER Local  Source file. Default: mirror\<alias>\<Path> for each server (i.e. the file you pulled and edited).
.EXAMPLE   .\scripts\push.ps1 -Server syd1-public -Path /server_configuration.json            # dry run
.EXAMPLE   .\scripts\push.ps1 -Server league -Path /Plugins/OPL.dll -Local .\artifacts\OPL.dll -Apply
#>
param(
    [Parameter(Mandatory)][string[]]$Server,
    [Parameter(Mandatory)][string]$Path,
    [string]$Local,
    [switch]$Apply
)
. "$PSScriptRoot\_common.ps1"

$remote = Normalize-Remote $Path
$remoteName = ($remote -split '/')[-1]
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$tmp = New-TempDir
$failed = $false

try {
    foreach ($s in Resolve-Targets $Server) {
        Write-Host "`n=== [$($s.alias)] $remote ===" -ForegroundColor Cyan
        $src = if ($Local) { (Resolve-Path $Local).Path } else { Mirror-Path $s.alias $remote }
        if (-not (Test-Path $src)) { Write-Warning "local source missing: $src"; $failed = $true; continue }

        $live = Join-Path $tmp "$($s.alias)-live-$remoteName"
        $exists = Get-RemoteFile $s.identifier $remote $live

        if (-not $exists) {
            Write-Host "NEW FILE (does not exist on server). Local size $((Get-Item $src).Length) bytes."
        } elseif ((Hash $live) -eq (Hash $src)) {
            Write-Host "No change - live file is identical. Skipping."
            continue
        } elseif (Is-TextFile $remote) {
            & git --no-pager diff --no-index --color=never -- $live $src
            $global:LASTEXITCODE = 0
        } else {
            Write-Host ("BINARY CHANGE  live: {0} bytes {1}`n               new:  {2} bytes {3}" -f (Get-Item $live).Length, (Hash $live).Substring(0, 12), (Get-Item $src).Length, (Hash $src).Substring(0, 12))
        }

        if (-not $Apply) { Write-Host "DRY RUN - nothing uploaded." -ForegroundColor Yellow; continue }

        if ($exists) {
            $bak = Join-Path $Root ("backups\$($s.alias)\$stamp" + ($remote -replace '/', '\'))
            New-Item -ItemType Directory -Force (Split-Path -Parent $bak) | Out-Null
            Copy-Item $live $bak
            Write-Host "backup: $bak"
        }

        # Upload uses the local file name, so stage a copy named like the remote file.
        $stageDir = Join-Path $tmp "stage-$($s.alias)"
        New-Item -ItemType Directory -Force $stageDir | Out-Null
        $staged = Join-Path $stageDir $remoteName
        Copy-Item $src $staged -Force
        Send-RemoteFile $s.identifier $staged (Remote-Dir $remote)

        $verify = Join-Path $tmp "$($s.alias)-verify-$remoteName"
        if ((Get-RemoteFile $s.identifier $remote $verify) -and (Hash $verify) -eq (Hash $src)) {
            Write-Host "UPLOADED + VERIFIED" -ForegroundColor Green
            $m = Mirror-Path $s.alias $remote
            if ($m -ne $src) { New-Item -ItemType Directory -Force (Split-Path -Parent $m) | Out-Null; Copy-Item $src $m -Force }
        } else {
            Write-Warning "VERIFY FAILED - remote hash does not match local file"
            $failed = $true
        }
    }
} finally {
    Remove-Item -Recurse -Force $tmp -ErrorAction SilentlyContinue
}
if ($failed) { exit 1 }
