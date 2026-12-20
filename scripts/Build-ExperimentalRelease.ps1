param(
 [Parameter(Mandatory=$true)][string]$GameRoot,
 [Parameter(Mandatory=$true)][string]$OutputDirectory,
 [string]$Dotnet='dotnet',
 [string]$SourceDirectory=''
)
$ErrorActionPreference='Stop'
$repo=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$source=if($SourceDirectory){(Resolve-Path -LiteralPath $SourceDirectory).Path}else{$repo}
$GameRoot=(Resolve-Path -LiteralPath $GameRoot).Path
$OutputDirectory=[IO.Path]::GetFullPath($OutputDirectory)
$version=([IO.File]::ReadAllText((Join-Path $repo 'VERSION'))).Trim()
if($version -ne '2.4.3'){throw 'Review packaging for the new release version'}
if(([IO.File]::ReadAllText((Join-Path $source 'VERSION'))).Trim() -ne $version){throw 'Source and package versions differ'}
if(-not([IO.File]::ReadAllText((Join-Path $source 'Directory.Build.props'))).Contains('EFT_48982')){throw 'EFT 48982 port sources are required; pass -SourceDirectory when packaging from the legacy development tree.'}
$gameVersion=[Diagnostics.FileVersionInfo]::GetVersionInfo((Join-Path $GameRoot 'EscapeFromTarkov.exe'))
if(($gameVersion.ProductVersion+' '+$gameVersion.FileVersion) -notmatch '48982'){throw 'Release 2.4.3 requires EFT 48982 references'}
if((Test-Path -LiteralPath $OutputDirectory) -and (Get-ChildItem -LiteralPath $OutputDirectory -Force | Select-Object -First 1)){throw 'OutputDirectory must be new or empty'}
[IO.Directory]::CreateDirectory($OutputDirectory)|Out-Null
$buildNumber=[DateTime]::UtcNow.AddHours(8).ToString('yyyy-MM-dd HH:mm:ss')+' UTC+08:00'
foreach($project in @('esp-cover/Esp.csproj','gear-admin-module/AdminModule.csproj','raid-controls-server/RaidControls.csproj','universal-host/Host.csproj')){
 & $Dotnet build (Join-Path $source $project) -c Release --nologo ('-p:GameRoot='+$GameRoot) -p:EftBuild=48982 ('-p:AssistantBuildNumber='+$buildNumber) -v quiet
 if($LASTEXITCODE -ne 0){throw ('Build failed: '+$project)}
}
$stage=Join-Path $OutputDirectory 'package'
$payload=Join-Path $stage 'payload'
[IO.Directory]::CreateDirectory($payload)|Out-Null
$components=@{
 'universal-host/bin/Release/net10.0/Local.UniversalModHost.dll'='Local.UniversalModHost.dll'
 'universal-sdk/bin/Release/net10.0/Local.ModHost.Contracts.dll'='Local.ModHost.Contracts.dll'
 'esp-host/bin/Release/net10.0/Local.Spt5.ESP.dll'='Local.Spt5.ESP.dll'
 'esp-cover/bin/Release/net10.0/Local.Spt5.ESP.Core.dll'='Local.Spt5.ESP.Core.module'
 'gear-mail/bin/Release/net10.0/LocalGearMail.dll'='LocalGearMail.dll'
 'gear-admin-module/bin/Release/net10.0/LocalGearAdmin.dll'='LocalGearAdmin.module'
 'raid-controls-server/bin/Release/net10.0/LocalRaidControls.dll'='LocalRaidControls.dll'
}
$core=Join-Path $source 'esp-cover/bin/Release/net10.0/Local.Spt5.ESP.Core.dll'
if(-not([Diagnostics.FileVersionInfo]::GetVersionInfo($core).FileVersion.StartsWith($version+'.'))){throw 'Core version differs from VERSION'}
foreach($entry in $components.GetEnumerator()){Copy-Item -LiteralPath (Join-Path $source $entry.Key) -Destination (Join-Path $payload $entry.Value)}
Copy-Item -LiteralPath (Join-Path $repo 'scripts/Install-Experimental.ps1') -Destination (Join-Path $stage 'Install.ps1')
Copy-Item -LiteralPath (Join-Path $repo 'LICENSE') -Destination $stage
[IO.Directory]::CreateDirectory((Join-Path $stage 'docs/licenses'))|Out-Null
foreach($name in @('release-2.4.3.md','release-2.4.3.zh-CN.md','licenses/Jint.txt','licenses/Acornima.txt')){Copy-Item -LiteralPath (Join-Path $repo ('docs/'+$name)) -Destination (Join-Path $stage ('docs/'+$name))}
$utf8=[Text.UTF8Encoding]::new($false)
$readmeEn=@'
# SPT Assistant 2.4.3

Windows x64 / EFT 1.3.5.1.48982 / SPT 5.0.0 BE.
Validation baseline: BE 0208cf7 (2026-12-04).

No backward compatibility. Not broadly tested; features may fail to work or produce unexpected results.

[Changes since 2.4.2](docs/release-2.4.3.md) · [中文发行说明](docs/release-2.4.3.zh-CN.md)
'@
$readmeCn=@'
# SPT Assistant 2.4.3

Windows x64 / EFT 1.3.5.1.48982 / SPT 5.0.0 BE。
验证基线：BE 0208cf7（2026-12-04）。

不支持向后兼容。未经广泛测试，功能可能无效或出现预期之外的结果。

[2.4.3 发行说明](docs/release-2.4.3.zh-CN.md) · [English release notes](docs/release-2.4.3.md)
'@
[IO.File]::WriteAllText((Join-Path $stage 'README.md'),$readmeEn,$utf8)
[IO.File]::WriteAllText((Join-Path $stage 'README.zh-CN.md'),$readmeCn,$utf8)
$metadata=@{version=$version;buildNumber=$buildNumber;targetEft='1.3.5.1.48982';targetSpt='5.0.0 BE';sptValidationBaseline='0208cf7';backwardCompatible=$false;broadlyTested=$false}
[IO.File]::WriteAllText((Join-Path $stage 'release.json'),($metadata|ConvertTo-Json),$utf8)
$checks=[ordered]@{}
Get-ChildItem -LiteralPath $stage -File -Recurse | Sort-Object FullName | ForEach-Object {
 $relative=$_.FullName.Substring($stage.Length+1).Replace('\','/')
 $checks[$relative]=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash
}
[IO.File]::WriteAllText((Join-Path $stage 'checksums.json'),($checks|ConvertTo-Json -Depth 3),$utf8)
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive=Join-Path $OutputDirectory ('SPT-Assistant-'+$version+'-experimental.zip')
[IO.Compression.ZipFile]::CreateFromDirectory($stage,$archive,[IO.Compression.CompressionLevel]::Optimal,$false)
& (Join-Path $PSScriptRoot 'Build-Setup.ps1') -PackageDirectory $stage -OutputDirectory (Join-Path $OutputDirectory 'setup')
$setupName='SPT-Assistant-'+$version+'-Setup.exe'
Copy-Item -LiteralPath (Join-Path $OutputDirectory ('setup/'+$setupName)) -Destination (Join-Path $OutputDirectory $setupName)
$moduleName='Local.Spt5.ESP.Core.module'
Copy-Item -LiteralPath (Join-Path $payload $moduleName) -Destination (Join-Path $OutputDirectory $moduleName)
$lines=@(foreach($name in @([IO.Path]::GetFileName($archive),$setupName,$moduleName)){(Get-FileHash -LiteralPath (Join-Path $OutputDirectory $name) -Algorithm SHA256).Hash.ToLowerInvariant()+'  '+$name})
[IO.File]::WriteAllText((Join-Path $OutputDirectory 'SHA256SUMS.txt'),(($lines -join [Environment]::NewLine)+[Environment]::NewLine),$utf8)
Write-Output ('Built experimental package: '+$archive)
Write-Output ('Build: '+$buildNumber)
