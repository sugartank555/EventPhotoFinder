param([Parameter(Mandatory=$true)][string]$FolderUrl)
$ErrorActionPreference='Stop'
[Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12
$configPath='C:\EventPhotoFinder\config\production.json'
$config=Get-Content -LiteralPath $configPath -Raw | ConvertFrom-Json
$apiKey=[string]$config.GoogleDrive.ApiKey
if([string]::IsNullOrWhiteSpace($apiKey) -or $apiKey.StartsWith('PASTE_')){throw 'GoogleDrive.ApiKey is missing in production.json. Copy the key from local User Secrets into this file.'}
Write-Host 'Google Drive API key: configured (value hidden)'
Write-Host ('R2 enabled: '+$config.R2.Enabled)
Write-Host ('R2 keys present: '+(-not [string]::IsNullOrWhiteSpace([string]$config.R2.AccessKeyId) -and -not [string]::IsNullOrWhiteSpace([string]$config.R2.SecretAccessKey)))
$folderUri=[uri]$FolderUrl
if($folderUri.Scheme -ne 'https' -or $folderUri.Host -ne 'drive.google.com' -or $folderUri.AbsolutePath -notmatch '^/drive/(?:u/\d+/)?folders/([A-Za-z0-9_-]{1,200})/?$'){throw 'Enter a valid HTTPS Google Drive folder link.'}
$folderId=$Matches[1]
$headers=@{'X-Goog-Api-Key'=$apiKey}
if($folderUri.Query -match '(?:\?|&)resourcekey=([A-Za-z0-9_-]+)'){$headers['X-Goog-Drive-Resource-Keys']=$folderId+'/'+$Matches[1]}
try{
    $folder=Invoke-RestMethod -Uri ('https://www.googleapis.com/drive/v3/files/'+$folderId+'?fields=id,mimeType,trashed') -Headers $headers -TimeoutSec 60
    if($folder.mimeType -ne 'application/vnd.google-apps.folder' -or $folder.trashed){throw 'The folder is missing or deleted.'}
    $query=[uri]::EscapeDataString("'$folderId' in parents and trashed = false and (mimeType = 'image/jpeg' or mimeType = 'image/png')")
    $page=Invoke-RestMethod -Uri ('https://www.googleapis.com/drive/v3/files?q='+$query+'&pageSize=10&fields=files(id,mimeType),nextPageToken') -Headers $headers -TimeoutSec 60
    Write-Host ('Drive folder accessible from VPS; JPEG/PNG in first page: '+@($page.files).Count)
    if(@($page.files).Count -eq 0){Write-Host 'No JPEG/PNG at the folder root. Subfolders are not imported.'}
}catch{
    $status='network/timeout'
    if($_.Exception.Response){$status=[string][int]$_.Exception.Response.StatusCode}
    $body=[string]$_.ErrorDetails.Message
    $reason=[regex]::Match($body,'API_KEY_[A-Z_]+|SERVICE_DISABLED|accessNotConfigured').Value
    Write-Host ('Drive check failed; status='+$status+'; reason='+$reason)
    if($reason -eq 'API_KEY_IP_ADDRESS_BLOCKED'){Write-Host 'Add the public outbound VPS IP to the API key IP restrictions in Google Cloud.'}
    elseif($reason -eq 'API_KEY_HTTP_REFERRER_BLOCKED'){Write-Host 'This key is restricted for browser websites. Use a server key restricted to the VPS IP.'}
    elseif($status -eq '403' -or $status -eq '404'){Write-Host 'Check API restrictions and folder sharing: Anyone with the link. Do not print or share the API key.'}
    else{Write-Host 'Check HTTPS access from VPS to www.googleapis.com and the API key configuration.'}
    exit 1
}
