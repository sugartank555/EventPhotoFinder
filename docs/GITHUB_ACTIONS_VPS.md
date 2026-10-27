# Deploy CD from GitHub Actions

Workflow: `.github/workflows/deploy-vps.yml`. Branch: `master`.
Each push runs tests and publishes a Windows x64 framework-dependent application.
The deployment step runs only when the repository Actions variable
`VPS_DEPLOY_ENABLED` is exactly `true`. Manual runs use the same setting.

## Repository setup

Open Settings > Secrets and variables > Actions in
https://github.com/sugartank555/EventPhotoFinder.
Create these repository secrets:

| Name | Value |
| --- | --- |
| VPS_HOST | 103.77.209.38 |
| VPS_USER | Administrator |
| VPS_SSH_KEY | Full contents of the dedicated `cd_github_actions` private key |
| VPS_KNOWN_HOSTS | Verified known_hosts entry for 103.77.209.38 |

Copy the private key on your own computer directly to the secret editor;
do not paste it into chat or commit it:

```powershell
Get-Content "$env:USERPROFILE\.ssh\cd_github_actions" -Raw | Set-Clipboard
```

After comparing the SSH host fingerprint against the one shown on the VPS
and completing the first SSH connection, copy its saved host key:

```powershell
ssh-keygen -F 103.77.209.38 -f "$env:USERPROFILE\.ssh\known_hosts" |
    Where-Object { $_ -notmatch '^#' } | Set-Clipboard
```

In the Variables tab, create `VPS_DEPLOY_ENABLED` = `true` only after all
four secrets are present. Open Actions > Build and deploy CD to Windows VPS >
Run workflow, select `master`, then run the first deployment.
Subsequent pushes to master deploy automatically after passing tests.

## VPS requirements and behavior

- OpenSSH Server running on port 22 and reachable from GitHub-hosted runners.
- Dedicated deployment public key already installed and tested on the VPS.
- IIS application pool `EventPhotoFinder`, physical path `C:\EventPhotoFinder\site`.
- .NET 8 Hosting Bundle and Visual C++ runtime already installed.
- Configuration `C:\EventPhotoFinder\config\production.json` remains on the VPS.
- `site\App_Data\face-models\yunet.onnx` and `sface.onnx` must already exist.
  Models are excluded from Git, and are preserved during updates.
- The SSH account must be able to manage the application pool and write to
  `C:\EventPhotoFinder`. The current setup uses the existing Administrator account.

SSH host checking is enforced. A changed VPS host key must be verified and
updated in VPS_KNOWN_HOSTS before deployment can resume.

The update is unpacked and checked before stopping the pool. The script saves
the old website under `C:\EventPhotoFinder\backups\site-<id>`, copies the new
application into the existing site, checks its DLL checksum, and starts the
pool. Before copying, it waits for the pool to stop and for all packaged DLL/EXE
files to be released, for at least 120 seconds or the configured IIS
`processModel.shutdownTimeLimit` plus 30 seconds, whichever is longer.
The previous 60-second deadline could expire before IIS's default 90-second
shutdown allowance. Timeout errors include the pool state and underlying file
access error. Copy failures restore backed-up files before restarting the pool.
The website is briefly unavailable during this operation.

SSH commands use text output and disable PowerShell progress records to avoid
CLIXML archive progress flooding the Actions log. The workflow also runs
`deploy/tests/Test-UpdateVps.ps1` in Windows PowerShell 5.1 using local fixtures
and mocked IIS cmdlets/time: delayed native DLL release, longer configured
shutdown limits, and timeout recovery are checked without accessing IIS.

This workflow does not migrate the database or provision IIS, TLS certificates,
configuration, or models. A successful deployment confirms file replacement
and pool startup; check https://cdshot.id.vn after each deployment.
Backups and upload folders are retained; monitor disk space and remove old
ones after confirming you no longer need them.

The deployment script checks free space before extraction and again before
stopping IIS. It reserves the ZIP's uncompressed size, a full copy of the current
site for rollback, and 512 MiB of headroom. Insufficient space fails with the
required/available byte counts while leaving the current site running.
Extraction uses .NET ZipFile to preserve the original error, and the script
cleans only its own `incoming/stage-<id>` directory in a finally block, including
after failed extraction or package validation. Backups, uploaded ZIPs and server
data are retained. Cleanup errors are warnings and do not hide a deployment error.

On 27 October 2026, the VPS had about 43 MiB free and deployments failed during
extraction. Removing 17 staging directories older than 24 hours freed
4,625,287,054 bytes; application data and backups were preserved. The deployment
fixtures now cover seven cases, including insufficient space at both checkpoints,
partial extraction failure and an incomplete package, in Windows PowerShell 5.1.
The previously failed package `40479891630-1/update.zip` was then deployed
successfully using the corrected script. Rollback backup:
`C:\EventPhotoFinder\backups\site-34a16c2e83544d9b870c413197c87bcf`.
After deployment and stage cleanup, drive C had 4,372,008,960 bytes free.

To stop automatic deployment, set VPS_DEPLOY_ENABLED to `false`.
