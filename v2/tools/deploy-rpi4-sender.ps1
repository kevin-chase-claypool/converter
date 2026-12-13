[CmdletBinding()]
param(
    [string]$RemoteHost = "192.168.7.188",
    [string]$User = "rpi",
    [string]$IdentityFile,
    [switch]$NoRestart,
    [switch]$AllowDirty,
    [switch]$DryRun
)

$ErrorActionPreference = "Stop"
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$solutionRoot = Join-Path $repoRoot "v2"
$projectPath = Join-Path $solutionRoot "src\ConverterV2.Sender.Service\ConverterV2.Sender.Service.csproj"
$installerPath = Join-Path $solutionRoot "deploy\rpi4\install-sender-release.sh"
$prunerPath = Join-Path $solutionRoot "deploy\rpi4\prune-sender-releases.sh"
$unitPath = Join-Path $solutionRoot "deploy\rpi4\converter-v2-sender.service"
$envExamplePath = Join-Path $solutionRoot "deploy\rpi4\sender.env.example"
$dotnet = Join-Path $env:LOCALAPPDATA "Microsoft\dotnet\dotnet.exe"

if (-not (Test-Path -LiteralPath $dotnet -PathType Leaf)) {
    throw "The user-local .NET SDK was not found at $dotnet."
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
$artifactRoot = Join-Path $solutionRoot "artifacts\ota\sender-$releaseId"
$publishRoot = Join-Path $artifactRoot "app"
$bundleRoot = Join-Path $artifactRoot "bundle"
$archivePath = Join-Path $artifactRoot "ConverterV2.Sender.Service-$releaseId.tar.gz"

New-Item -ItemType Directory -Path $artifactRoot -Force | Out-Null

foreach ($commandName in @("tar")) {
    if (-not (Get-Command $commandName -ErrorAction SilentlyContinue)) {
        throw "Required command '$commandName' was not found on PATH."
    }
}

New-Item -ItemType Directory -Path $publishRoot -Force | Out-Null
# Runtime-specific publish adds linux-arm64 entries to the lock files, which
# would make the normal cross-platform locked restore inconsistent. Preserve
# the exact repository bytes even if publish fails.
$lockSnapshots = @{}
Get-ChildItem -Path (Join-Path $solutionRoot "src"), (Join-Path $solutionRoot "tests") `
    -Filter "packages.lock.json" -File -Recurse |
    ForEach-Object {
        $lockSnapshots[$_.FullName] = [System.IO.File]::ReadAllBytes($_.FullName)
    }

try {
    & $dotnet publish $projectPath `
        --configuration Release `
        --runtime linux-arm64 `
        --self-contained true `
        --output $publishRoot `
        -p:DebugType=None `
        -p:DebugSymbols=false
    if ($LASTEXITCODE -ne 0) {
        throw "The Linux ARM64 sender publish failed with exit code $LASTEXITCODE."
    }
}
finally {
    foreach ($snapshot in $lockSnapshots.GetEnumerator()) {
        [System.IO.File]::WriteAllBytes($snapshot.Key, $snapshot.Value)
    }
}

New-Item -ItemType Directory -Path $bundleRoot -Force | Out-Null
Get-ChildItem -LiteralPath $publishRoot -Force |
    Copy-Item -Destination $bundleRoot -Recurse -Force
New-Item -ItemType Directory -Path (Join-Path $bundleRoot "deploy") -Force | Out-Null
Copy-Item -LiteralPath $unitPath -Destination (Join-Path $bundleRoot "deploy\converter-v2-sender.service")
Copy-Item -LiteralPath $prunerPath -Destination (Join-Path $bundleRoot "deploy\prune-sender-releases.sh")
Copy-Item -LiteralPath $envExamplePath -Destination (Join-Path $bundleRoot "deploy\sender.env.example")
Set-Content -LiteralPath (Join-Path $bundleRoot "BUILD_ID") -Value $releaseId -Encoding utf8NoBOM

& tar -C $bundleRoot -czf $archivePath .
if ($LASTEXITCODE -ne 0) {
    throw "Creating the OTA archive failed with exit code $LASTEXITCODE."
}

$archiveHash = (Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash.ToLowerInvariant()
$archiveSize = (Get-Item -LiteralPath $archivePath).Length
$summary = [pscustomobject]@{
    ReleaseId = $releaseId
    Archive = $archivePath
    Sha256 = $archiveHash
    Bytes = $archiveSize
    RemoteHost = $RemoteHost
    RemoteUser = $User
}
$summary | Format-List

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
$remoteArchive = "/tmp/converter-v2-sender-$releaseId.tar.gz"
$remoteInstaller = "/tmp/install-converter-v2-sender-$releaseId.sh"
$noRestartArgument = if ($NoRestart) { "1" } else { "0" }

& scp @sshOptions $archivePath "${remoteAddress}:$remoteArchive"
if ($LASTEXITCODE -ne 0) {
    throw "Uploading the sender archive failed with exit code $LASTEXITCODE."
}

& scp @sshOptions $installerPath "${remoteAddress}:$remoteInstaller"
if ($LASTEXITCODE -ne 0) {
    throw "Uploading the sender installer failed with exit code $LASTEXITCODE."
}

$remoteCommand = "sudo bash '$remoteInstaller' '$remoteArchive' '$releaseId' '$archiveHash' '$noRestartArgument'"
& ssh -tt @sshOptions $remoteAddress $remoteCommand
if ($LASTEXITCODE -ne 0) {
    throw "Remote sender installation failed with exit code $LASTEXITCODE."
}

& ssh @sshOptions $remoteAddress "rm -f '$remoteArchive' '$remoteInstaller'"
if ($LASTEXITCODE -ne 0) {
    Write-Warning "OTA succeeded, but temporary remote files could not be removed."
}

"OTA complete: release $releaseId on $remoteAddress"
