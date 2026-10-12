$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
Set-StrictMode -Version Latest
foreach ($name in @('VPS_HOST','VPS_USER','VPS_SSH_KEY','VPS_KNOWN_HOSTS')) {
    if ([string]::IsNullOrWhiteSpace([Environment]::GetEnvironmentVariable($name))) { throw "Missing GitHub secret: $name" }
}
if ($env:VPS_HOST -notmatch '^[a-zA-Z0-9.-]+$' -or $env:VPS_USER -notmatch '^[a-zA-Z0-9_.-]+$') { throw 'Invalid SSH host or username.' }
$keyFile = Join-Path $env:RUNNER_TEMP 'cd-deploy-key'
$knownHostsFile = Join-Path $env:RUNNER_TEMP 'cd-known-hosts'
try {
    [IO.File]::WriteAllText($keyFile, $env:VPS_SSH_KEY.Trim() + "`n", [Text.UTF8Encoding]::new($false))
    [IO.File]::WriteAllText($knownHostsFile, $env:VPS_KNOWN_HOSTS.Trim() + "`n", [Text.UTF8Encoding]::new($false))
    $currentUser = [Security.Principal.WindowsIdentity]::GetCurrent().Name
    & icacls.exe $keyFile /inheritance:r /grant:r "${currentUser}:F" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Cannot protect the SSH key file.' }
    $sshOptions = @('-i',$keyFile,'-o','BatchMode=yes','-o','IdentitiesOnly=yes','-o','StrictHostKeyChecking=yes','-o',"UserKnownHostsFile=$knownHostsFile",'-o','ConnectTimeout=20')
    $target = "$($env:VPS_USER)@$($env:VPS_HOST)"
    $remoteFolder = "C:/EventPhotoFinder/incoming/$env:GITHUB_RUN_ID-$env:GITHUB_RUN_ATTEMPT"
    $prepare = "New-Item -ItemType Directory -Force -Path '$remoteFolder' | Out-Null"
    $encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($prepare))
    & ssh.exe @sshOptions $target "powershell.exe -NoProfile -NonInteractive -OutputFormat Text -EncodedCommand $encoded"
    if ($LASTEXITCODE -ne 0) { throw 'Cannot prepare the VPS upload folder.' }
    & scp.exe @sshOptions 'artifacts/update.zip' 'deploy/Update-Vps.ps1' "${target}:$remoteFolder/"
    if ($LASTEXITCODE -ne 0) { throw 'Upload failed.' }
    $deploy = "& '$remoteFolder/Update-Vps.ps1' -PackagePath '$remoteFolder/update.zip'"
    $encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($deploy))
    & ssh.exe @sshOptions $target "powershell.exe -NoProfile -NonInteractive -OutputFormat Text -ExecutionPolicy Bypass -EncodedCommand $encoded"
    if ($LASTEXITCODE -ne 0) { throw 'VPS deployment failed. Check the output above.' }
} finally {
    # Only remove the temporary key files created by this script.
    foreach ($path in @($keyFile,$knownHostsFile)) {
        if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path -Force }
    }
}
