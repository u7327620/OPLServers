<#
.SYNOPSIS  CHANGES THE SERVER (only with -Apply). Sends a console command to a running server.
.EXAMPLE   .\scripts\console.ps1 -Server syd1-public -Command "say Restarting in 1 minute" -Apply
#>
param(
    [Parameter(Mandatory)][string[]]$Server,
    [Parameter(Mandatory)][string]$Command,
    [switch]$Apply
)
. "$PSScriptRoot\_common.ps1"

foreach ($s in Resolve-Targets $Server) {
    if (-not $Apply) { Write-Host "DRY RUN [$($s.alias)] would send: $Command" -ForegroundColor Yellow; continue }
    Invoke-Ptero -Method POST -Path "/servers/$($s.identifier)/command" -Body @{ command = $Command } | Out-Null
    Write-Host "[$($s.alias)] sent: $Command"
}
