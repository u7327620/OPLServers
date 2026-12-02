<#
.SYNOPSIS  Read-only. List a remote directory.
.EXAMPLE   .\scripts\ls.ps1 -Server syd1-public -Path /
#>
param([Parameter(Mandatory)][string]$Server, [string]$Path = '/')
. "$PSScriptRoot\_common.ps1"

$s = @(Resolve-Targets $Server)[0]
Get-RemoteListing $s.identifier (Normalize-Remote $Path) |
    Sort-Object @{ e = { $_.is_file } }, name |
    Select-Object @{ n = 'type'; e = { if ($_.is_file) { 'file' } else { 'dir' } } }, name, @{ n = 'size'; e = { $_.size } }, @{ n = 'modified'; e = { if ($_.modified_at) { ([datetime]$_.modified_at).ToString('yyyy-MM-dd HH:mm') } } } |
    Format-Table -AutoSize
