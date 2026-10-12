[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

# Run only a rewritten copy of the deployment script against disposable fixtures.
# IIS cmdlets and time are mocked; no IIS service or server path is touched.
$source = Get-Content -LiteralPath (Join-Path $PSScriptRoot '..\Update-Vps.ps1') -Raw
$workspace = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..'))
$fixtureRoot = Join-Path $workspace ('.build\deploy-tests-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $fixtureRoot | Out-Null

function Import-Module { param($Name) }
function Get-Website { [pscustomobject]@{ PhysicalPath = $script:scenario.Site; ApplicationPool = 'EventPhotoFinder' } }
function Get-WebAppPoolState { param($Name) [pscustomobject]@{ Value = $script:scenario.PoolState } }
function Stop-WebAppPool { param($Name) $script:scenario.PoolState = 'Stopped' }
function Start-WebAppPool { param($Name) $script:scenario.Starts++; $script:scenario.PoolState = 'Started' }
function Get-Item {
    param($LiteralPath)
    if ($LiteralPath -like 'IIS:\*') { return [pscustomobject]@{ processModel = [pscustomobject]@{ shutdownTimeLimit = [TimeSpan]::FromSeconds($script:scenario.ShutdownLimit) } } }
    Microsoft.PowerShell.Management\Get-Item -LiteralPath $LiteralPath
}
function New-TestTimer {
    $timer = [pscustomobject]@{ Elapsed = $script:scenario.Clock }
    $timer | Add-Member -MemberType ScriptMethod -Name Stop -Value {}
    return $timer
}
function Start-Sleep {
    param($Seconds)
    $script:scenario.Clock.TotalSeconds += $Seconds
    if ($script:scenario.ReleaseAt -ge 0 -and $script:scenario.Clock.TotalSeconds -ge $script:scenario.ReleaseAt -and $script:scenario.Handle) {
        $script:scenario.Handle.Dispose(); $script:scenario.Handle = $null
    }
}
function Assert-Check($Condition, $Message) { if (!$Condition) { throw "Assertion failed: $Message" } }

foreach ($case in @('released-after-100-seconds', 'configured-shutdown-limit', 'timeout')) {
    $root = Join-Path $fixtureRoot $case
    $site = Join-Path $root 'site'
    $payload = Join-Path $root 'payload'
    foreach ($folder in @("$site\App_Data\face-models", "$site\runtimes", "$root\config", "$payload\wwwroot", "$payload\runtimes")) {
        New-Item -ItemType Directory -Path $folder -Force | Out-Null
    }
    foreach ($model in @('yunet.onnx', 'sface.onnx')) { [IO.File]::WriteAllText("$site\App_Data\face-models\$model", 'existing-model') }
    [IO.File]::WriteAllText("$root\config\production.json", '{}')
    [IO.File]::WriteAllText("$site\EventPhotoFinder.dll", 'old-app')
    [IO.File]::WriteAllText("$site\runtimes\native.dll", 'old-native')
    [IO.File]::WriteAllText("$payload\EventPhotoFinder.dll", 'new-app')
    [IO.File]::WriteAllText("$payload\runtimes\native.dll", 'new-native')
    [IO.File]::WriteAllText("$payload\web.config", '<configuration/>')
    [IO.File]::WriteAllText("$payload\wwwroot\index.html", 'new-static')
    $package = Join-Path $root 'update.zip'
    Compress-Archive -Path "$payload\*" -DestinationPath $package
    $script:scenario = [pscustomobject]@{
        Site = $site; PoolState = 'Started'; Starts = 0
        Clock = [pscustomobject]@{ TotalSeconds = 0 }
        ReleaseAt = $(if ($case -eq 'timeout') { -1 } elseif ($case -eq 'configured-shutdown-limit') { 160 } else { 100 })
        ShutdownLimit = $(if ($case -eq 'configured-shutdown-limit') { 150 } else { 90 })
        Handle = [IO.File]::Open("$site\runtimes\native.dll", 'Open', 'ReadWrite', 'None')
    }
    $testCode = $source.Replace('C:\EventPhotoFinder', $root).Replace('[Diagnostics.Stopwatch]::StartNew()', '(New-TestTimer)')
    $failure = $null
    try { & ([scriptblock]::Create($testCode)) -PackagePath $package }
    catch { $failure = $_ }
    finally { if ($script:scenario.Handle) { $script:scenario.Handle.Dispose() } }

    Assert-Check ($script:scenario.Starts -eq 1) 'pool must restart once on success or timeout'
    Assert-Check ([IO.File]::ReadAllText("$site\App_Data\face-models\yunet.onnx") -eq 'existing-model') 'existing model must be preserved'
    if ($case -eq 'timeout') {
        Assert-Check ($null -ne $failure -and $failure.Exception.Message -like '*after 120 seconds*Last file access error:*') 'timeout must include the underlying file error'
        Assert-Check ([IO.File]::ReadAllText("$site\EventPhotoFinder.dll") -eq 'old-app') 'timeout must not replace the app'
        Assert-Check (@(Get-ChildItem -LiteralPath "$root\backups").Count -eq 0) 'backup/copy must wait for all native locks'
    } else {
        Assert-Check ($null -eq $failure) "deployment should succeed: $failure"
        Assert-Check ($script:scenario.Clock.TotalSeconds -eq $script:scenario.ReleaseAt) 'wait must cover native locks and the configured IIS shutdown limit'
        Assert-Check ([IO.File]::ReadAllText("$site\runtimes\native.dll") -eq 'new-native') 'native binary must update'
        $backup = @(Get-ChildItem -LiteralPath "$root\backups")[0].FullName
        Assert-Check ([IO.File]::ReadAllText("$backup\EventPhotoFinder.dll") -eq 'old-app') 'backup must contain the previous app'
    }
    Write-Output "PASS: $case"
}
