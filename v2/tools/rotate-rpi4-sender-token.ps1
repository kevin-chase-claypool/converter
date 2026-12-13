[CmdletBinding()]
param(
    [string]$RemoteHost = "192.168.7.188",
    [string]$User = "rpi",
    [string]$IdentityFile,
    [switch]$SkipWindowsEnvironmentUpdate
)

$ErrorActionPreference = "Stop"
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$helperPath = Join-Path $repoRoot "v2\deploy\rpi4\rotate-sender-token.sh"
if (-not (Test-Path -LiteralPath $helperPath -PathType Leaf)) {
    throw "Token rotation helper is missing: $helperPath"
}

foreach ($commandName in @("ssh", "scp")) {
    if (-not (Get-Command $commandName -ErrorAction SilentlyContinue)) {
        throw "Required command '$commandName' was not found on PATH."
    }
}

$sshOptions = @("-o", "ConnectTimeout=10")
if (-not [string]::IsNullOrWhiteSpace($IdentityFile)) {
    $resolvedIdentity = (Resolve-Path -LiteralPath $IdentityFile).Path
    $sshOptions += @("-i", $resolvedIdentity)
}

$runId = [guid]::NewGuid().ToString("N")
$remoteHelper = "/tmp/rotate-rpi4-sender-token-$runId.sh"
$remoteExport = "/tmp/converter-v2-sender-token-$runId"
$remoteAddress = "$User@$RemoteHost"
$token = $null
$tokenAppliedToWindows = $false

try {
    & scp @sshOptions $helperPath "${remoteAddress}:$remoteHelper"
    if ($LASTEXITCODE -ne 0) {
        throw "Uploading the token rotation helper failed."
    }

    $exportArgument = if ($SkipWindowsEnvironmentUpdate) { "" } else { $remoteExport }
    & ssh -tt @sshOptions $remoteAddress "sudo bash '$remoteHelper' '$exportArgument'"
    if ($LASTEXITCODE -ne 0) {
        throw "Remote sender token rotation failed with exit code $LASTEXITCODE."
    }

    if (-not $SkipWindowsEnvironmentUpdate) {
        $token = (& ssh @sshOptions $remoteAddress "sudo cat '$remoteExport'").Trim()
        if ($LASTEXITCODE -ne 0 -or $token.Length -lt 32) {
            throw "Rotated token retrieval failed."
        }

        [Environment]::SetEnvironmentVariable(
            "CONVERTER_V2_SENDER_TOKEN",
            $token,
            "User")
        $tokenAppliedToWindows = $true
        "Windows user environment updated. Restart Converter V2 to load the new token."
    }
    else {
        "Windows user environment was not changed because -SkipWindowsEnvironmentUpdate was supplied."
    }
}
finally {
    $cleanup = if ($SkipWindowsEnvironmentUpdate -or $tokenAppliedToWindows) {
        "sudo rm -f '$remoteHelper' '$remoteExport'"
    }
    else {
        "sudo rm -f '$remoteHelper'"
    }
    & ssh @sshOptions $remoteAddress $cleanup 2>$null
    if ($LASTEXITCODE -ne 0) {
        Write-Warning "Remote token-rotation temporary-file cleanup failed."
    }
    if (-not $SkipWindowsEnvironmentUpdate -and
        -not $tokenAppliedToWindows -and
        -not [string]::IsNullOrWhiteSpace($token)) {
        Write-Warning "Windows token update did not complete. The root-only token export remains at $remoteExport."
    }
    $token = $null
}
