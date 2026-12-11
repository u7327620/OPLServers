<#
.SYNOPSIS  CHANGES THE SERVER (only with -Apply). Renames one remote file within its folder, e.g. to disable a plugin DLL.
           Without -Apply it is a dry run. Refuses if the source is missing or the new name already exists.
           With -Apply: renames, then lists the folder again to verify. Does NOT restart.
           Undo: run it again with the names swapped.
.EXAMPLE   .\scripts\rename.ps1 -Server bne2-public -Path /Plugins/ShootingDrill/ShootingDrill.dll -NewName ShootingDrill.dll.disabled
#>
param(
    [Parameter(Mandatory)][string[]]$Server,
    [Parameter(Mandatory)][string]$Path,
    [Parameter(Mandatory)][ValidatePattern('^[^/\\]+$')][string]$NewName,
    [switch]$Apply
)
. "$PSScriptRoot\_common.ps1"

$remote = Normalize-Remote $Path
$dir = Remote-Dir $remote
$old = ($remote -split '/')[-1]
$failed = $false

foreach ($s in Resolve-Targets $Server) {
    $label = "[$($s.alias)] $remote -> $NewName"
    if (-not (Test-RemoteFile $s.identifier $remote)) { Write-Warning "$label : source not found"; $failed = $true; continue }
    if (@(Get-RemoteListing $s.identifier $dir | Where-Object { $_.name -ceq $NewName }).Count) { Write-Warning "$label : target name already exists"; $failed = $true; continue }
    if (-not $Apply) { Write-Host "DRY RUN $label" -ForegroundColor Yellow; continue }

    Invoke-Ptero -Method PUT -Path "/servers/$($s.identifier)/files/rename" -Body @{ root = $dir; files = @(@{ from = $old; to = $NewName }) } | Out-Null
    $names = @(Get-RemoteListing $s.identifier $dir | ForEach-Object { $_.name })
    if ($names -ccontains $NewName -and $names -cnotcontains $old) { Write-Host "RENAMED + VERIFIED $label" -ForegroundColor Green }
    else { Write-Warning "VERIFY FAILED $label"; $failed = $true }
}
if ($failed) { exit 1 }
