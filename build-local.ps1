# Build without restore on a machine with the .NET 10 desktop runtime and SDK 8.
param([ValidateSet('out','Release')]$Destination='out',[switch]$Layout)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$dotnet = Split-Path (Get-Command dotnet.exe).Source
$sdk = Get-ChildItem "$dotnet/sdk" -Directory | Where-Object Name -Match '^(8|9|10)\.' | Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
$csc = Join-Path $sdk.FullName 'Roslyn/bincore/csc.dll'
$refs = @{}
foreach ($framework in 'Microsoft.NETCore.App','Microsoft.WindowsDesktop.App') {
    $runtime = Get-ChildItem "$dotnet/shared/$framework/10.*" -Directory | Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
    if (!$runtime) { throw "Missing .NET 10 $framework" }
    foreach ($file in Get-ChildItem "$($runtime.FullName)/*.dll") {
        try { $null = [Reflection.AssemblyName]::GetAssemblyName($file.FullName) }
        catch { continue }
        $refs[$file.Name] = '/r:' + $file.FullName
    }
}
$null = New-Item $Destination -ItemType Directory -Force
function Build-HarborAssembly($folder,$name,$kind,$extra) {
    $sources = @((Get-ChildItem "$folder/*.cs").FullName)
    $libraries = @($refs.Values)
    dotnet $csc /nologo /nostdlib /langversion:12 /nullable:enable /optimize+ /target:$kind "/out:$Destination/$name.dll" @libraries Imports.cs @sources @extra
    if ($LASTEXITCODE) { throw "Failed to build $name" }
    if ($kind -ne 'library') {
        '{"runtimeOptions":{"tfm":"net10.0","framework":{"name":"Microsoft.WindowsDesktop.App","version":"10.0.0"}}}' | Set-Content "$Destination/$name.runtimeconfig.json" -Encoding ascii
    }
}
Build-HarborAssembly Core Harbor.Core library @()
Build-HarborAssembly Desktop Harbor winexe @("/r:$Destination/Harbor.Core.dll",'/resource:Desktop/Harbor.ico,Harbor.ico','/resource:Desktop/Theme.xaml,Theme.xaml','/resource:Desktop/Lens.ps,Lens.ps','/win32icon:Desktop/Harbor.ico')
if ($Layout) {
    Build-HarborAssembly Desktop LayoutCheck exe @("/r:$Destination/Harbor.Core.dll",'/resource:Desktop/Harbor.ico,Harbor.ico','/resource:Desktop/Theme.xaml,Theme.xaml','/resource:Desktop/Lens.ps,Lens.ps','/main:Harbor.LayoutCheck','Layout/Check.cs','Layout/GlassCheck.cs','Tests/StreamFixture.cs')
    dotnet "./$Destination/LayoutCheck.dll"
    if ($LASTEXITCODE) { throw 'Layout checks failed' }
}
Build-HarborAssembly Tests Harbor.Tests exe @("/r:$Destination/Harbor.Core.dll")
Add-Type -Path "$($sdk.FullName)/Microsoft.NET.HostModel.dll"
$hostFile = Get-ChildItem "$dotnet/packs/Microsoft.NETCore.App.Host.win-x64/*/runtimes/win-x64/native/apphost.exe" | Select-Object -Last 1
[Microsoft.NET.HostModel.AppHost.HostWriter]::CreateAppHost($hostFile.FullName,"$PSScriptRoot\$Destination\Harbor.exe",'Harbor.dll',$true,"$PSScriptRoot\$Destination\Harbor.dll",$false)
