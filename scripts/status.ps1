<#
.SYNOPSIS  Read-only. Power state and resource usage for one or more servers.
.EXAMPLE   .\scripts\status.ps1            # all servers
.EXAMPLE   .\scripts\status.ps1 -Server league
#>
param([string[]]$Server = @('all'))
. "$PSScriptRoot\_common.ps1"

Resolve-Targets $Server | ForEach-Object {
    $r = Get-Resources $_.identifier
    [pscustomobject]@{
        alias   = $_.alias
        state   = $r.current_state
        cpu     = '{0:N1}%' -f $r.resources.cpu_absolute
        memMiB  = [math]::Round($r.resources.memory_bytes / 1MB, 1)
        diskMiB = [math]::Round($r.resources.disk_bytes / 1MB, 1)
        uptime  = [timespan]::FromMilliseconds($r.resources.uptime).ToString('d\.hh\:mm\:ss')
    }
} | Format-Table -AutoSize
