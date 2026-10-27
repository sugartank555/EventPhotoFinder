[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$PackagePath)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
Set-StrictMode -Version Latest
Import-Module WebAdministration
$site = 'C:\EventPhotoFinder\site'
$pool = 'EventPhotoFinder'
if (!(Test-Path -LiteralPath $PackagePath -PathType Leaf)) { throw 'Update ZIP not found.' }
if (!(Test-Path -LiteralPath "$site\EventPhotoFinder.dll")) { throw 'Existing website not found.' }
if (!(Test-Path -LiteralPath 'C:\EventPhotoFinder\config\production.json')) { throw 'External production configuration not found.' }
foreach ($model in @('yunet.onnx','sface.onnx')) {
    if (!(Test-Path -LiteralPath "$site\App_Data\face-models\$model")) { throw "Missing existing face model: $model" }
}
$stamp = [Guid]::NewGuid().ToString('N')
$stage = "C:\EventPhotoFinder\incoming\stage-$stamp"
$backup = "C:\EventPhotoFinder\backups\site-$stamp"

function Assert-DeploymentDiskSpace([long]$RequiredBytes) {
    $drive = Get-PSDrive -Name (Get-Item -LiteralPath $site).PSDrive.Name
    if ([long]$drive.Free -lt $RequiredBytes) {
        throw ('Insufficient disk space on {0}: need {1:N0} bytes, available {2:N0} bytes. Existing website has not been stopped or replaced.' -f $drive.Name, $RequiredBytes, $drive.Free)
    }
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $PackagePath).Path)
try {
    $stageRoot = [IO.Path]::GetFullPath($stage).TrimEnd('\') + '\'
    $expandedBytes = 0L
    foreach ($entry in $zip.Entries) {
        $destination = [IO.Path]::GetFullPath((Join-Path $stage $entry.FullName))
        if (!$destination.StartsWith($stageRoot,[StringComparison]::OrdinalIgnoreCase)) { throw 'ZIP contains an invalid file path.' }
        if ($entry.FullName -match '(?i)(^|[\\/])(App_Data|production\.json|app_offline\.htm)([\\/]|$)') { throw 'ZIP must not replace server data, models or production settings.' }
        $expandedBytes += $entry.Length
    }
} finally { $zip.Dispose() }
$backupBytes = [long](Get-ChildItem -LiteralPath $site -Recurse -File -Force | Measure-Object Length -Sum).Sum
$reserveBytes = 512MB
Assert-DeploymentDiskSpace ($expandedBytes + $backupBytes + $reserveBytes)

try {
# ExtractToDirectory stops at the original error instead of Expand-Archive cleanup noise.
[IO.Compression.ZipFile]::ExtractToDirectory((Resolve-Path -LiteralPath $PackagePath).Path, $stage)
foreach ($file in @('EventPhotoFinder.dll','web.config','wwwroot')) {
    if (!(Test-Path -LiteralPath (Join-Path $stage $file))) { throw "Incomplete update: $file" }
}
$iisSite = Get-Website | Where-Object { [Environment]::ExpandEnvironmentVariables($_.PhysicalPath).TrimEnd('\') -ieq $site }
if (@($iisSite).Count -ne 1 -or $iisSite.ApplicationPool -ne $pool) { throw 'IIS physical path or application pool does not match this deployment.' }
New-Item -ItemType Directory -Force -Path 'C:\EventPhotoFinder\backups' | Out-Null
$backupReady = $false
Assert-DeploymentDiskSpace ($backupBytes + $reserveBytes)
try {
    # Stop-WebAppPool returns before its worker has necessarily exited. IIS normally
    # grants a worker 90 seconds to drain requests; the old 60-second wait was shorter.
    $shutdownLimit = [TimeSpan](Get-Item -LiteralPath "IIS:\AppPools\$pool").processModel.shutdownTimeLimit
    $releaseTimeoutSeconds = [Math]::Max(120, [Math]::Ceiling($shutdownLimit.TotalSeconds) + 30)
    Write-Output "Stopping application pool $pool; waiting up to $releaseTimeoutSeconds seconds for file release."
    if ((Get-WebAppPoolState -Name $pool).Value -ne 'Stopped') { Stop-WebAppPool -Name $pool }
    $released = $false
    $lastReleaseError = $null
    $timer = [Diagnostics.Stopwatch]::StartNew()
    while ($timer.Elapsed.TotalSeconds -lt $releaseTimeoutSeconds) {
        try {
            if ((Get-WebAppPoolState -Name $pool).Value -eq 'Stopped') {
                # Check native dependencies too, so copying doesn't start while a
                # recognition/import worker still has a packaged binary open.
                foreach ($binary in Get-ChildItem -LiteralPath $stage -Recurse -File | Where-Object { $_.Extension -in @('.dll', '.exe') }) {
                    $relative = $binary.FullName.Substring($stageRoot.Length)
                    $targetBinary = Join-Path $site $relative
                    if (Test-Path -LiteralPath $targetBinary -PathType Leaf) {
                        $handle = [IO.File]::Open($targetBinary,'Open','ReadWrite','None')
                        $handle.Dispose()
                    }
                }
                $released = $true; break
            }
        } catch { $lastReleaseError = $_.Exception.Message }
        Start-Sleep -Seconds 2
    }
    $timer.Stop()
    if (!$released) {
        $state = (Get-WebAppPoolState -Name $pool).Value
        throw "IIS did not release the application files after $releaseTimeoutSeconds seconds. Pool: $pool ($state). Last file access error: $lastReleaseError"
    }
    Write-Output 'Application files released. Creating backup and applying update.'
    Copy-Item -LiteralPath $site -Destination $backup -Recurse
    $backupReady = $true
    Get-ChildItem -LiteralPath $stage -Force | Copy-Item -Destination $site -Recurse -Force
    $expected = (Get-FileHash -LiteralPath "$stage\EventPhotoFinder.dll" -Algorithm SHA256).Hash
    $actual = (Get-FileHash -LiteralPath "$site\EventPhotoFinder.dll" -Algorithm SHA256).Hash
    if ($expected -ne $actual) { throw 'Deployed DLL checksum mismatch.' }
    Start-WebAppPool -Name $pool
    Write-Output "Deployment complete. Backup: $backup"
} catch {
    $failure = $_
    if ($backupReady) {
        Get-ChildItem -LiteralPath $backup -Force | Copy-Item -Destination $site -Recurse -Force
    }
    if ((Get-WebAppPoolState -Name $pool).Value -eq 'Stopped') { Start-WebAppPool -Name $pool }
    throw $failure
}
} finally {
    # This invocation owns exactly one temporary stage; never prune backups or server data.
    $incomingRoot = [IO.Path]::GetFullPath('C:\EventPhotoFinder\incoming').TrimEnd('\')
    $cleanupPath = [IO.Path]::GetFullPath($stage)
    if ([IO.Path]::GetDirectoryName($cleanupPath) -ine $incomingRoot -or
        [IO.Path]::GetFileName($cleanupPath) -notmatch '^stage-[a-f0-9]{32}$') {
        Write-Warning 'Refusing to clean an unexpected staging path.'
    } elseif (Test-Path -LiteralPath $cleanupPath) {
        try {
            $stageItem = Get-Item -LiteralPath $cleanupPath
            if (($stageItem.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0 -or
                @(Get-ChildItem -LiteralPath $cleanupPath -Recurse -Force | Where-Object {
                    ($_.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0
                }).Count -gt 0) { throw 'Staging cleanup refuses reparse points.' }
            Remove-Item -LiteralPath $cleanupPath -Recurse -Force
        } catch { Write-Warning "Could not clean temporary stage: $($_.Exception.Message)" }
    }
}
