# Shared helpers for the OPL Puck Pterodactyl scripts. Dot-sourced by every script.
$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$script:Root = Split-Path -Parent $PSScriptRoot
$script:ServersFile = Join-Path $Root 'servers.json'
$script:TextExtensions = @('.json', '.cfg', '.txt', '.ini', '.yml', '.yaml', '.xml', '.toml', '.properties', '.conf', '.csv', '.md', '.sh', '.log')

# --- config -----------------------------------------------------------------
function Read-DotEnv {
    $path = Join-Path $Root 'api.env'
    if (-not (Test-Path $path)) { throw "api.env not found at $path. It needs API_KEY and PANEL_ADDRESS (see api.env.example)." }
    $vars = @{}
    foreach ($line in Get-Content $path) {
        if ($line -match '^\s*#' -or $line -notmatch '=') { continue }
        $k, $v = $line -split '=', 2
        $vars[$k.Trim()] = $v.Trim().Trim('"').Trim("'")
    }
    if (-not $vars.API_KEY -or $vars.API_KEY -like '*your*') { throw "API_KEY is not set in api.env" }
    if (-not $vars.PANEL_ADDRESS -or $vars.PANEL_ADDRESS -like '*your*') { throw "PANEL_ADDRESS is not set in api.env (the dashboard address, e.g. https://panel.example.com)" }
    $addr = $vars.PANEL_ADDRESS.TrimEnd('/')
    if ($addr -notmatch '^https?://') { $addr = "https://$addr" }
    $vars.PANEL_URL = $addr
    return $vars
}
$script:Cfg = Read-DotEnv

function Get-ServerList {
    return @((Get-Content $ServersFile -Raw | ConvertFrom-Json).servers)
}

function Save-ServerList($servers) {
    @{ servers = @($servers) } | ConvertTo-Json -Depth 5 | Set-Content -Encoding UTF8 $ServersFile
}

# Accepts aliases, roles (league/pugs/public), 'all', or comma-separated mixes.
function Resolve-Targets([string[]]$Server) {
    $all = Get-ServerList
    $tokens = @($Server | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim() } | Where-Object { $_ })
    if (-not $tokens) { throw 'No -Server given. Use an alias, a role (league/pugs/public), or all.' }
    $out = @()
    foreach ($t in $tokens) {
        $m = @(if ($t -eq 'all') { $all } else { $all | Where-Object { $_.alias -eq $t -or $_.role -eq $t -or $_.identifier -eq $t } })
        if (-not $m) { throw "Unknown server '$t'. Known aliases: $(($all.alias) -join ', ')" }
        $out += $m
    }
    $out = @($out | Sort-Object alias -Unique)
    foreach ($s in $out) {
        if (-not $s.identifier) { throw "Server '$($s.alias)' has no identifier yet. Run scripts\servers.ps1 -Sync first." }
    }
    return $out
}

# --- API --------------------------------------------------------------------
function Invoke-Ptero {
    param([string]$Method = 'GET', [string]$Path, $Body, [switch]$Raw)
    $params = @{
        Method          = $Method
        Uri             = "$($Cfg.PANEL_URL)/api/client$Path"
        Headers         = @{ Authorization = "Bearer $($Cfg.API_KEY)"; Accept = 'application/json' }
        UseBasicParsing = $true
    }
    if ($null -ne $Body) {
        $params.Body = ($Body | ConvertTo-Json -Depth 10 -Compress)
        $params.ContentType = 'application/json'
    }
    try {
        if ($Raw) { return (Invoke-WebRequest @params).Content }
        return Invoke-RestMethod @params
    } catch {
        $code = $null
        if ($_.Exception.Response) { $code = [int]$_.Exception.Response.StatusCode }
        throw "API $Method $Path failed (HTTP $code): $($_.Exception.Message)"
    }
}

function Enc([string]$s) { [uri]::EscapeDataString($s) }

function Get-RemoteListing($Id, [string]$Dir) {
    $r = Invoke-Ptero -Path "/servers/$Id/files/list?directory=$(Enc $Dir)"
    return @($r.data | ForEach-Object { $_.attributes })
}

# Checks by walking the listings from /: the panel answers 500, not 404, for missing paths.
function Test-RemoteFile($Id, [string]$Remote) {
    $parts = @($Remote.Trim('/') -split '/')
    $dir = '/'
    for ($i = 0; $i -lt $parts.Count; $i++) {
        $last = $i -eq $parts.Count - 1
        $hit = @(Get-RemoteListing $Id $dir | Where-Object { $_.name -ceq $parts[$i] -and [bool]$_.is_file -eq $last })
        if (-not $hit.Count) { return $false }
        $dir = $dir.TrimEnd('/') + '/' + $parts[$i]
    }
    return $true
}

# Returns $true if downloaded, $false if the remote file does not exist.
function Get-RemoteFile($Id, [string]$Remote, [string]$OutFile) {
    try {
        $r = Invoke-Ptero -Path "/servers/$Id/files/download?file=$(Enc $Remote)"
    } catch {
        if ($_ -match 'HTTP 404') { return $false }
        throw
    }
    New-Item -ItemType Directory -Force (Split-Path -Parent $OutFile) | Out-Null
    try {
        Invoke-WebRequest -Uri $r.attributes.url -OutFile $OutFile -UseBasicParsing
    } catch {
        # Keep the signed URL out of the error; only a file confirmed absent counts as "does not exist".
        $msg = $_.Exception.Message
        if (-not (Test-RemoteFile $Id $Remote)) { return $false }
        throw "Download of $Remote failed: $msg"
    }
    return $true
}

# Uploads $Local into $RemoteDir; remote file name = local file name.
function Send-RemoteFile($Id, [string]$Local, [string]$RemoteDir) {
    $r = Invoke-Ptero -Path "/servers/$Id/files/upload"
    $url = "$($r.attributes.url)&directory=$(Enc $RemoteDir)"
    $out = & curl.exe -sS -f -X POST -F "files=@$Local" $url 2>&1
    if ($LASTEXITCODE -ne 0) { throw "Upload of $Local failed: $out" }
}

function Get-Resources($Id) { (Invoke-Ptero -Path "/servers/$Id/resources").attributes }

# --- paths ------------------------------------------------------------------
function Normalize-Remote([string]$p) { '/' + ($p -replace '\\', '/').TrimStart('/') }
function Remote-Dir([string]$p) { $d = ($p -replace '/[^/]*$', ''); if (-not $d) { '/' } else { $d } }
function Mirror-Path($alias, [string]$remote) { Join-Path $Root ("mirror\$alias" + ($remote -replace '/', '\')) }
function Is-TextFile([string]$p) { $TextExtensions -contains [IO.Path]::GetExtension($p).ToLower() }
function Hash([string]$p) { (Get-FileHash -Algorithm SHA256 $p).Hash }
function New-TempDir { $d = Join-Path ([IO.Path]::GetTempPath()) ("oplpuck-" + [guid]::NewGuid().ToString('N')); New-Item -ItemType Directory $d | Out-Null; $d }
