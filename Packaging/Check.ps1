# Test a fresh extraction without using the user's PATH for engines or the .NET runtime.
param([string]$Zip = (Join-Path (Split-Path $PSScriptRoot) 'Harbor-Portable-win-x64.zip'))
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$dotnet = Split-Path (Get-Command dotnet.exe).Source
$sdk = Get-ChildItem "$dotnet/sdk" -Directory | Where-Object Name -Match '^(8|9|10)\.' |
    Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
Add-Type -Path "$($sdk.FullName)/Microsoft.NET.HostModel.dll"
$hostFile = Get-ChildItem "$dotnet/packs/Microsoft.NETCore.App.Host.win-x64/*/runtimes/win-x64/native/apphost.exe" | Select-Object -Last 1
$target = Join-Path $root ('Release/Extracted test ' + [guid]::NewGuid().ToString("N"))
[IO.Compression.ZipFile]::ExtractToDirectory($Zip,$target)
Write-Output $target
$app = Join-Path $target app
$unexpected=Get-ChildItem -LiteralPath $target -Recurse -File | Where-Object Name -Match 'cookies|settings\.json|\.log$|youtube-dl-gui|\.ini$|^Harbor.Tests|LayoutCheck'
if($unexpected){throw 'Unwanted data in package'}
$executables=(Get-ChildItem -LiteralPath $target -Recurse -File -Filter '*.exe').Name | Sort-Object
if(($executables -join ',') -ne 'deno.exe,ffmpeg.exe,ffprobe.exe,Harbor.exe,yt-dlp.exe'){throw 'Unexpected executable list'}
$savePath=$env:PATH
$saveRoot=$env:DOTNET_ROOT
$saveRoot64=$env:DOTNET_ROOT_X64
$saveErrors=$env:DOTNET_DISABLE_GUI_ERRORS
try {
    $env:PATH="$env:SystemRoot\system32;$env:SystemRoot"
    $env:DOTNET_ROOT=$env:DOTNET_ROOT_X64="$target\missing"
    $env:DOTNET_DISABLE_GUI_ERRORS='1'
    $test=Start-Process -FilePath "$target/Harbor.exe" -ArgumentList '--offline-review','--check-startup' -PassThru -WindowStyle Hidden -RedirectStandardOutput "$target/runtime.txt"
    if(!$test.WaitForExit(20000) -or $test.ExitCode -ne 0){throw 'Offline GUI startup failed'}
    if((Get-Content -Raw "$target/runtime.txt").Trim().TrimEnd('\') -ne $app){throw 'The application did not use its local runtime'}
    Write-Output 'Verified application-local .NET and offline WPF startup'
    & "$app/deno.exe" --version | Select-Object -First 1
    if($LASTEXITCODE){throw 'Bundled JavaScript runtime failed'}
    # Add only the test runner to this disposable extraction, never to the shipped ZIP.
    Copy-Item -LiteralPath "$root/Release/Harbor.Tests.dll" -Destination $app
    Copy-Item -LiteralPath "$app/Harbor.runtimeconfig.json" -Destination "$app/Harbor.Tests.runtimeconfig.json"
    [Microsoft.NET.HostModel.AppHost.HostWriter]::CreateAppHost($hostFile.FullName,"$target\Checks.exe",'app\Harbor.Tests.dll',$false)
    & "$target/Checks.exe" --integration --portable
    if($LASTEXITCODE){throw 'Portable integration tests failed'}
}
finally {
    $env:PATH=$savePath
    $env:DOTNET_ROOT=$saveRoot
    $env:DOTNET_ROOT_X64=$saveRoot64
    $env:DOTNET_DISABLE_GUI_ERRORS=$saveErrors
}
