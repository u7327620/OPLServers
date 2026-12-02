# PreToolUse hook: forces a permission prompt for any shell command that could change a game server.
# Triggers on: -Apply on the OPL scripts, or direct write-type calls to the panel API.
$ErrorActionPreference = 'Stop'
$raw = [Console]::In.ReadToEnd()
try {
    $cmd = [string]($raw | ConvertFrom-Json).tool_input.command
} catch {
    $cmd = $raw   # unparseable input: scan the raw text rather than fail open
}
if (-not $cmd) { exit 0 }

$reasons = @()
if ($cmd -match '(?i)-Apply\b') { $reasons += 'uses -Apply (changes a server)' }
if ($cmd -match '(?i)/api/client' -and $cmd -match '(?i)(power|/command|files/(write|delete|rename|upload|copy|compress|decompress|chmod|create-folder|pull)|-Method\s+(POST|PUT|PATCH|DELETE)|-X\s*(POST|PUT|PATCH|DELETE))') {
    $reasons += 'calls a write endpoint of the panel API directly'
}
if (-not $reasons) { exit 0 }

@{
    hookSpecificOutput = @{
        hookEventName            = 'PreToolUse'
        permissionDecision       = 'ask'
        permissionDecisionReason = "SERVER CHANGE: this command $($reasons -join ' and '). Only approve if you already confirmed this exact change in chat."
    }
} | ConvertTo-Json -Depth 4 -Compress
exit 0
