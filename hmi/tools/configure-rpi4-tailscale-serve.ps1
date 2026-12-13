[CmdletBinding()]
param(
    [string]$RemoteHost = "192.168.7.188",
    [string]$User = "rpi",
    [string]$IdentityFile,
    [switch]$SkipWindowsDnsConfiguration,
    [switch]$SkipWindowsEnvironmentUpdate
)

$ErrorActionPreference = "Stop"
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$helperPath = Join-Path $repoRoot "hmi\deploy\configure-tailscale-serve.sh"
if (-not (Test-Path -LiteralPath $helperPath -PathType Leaf)) {
    throw "Tailscale Serve helper is missing: $helperPath"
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
$remoteHelper = "/tmp/configure-tailscale-serve-$runId.sh"
$remoteAddress = "$User@$RemoteHost"

try {
    & scp @sshOptions $helperPath "${remoteAddress}:$remoteHelper"
    if ($LASTEXITCODE -ne 0) {
        throw "Uploading the Tailscale Serve helper failed."
    }

    $output = & ssh -tt @sshOptions $remoteAddress "sudo bash '$remoteHelper'"
    $exitCode = $LASTEXITCODE
    $output | ForEach-Object { $_ }
    if ($exitCode -ne 0) {
        throw "Remote Tailscale Serve configuration failed with exit code $exitCode."
    }

    $values = @{}
    foreach ($line in $output) {
        if ($line -match "^(TAILSCALE_DNS_NAME|TOUCH_HMI_URL|BROWSER_HMI_URL|SENDER_URL|BACKUP_DIR)=(.+)$") {
            $values[$matches[1]] = $matches[2].Trim()
        }
    }

    foreach ($required in @("TAILSCALE_DNS_NAME", "TOUCH_HMI_URL", "BROWSER_HMI_URL", "SENDER_URL")) {
        if ([string]::IsNullOrWhiteSpace($values[$required])) {
            throw "Remote helper did not return $required."
        }
    }

    if ($SkipWindowsDnsConfiguration) {
        "Windows Tailscale DNS was not changed because -SkipWindowsDnsConfiguration was supplied."
    }
    else {
        $tailscale = Get-Command "tailscale.exe" -ErrorAction SilentlyContinue
        if (-not $tailscale) {
            throw "tailscale.exe is required to configure Windows MagicDNS."
        }

        & $tailscale.Source set --accept-dns=true
        if ($LASTEXITCODE -ne 0) {
            throw "Enabling Windows Tailscale DNS failed."
        }

        Start-Sleep -Seconds 2
        $resolved = Resolve-DnsName $values["TAILSCALE_DNS_NAME"] -Type A -ErrorAction Stop
        if (-not ($resolved | Where-Object { $_.IPAddress })) {
            throw "Windows could not resolve the Pi MagicDNS name."
        }
        "Windows Tailscale DNS resolves $($values['TAILSCALE_DNS_NAME'])."
    }

    if ($SkipWindowsEnvironmentUpdate) {
        "Windows environment was not changed because -SkipWindowsEnvironmentUpdate was supplied."
    }
    else {
        [Environment]::SetEnvironmentVariable(
            "CONVERTER_V2_DEVICE_URL",
            $values["BROWSER_HMI_URL"],
            "User")
        [Environment]::SetEnvironmentVariable(
            "CONVERTER_V2_SENDER_URL",
            $values["SENDER_URL"],
            "User")
        "Windows user environment updated. Restart Converter V2 to load the tailnet URLs."
    }
}
finally {
    & ssh @sshOptions $remoteAddress "sudo rm -f '$remoteHelper'" 2>$null
    if ($LASTEXITCODE -ne 0) {
        Write-Warning "Remote Tailscale Serve helper cleanup failed."
    }
}
