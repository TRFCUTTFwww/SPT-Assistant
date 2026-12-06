param(
 [Parameter(Mandatory=$true)][string]$GameRoot,
 [string]$Dotnet='dotnet'
)
$ErrorActionPreference='Stop'
$repo=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$game=(Resolve-Path -LiteralPath $GameRoot).Path
foreach($project in @('esp-cover/Esp.csproj','gear-admin-module/AdminModule.csproj','raid-controls-server/RaidControls.csproj','universal-host/Host.csproj','universal-example/Example.csproj')){
 & $Dotnet build (Join-Path $repo $project) -c Release --nologo ('-p:GameRoot='+$game) -p:EftBuild=48982
 if($LASTEXITCODE -ne 0){throw ('Build failed: '+$project)}
}
