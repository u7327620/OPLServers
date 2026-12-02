<#
.SYNOPSIS  Read-only. Print a remote text file.
.EXAMPLE   .\scripts\cat.ps1 -Server syd1-public -Path /server_configuration.json
#>
param([Parameter(Mandatory)][string]$Server, [Parameter(Mandatory)][string]$Path)
. "$PSScriptRoot\_common.ps1"

$s = @(Resolve-Targets $Server)[0]
Invoke-Ptero -Raw -Path "/servers/$($s.identifier)/files/contents?file=$(Enc (Normalize-Remote $Path))"
