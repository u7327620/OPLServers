<#
.SYNOPSIS  List servers visible to the API key. -Sync fills identifiers into servers.json.
           Addresses are only printed, never saved: servers.json is in a public repo.
.EXAMPLE   .\scripts\servers.ps1
.EXAMPLE   .\scripts\servers.ps1 -Sync
#>
param([switch]$Sync)
. "$PSScriptRoot\_common.ps1"

$api = @()
$page = 1
do {
    $r = Invoke-Ptero -Path "?per_page=100&page=$page"
    $api += @($r.data | ForEach-Object { $_.attributes })
    $page++
} while ($r.meta.pagination.current_page -lt $r.meta.pagination.total_pages)

$rows = foreach ($a in $api) {
    $alloc = @($a.relationships.allocations.data | ForEach-Object { $_.attributes } | Where-Object is_default)[0]
    [pscustomobject]@{
        name       = $a.name
        identifier = $a.identifier
        address    = if ($alloc) { "$(if ($alloc.ip_alias) { $alloc.ip_alias } else { $alloc.ip }):$($alloc.port)" } else { '' }
    }
}
$rows | Format-Table -AutoSize

if ($Sync) {
    $local = Get-ServerList
    foreach ($row in $rows) {
        $match = $local | Where-Object { $_.name -eq $row.name -or ($_.identifier -and $_.identifier -eq $row.identifier) }
        if ($match) {
            $match.identifier = $row.identifier
            $match.name = $row.name
        } else {
            Write-Warning "API server '$($row.name)' is not in servers.json - added with alias '$($row.identifier)'. Rename the alias/role by hand."
            $local += [pscustomobject]@{ alias = $row.identifier; name = $row.name; role = 'unknown'; identifier = $row.identifier }
        }
    }
    # Never keep server IPs in the tracked file.
    $local = @($local | Select-Object -Property * -ExcludeProperty address)
    foreach ($l in $local | Where-Object { $_.name -notin $rows.name }) { Write-Warning "servers.json entry '$($l.alias)' ($($l.name)) not found in the API." }
    Save-ServerList $local
    Write-Host "servers.json updated."
}
