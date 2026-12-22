[CmdletBinding()]
param(
    [string]$RemoteHost = "192.168.7.188",
    [string]$User = "rpi",
    [string]$IdentityFile,
    [switch]$AllowDirty,
    [switch]$DryRun
)

$ErrorActionPreference = "Stop"
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$hmiRoot = Join-Path $repoRoot "hmi"
$installerPath = Join-Path $hmiRoot "deploy\install-hmi-release.sh"
$artifactRootBase = Join-Path $repoRoot "v2\artifacts\ota"

foreach ($path in @(
    (Join-Path $hmiRoot "index.html"),
    (Join-Path $hmiRoot "styles.css"),
    (Join-Path $hmiRoot "theta-turnstone-theme.css"),
    (Join-Path $hmiRoot "app.js"),
    (Join-Path $hmiRoot "live-preview.js"),
    (Join-Path $hmiRoot "plasma-renderer.js"),
    (Join-Path $hmiRoot "eta-estimator.js"),
    (Join-Path $hmiRoot "operator-controls.js"),
    (Join-Path $hmiRoot "viewport-fit.js"),
    (Join-Path $hmiRoot "sender-client.js"),
    (Join-Path $hmiRoot "server.py"),
    (Join-Path $hmiRoot "desktop\index.html"),
    (Join-Path $hmiRoot "desktop\desktop.css"),
    (Join-Path $hmiRoot "desktop\theta-turnstone-desktop.css"),
    (Join-Path $hmiRoot "desktop\desktop.js"),
    (Join-Path $hmiRoot "assets\Cinzel-VariableFont_wght.ttf"),
    (Join-Path $hmiRoot "assets\TurnstoneCinzel-Regular.ttf"),
    (Join-Path $hmiRoot "assets\OFL-Cinzel.txt"),
    (Join-Path $hmiRoot "assets\TURNSTONE-FONT-NOTICE.txt"),
    (Join-Path $hmiRoot "assets\turnstone-frame.svg"),
    (Join-Path $hmiRoot "pi\xytheta-settings-service.py"),
    (Join-Path $hmiRoot "pi\xytheta-camera-service.py"),
    (Join-Path $hmiRoot "pi\xytheta-display-power.py"),
    (Join-Path $hmiRoot "pi\xytheta-battery-guard.py"),
    (Join-Path $hmiRoot "deploy\xytheta-hmi-web.service"),
    (Join-Path $hmiRoot "deploy\xytheta-settings.service"),
    (Join-Path $hmiRoot "deploy\xytheta-camera.service"),
    (Join-Path $hmiRoot "deploy\xytheta-display-power.service"),
    (Join-Path $hmiRoot "deploy\xytheta-battery-guard.service"),
    (Join-Path $hmiRoot "deploy\xytheta-battery.modules-load.conf"),
    (Join-Path $hmiRoot "deploy\camera.env"),
    (Join-Path $hmiRoot "deploy\xytheta-hmi-kiosk.service"),
    (Join-Path $hmiRoot "deploy\labwc-autostart"),
    $installerPath
)) {
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "Required HMI deployment file is missing: $path"
    }
}

if (-not (Get-Command "tar" -ErrorAction SilentlyContinue)) {
    throw "Required command 'tar' was not found on PATH."
}

$gitStatus = git -C $repoRoot status --porcelain
if ($LASTEXITCODE -ne 0) {
    throw "Could not inspect Git status."
}
if ($gitStatus -and -not $AllowDirty) {
    throw "The worktree is dirty. Commit the OTAed code or pass -AllowDirty explicitly."
}

$commit = (git -C $repoRoot rev-parse --short=8 HEAD).Trim()
if ($LASTEXITCODE -ne 0) {
    throw "Could not resolve the current commit."
}
$timestamp = (Get-Date).ToUniversalTime().ToString("yyyyMMddHHmmss")
$dirtySuffix = if ($gitStatus) { "-dirty" } else { "" }
$releaseId = "$commit$dirtySuffix-$timestamp"
$artifactRoot = Join-Path $artifactRootBase "hmi-$releaseId"
$bundleRoot = Join-Path $artifactRoot "bundle"
$archivePath = Join-Path $artifactRoot "ConverterV2.Hmi-$releaseId.tar.gz"

if (Test-Path -LiteralPath $artifactRoot) {
    throw "OTA artifact path already exists: $artifactRoot"
}
New-Item -ItemType Directory -Path (Join-Path $bundleRoot "assets") -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $bundleRoot "deploy") -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $bundleRoot "desktop") -Force | Out-Null

Copy-Item -LiteralPath (Join-Path $hmiRoot "index.html") -Destination $bundleRoot
Copy-Item -LiteralPath (Join-Path $hmiRoot "styles.css") -Destination $bundleRoot
Copy-Item -LiteralPath (Join-Path $hmiRoot "theta-turnstone-theme.css") -Destination $bundleRoot
Copy-Item -LiteralPath (Join-Path $hmiRoot "app.js") -Destination $bundleRoot
Copy-Item -LiteralPath (Join-Path $hmiRoot "live-preview.js") -Destination $bundleRoot
Copy-Item -LiteralPath (Join-Path $hmiRoot "plasma-renderer.js") -Destination $bundleRoot
Copy-Item -LiteralPath (Join-Path $hmiRoot "eta-estimator.js") -Destination $bundleRoot
Copy-Item -LiteralPath (Join-Path $hmiRoot "operator-controls.js") -Destination $bundleRoot
Copy-Item -LiteralPath (Join-Path $hmiRoot "viewport-fit.js") -Destination $bundleRoot
Copy-Item -LiteralPath (Join-Path $hmiRoot "sender-client.js") -Destination $bundleRoot
Copy-Item -LiteralPath (Join-Path $hmiRoot "server.py") -Destination $bundleRoot
Copy-Item -Path (Join-Path $hmiRoot "desktop\*") `
    -Destination (Join-Path $bundleRoot "desktop") -Recurse -Force
Copy-Item -LiteralPath (Join-Path $hmiRoot "pi\xytheta-settings-service.py") `
    -Destination (Join-Path $bundleRoot "xytheta-settings-service.py")
Copy-Item -LiteralPath (Join-Path $hmiRoot "pi\xytheta-camera-service.py") `
    -Destination (Join-Path $bundleRoot "xytheta-camera-service.py")
Copy-Item -LiteralPath (Join-Path $hmiRoot "pi\xytheta-display-power.py") `
    -Destination (Join-Path $bundleRoot "xytheta-display-power.py")
Copy-Item -LiteralPath (Join-Path $hmiRoot "pi\xytheta-battery-guard.py") `
    -Destination (Join-Path $bundleRoot "xytheta-battery-guard.py")
Copy-Item -Path (Join-Path $hmiRoot "assets\*") `
    -Destination (Join-Path $bundleRoot "assets") -Recurse -Force
Copy-Item -LiteralPath (Join-Path $hmiRoot "deploy\xytheta-hmi-web.service") `
    -Destination (Join-Path $bundleRoot "deploy")
Copy-Item -LiteralPath (Join-Path $hmiRoot "deploy\xytheta-settings.service") `
    -Destination (Join-Path $bundleRoot "deploy")
Copy-Item -LiteralPath (Join-Path $hmiRoot "deploy\xytheta-camera.service") `
    -Destination (Join-Path $bundleRoot "deploy")
Copy-Item -LiteralPath (Join-Path $hmiRoot "deploy\xytheta-display-power.service") `
    -Destination (Join-Path $bundleRoot "deploy")
Copy-Item -LiteralPath (Join-Path $hmiRoot "deploy\xytheta-battery-guard.service") `
    -Destination (Join-Path $bundleRoot "deploy")
Copy-Item -LiteralPath (Join-Path $hmiRoot "deploy\xytheta-battery.modules-load.conf") `
    -Destination (Join-Path $bundleRoot "deploy")
Copy-Item -LiteralPath (Join-Path $hmiRoot "deploy\camera.env") `
    -Destination (Join-Path $bundleRoot "deploy")
Copy-Item -LiteralPath (Join-Path $hmiRoot "deploy\xytheta-hmi-kiosk.service") `
    -Destination (Join-Path $bundleRoot "deploy")
Copy-Item -LiteralPath (Join-Path $hmiRoot "deploy\labwc-autostart") `
    -Destination (Join-Path $bundleRoot "deploy")

[System.IO.File]::WriteAllText(
    (Join-Path $bundleRoot "BUILD_ID"),
    "$releaseId`n",
    [System.Text.UTF8Encoding]::new($false))

$checksumLines = Get-ChildItem -LiteralPath $bundleRoot -File -Recurse |
    Where-Object { $_.Name -ne "SHA256SUMS" } |
    Sort-Object FullName |
    ForEach-Object {
        $relative = [System.IO.Path]::GetRelativePath($bundleRoot, $_.FullName).Replace('\', '/')
        $hash = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
        "$hash  $relative"
    }
[System.IO.File]::WriteAllText(
    (Join-Path $bundleRoot "SHA256SUMS"),
    (($checksumLines -join "`n") + "`n"),
    [System.Text.UTF8Encoding]::new($false))

& tar -C $bundleRoot -czf $archivePath .
if ($LASTEXITCODE -ne 0) {
    throw "Creating the HMI OTA archive failed with exit code $LASTEXITCODE."
}

$archiveHash = (Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash.ToLowerInvariant()
$archiveSize = (Get-Item -LiteralPath $archivePath).Length
[pscustomobject]@{
    ReleaseId = $releaseId
    Archive = $archivePath
    Sha256 = $archiveHash
    Bytes = $archiveSize
    RemoteHost = $RemoteHost
    RemoteUser = $User
} | Format-List

if ($DryRun) {
    "Dry run complete. No files were uploaded and no remote service was changed."
    exit 0
}

foreach ($commandName in @("ssh", "scp")) {
    if (-not (Get-Command $commandName -ErrorAction SilentlyContinue)) {
        throw "Required command '$commandName' was not found on PATH."
    }
}

if ([string]::IsNullOrWhiteSpace($RemoteHost) -or $RemoteHost -match "\s") {
    throw "RemoteHost must be a single hostname or IP address."
}
if ([string]::IsNullOrWhiteSpace($User) -or $User -match "\s") {
    throw "User must be a single SSH username."
}

$sshOptions = @("-o", "ConnectTimeout=10")
if (-not [string]::IsNullOrWhiteSpace($IdentityFile)) {
    $resolvedIdentity = (Resolve-Path -LiteralPath $IdentityFile).Path
    $sshOptions += @("-i", $resolvedIdentity)
}

$remoteAddress = "$User@$RemoteHost"
$remoteArchive = "/tmp/converter-v2-hmi-$releaseId.tar.gz"
$remoteInstaller = "/tmp/install-converter-v2-hmi-$releaseId.sh"

& scp @sshOptions $archivePath "${remoteAddress}:$remoteArchive"
if ($LASTEXITCODE -ne 0) {
    throw "Uploading the HMI archive failed with exit code $LASTEXITCODE."
}
& scp @sshOptions $installerPath "${remoteAddress}:$remoteInstaller"
if ($LASTEXITCODE -ne 0) {
    throw "Uploading the HMI installer failed with exit code $LASTEXITCODE."
}

$remoteCommand = "sudo bash '$remoteInstaller' '$remoteArchive' '$releaseId' '$archiveHash'"
& ssh -tt @sshOptions $remoteAddress $remoteCommand
if ($LASTEXITCODE -ne 0) {
    throw "Remote HMI installation failed with exit code $LASTEXITCODE."
}

& ssh @sshOptions $remoteAddress "rm -f '$remoteArchive' '$remoteInstaller'"
if ($LASTEXITCODE -ne 0) {
    Write-Warning "HMI OTA succeeded, but temporary remote files could not be removed."
}

"HMI OTA complete: release $releaseId on $remoteAddress"
