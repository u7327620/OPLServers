<#
.SYNOPSIS  Read-only on the server. Downloads a remote file or directory into mirror\<alias>\...
.EXAMPLE   .\scripts\pull.ps1 -Server all -Path /server_configuration.json
.EXAMPLE   .\scripts\pull.ps1 -Server syd1-public -Path /Plugins -Recurse
#>
param(
    [Parameter(Mandatory)][string[]]$Server,
    [Parameter(Mandatory)][string]$Path,
    [switch]$Recurse,
    [long]$MaxBytes = 50MB
)
. "$PSScriptRoot\_common.ps1"

function Pull-Dir($s, [string]$dir) {
    foreach ($e in Get-RemoteListing $s.identifier $dir) {
        $child = ($dir.TrimEnd('/') + '/' + $e.name)
        if ($e.is_file) {
            if ($e.size -gt $MaxBytes) { Write-Warning "skip $child ($($e.size) bytes > MaxBytes)"; continue }
            [void](Get-RemoteFile $s.identifier $child (Mirror-Path $s.alias $child))
            Write-Host "  $child"
        } elseif ($Recurse) { Pull-Dir $s $child }
    }
}

$remote = Normalize-Remote $Path
foreach ($s in Resolve-Targets $Server) {
    Write-Host "[$($s.alias)]"
    $parentListing = Get-RemoteListing $s.identifier (Remote-Dir $remote)
    $entry = $parentListing | Where-Object { $_.name -eq ($remote -split '/')[-1] }
    if ($remote -eq '/' -or ($entry -and -not $entry.is_file)) {
        Pull-Dir $s $remote
    } elseif ($entry) {
        [void](Get-RemoteFile $s.identifier $remote (Mirror-Path $s.alias $remote))
        Write-Host "  $remote -> $(Mirror-Path $s.alias $remote)"
    } else {
        Write-Warning "  $remote not found"
    }
}
