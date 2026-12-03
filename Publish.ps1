param(
 # Publish: first upload (ModId empty). NewVersion: upload a new version of the published mod.
 # Update: change only the page (description, pictures, links), no new files.
 [Parameter(Mandatory=$true)][ValidateSet('Publish','NewVersion','Update')][string]$Command
)
$ErrorActionPreference='Stop'
$config=Join-Path $PSScriptRoot 'Properties/PublishConfiguration.xml'
$source=Join-Path $PSScriptRoot 'bin/Release/net48'
$stage=Join-Path $PSScriptRoot 'bin/Publish'
$publisher=[Environment]::GetEnvironmentVariable('CSII_MODPUBLISHERPATH','User')
if([string]::IsNullOrWhiteSpace($publisher) -or !(Test-Path -LiteralPath $publisher)){throw 'Missing CSII_MODPUBLISHERPATH (official mod publisher).'}
[xml]$xml=Get-Content -Raw -LiteralPath $config -Encoding UTF8
$modId=$xml.Publish.ModId.Value
if($Command -eq 'Publish' -and $modId){throw "ModId is $modId already: use NewVersion."}
if($Command -ne 'Publish' -and !$modId){throw 'ModId is empty: put the id from the first upload into PublishConfiguration.xml.'}
if($Command -ne 'Update'){
 # Only an official post-processed build whose files still match its manifest, same version everywhere.
 $manifest=Get-Content -Raw -LiteralPath (Join-Path $source 'build-manifest.json') | ConvertFrom-Json
 $release=Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'release-status.json') | ConvertFrom-Json
 if($manifest.OfficialPostProcess -ne $true -or $manifest.Version -ne $release.Version){throw 'Build the official package first: .\Build.ps1 -PostProcess'}
 if(!$release.Version.StartsWith($xml.Publish.ModVersion.Value)){throw "ModVersion $($xml.Publish.ModVersion.Value) does not match $($release.Version)."}
 if(Test-Path -LiteralPath $stage){Remove-Item -LiteralPath $stage -Recurse -Force}
 New-Item -ItemType Directory -Force $stage | Out-Null
 foreach($p in $manifest.Files.PSObject.Properties){
  $file=Join-Path $source $p.Name
  if((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $p.Value){throw "$($p.Name) changed after the build."}
  Copy-Item -LiteralPath $file -Destination $stage
 }
}else{New-Item -ItemType Directory -Force $stage | Out-Null}
# The config's thumbnail and screenshot paths are relative to the project folder.
Push-Location $PSScriptRoot
try{& $publisher $Command $config -c $stage -v}finally{Pop-Location}
if($LASTEXITCODE -ne 0){throw 'Mod publisher failed.'}
