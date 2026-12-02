<#
.SYNOPSIS  CHANGES THE SERVER (only with -Apply). Sends a power signal: restart | start | stop | kill.
           Without -Apply it only shows current state. -Wait polls until each server is running again.
.EXAMPLE   .\scripts\power.ps1 -Server syd1-public -Signal restart -Apply -Wait
#>
param(
    [Parameter(Mandatory)][string[]]$Server,
    [ValidateSet('restart', 'start', 'stop', 'kill')][string]$Signal = 'restart',
    [switch]$Apply,
    [switch]$Wait,
    [int]$TimeoutSec = 180
)
. "$PSScriptRoot\_common.ps1"

$targets = Resolve-Targets $Server
foreach ($s in $targets) {
    $state = (Get-Resources $s.identifier).current_state
    if (-not $Apply) { Write-Host "DRY RUN [$($s.alias)] is '$state' - would send '$Signal'." -ForegroundColor Yellow; continue }
    Invoke-Ptero -Method POST -Path "/servers/$($s.identifier)/power" -Body @{ signal = $Signal } | Out-Null
    Write-Host "[$($s.alias)] '$Signal' sent (was '$state')."
}

if ($Apply -and $Wait -and $Signal -in 'restart', 'start') {
    foreach ($s in $targets) {
        $deadline = (Get-Date).AddSeconds($TimeoutSec)
        Start-Sleep -Seconds 5
        do {
            $state = (Get-Resources $s.identifier).current_state
            if ($state -eq 'running') { break }
            Start-Sleep -Seconds 3
        } while ((Get-Date) -lt $deadline)
        $color = if ($state -eq 'running') { 'Green' } else { 'Red' }
        Write-Host "[$($s.alias)] now '$state'" -ForegroundColor $color
    }
}
