# PowerShell 7, Windows x64. Uses existing files only. Run after build-local.ps1 -Destination Release.
param(
    [string]$Bin = (Join-Path ([Environment]::GetFolderPath('MyPictures')) 'yt download\Youtube Dowloader'),
    [string]$Deno = (Get-Command deno.exe).Source,
    [string]$FontFolder = (Join-Path $env:LOCALAPPDATA 'Microsoft\Windows\Fonts'),
    [switch]$StageOnly
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$dotnet = Split-Path (Get-Command dotnet.exe).Source
$fx = Get-ChildItem "$dotnet/shared/Microsoft.WindowsDesktop.App/10.*" -Directory |
    Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1 -ExpandProperty Name
$stage = Join-Path $root ('Release/Portable-' + [Guid]::NewGuid().ToString('N'))
$app = Join-Path $stage 'app'
$notes = Join-Path $stage 'Documentation'
$licenses = Join-Path $notes 'Licenses'
$fonts = Join-Path $app 'Fonts'
New-Item -Path $app,$licenses,$fonts -ItemType Directory | Out-Null

# Bind a Windows GUI host to the app-local .NET runtime in the subfolder.
$sdk = Get-ChildItem "$dotnet/sdk" -Directory | Where-Object Name -Match '^(8|9|10)\.' |
    Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
Add-Type -Path "$($sdk.FullName)/Microsoft.NET.HostModel.dll"
$hostFile = Get-ChildItem "$dotnet/packs/Microsoft.NETCore.App.Host.win-x64/*/runtimes/win-x64/native/apphost.exe" | Select-Object -Last 1
[Microsoft.NET.HostModel.AppHost.HostWriter]::CreateAppHost($hostFile.FullName,"$stage\Harbor.exe",'app\Harbor.dll',$true,"$root\Release\Harbor.dll",$false)
foreach ($component in 'Microsoft.NETCore.App','Microsoft.WindowsDesktop.App') {
    $from = "$dotnet/shared/$component/$fx"
    Copy-Item "$from/*.dll" -Destination $app
    Get-ChildItem -LiteralPath $from -Directory | Copy-Item -Destination $app -Recurse
}
Copy-Item -LiteralPath "$dotnet/host/fxr/$fx/hostfxr.dll" -Destination $app
Copy-Item -LiteralPath "$root/Release/Harbor.dll","$root/Release/Harbor.Core.dll" -Destination $app
@{ runtimeOptions=@{tfm='net10.0'; includedFrameworks=@(
    @{name='Microsoft.NETCore.App'; version=$fx},
    @{name='Microsoft.WindowsDesktop.App'; version=$fx}
)}} | ConvertTo-Json -Depth 6 | Set-Content "$app/Harbor.runtimeconfig.json" -Encoding ascii
foreach($tool in 'yt-dlp.exe','ffmpeg.exe','ffprobe.exe'){
    Copy-Item -LiteralPath (Join-Path $Bin $tool) -Destination $app
}
Copy-Item -LiteralPath $Deno -Destination "$app/deno.exe"
foreach($face in 'Regular','Medium','SemiBold','Bold'){
    Copy-Item -LiteralPath "$FontFolder/Poppins-$face.ttf" -Destination $fonts
}
Copy-Item -LiteralPath "$dotnet/LICENSE.txt" -Destination "$licenses/dotnet-license.txt"
Copy-Item -LiteralPath "$dotnet/ThirdPartyNotices.txt" -Destination "$licenses/dotnet-third-party.txt"
Copy-Item -LiteralPath "$PSScriptRoot/Poppins-OFL.txt","$PSScriptRoot/Deno-MIT.txt","$PSScriptRoot/GPL-3.0.txt" -Destination $licenses
Copy-Item -LiteralPath "$root/README.md","$root/PARITY.md","$root/TESTING.md" -Destination $notes
Write-Output $stage
if($StageOnly){return}
Copy-Item -LiteralPath "$PSScriptRoot/Start here.txt" -Destination $stage
Copy-Item -LiteralPath "$PSScriptRoot/Dependencies.txt" -Destination $notes
$zip = Join-Path $root 'Harbor-Portable-win-x64.zip'
$archive = Join-Path $root ('Release/' + [Guid]::NewGuid().ToString('N') + '.zip')
[IO.Compression.ZipFile]::CreateFromDirectory($stage,$archive,[IO.Compression.CompressionLevel]::Optimal,$false)
Move-Item -LiteralPath $archive -Destination $zip -Force
Get-FileHash -LiteralPath $zip
