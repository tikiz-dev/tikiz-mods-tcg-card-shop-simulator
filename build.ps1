param([Parameter(Mandatory = $true)][string]$Game, [string]$BepInEx = '')
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$out = Join-Path $root 'out'
New-Item -ItemType Directory -Force $out | Out-Null
$sdk = Join-Path $env:ProgramFiles 'dotnet\sdk'
$csc = (Get-ChildItem $sdk -Recurse -Filter csc.dll | Select-Object -Last 1).FullName
if (-not $BepInEx) { $BepInEx = "$Game\BepInEx\core" }
$refs = @(Get-ChildItem "$Game\Card Shop Simulator_Data\Managed\*.dll") + @(Get-Item "$BepInEx\BepInEx.dll", "$BepInEx\0Harmony.dll")
foreach ($mod in 'AutoDay', 'RivalShop', 'Haggle', 'SupplierDeals', 'Bank') {
    $rsp = Join-Path $out "$mod.rsp"
    $lines = @('-nologo', '-target:library', '-nostdlib+', '-langversion:9', '-optimize+', '-deterministic+', '-debug-', "-out:`"$out\TikizTcg$mod.dll`"")
    $sources = @("$root\$mod\*.cs")
    if (Test-Path "$root\common") { $sources += "$root\common\*.cs" }
    $lines += Get-ChildItem $sources | ForEach-Object { "`"$($_.FullName)`"" }
    $lines += $refs | ForEach-Object { "-r:`"$($_.FullName)`"" }
    [IO.File]::WriteAllText($rsp, ($lines -join "`r`n"))
    & dotnet exec $csc -noconfig "@$rsp"
    if ($LASTEXITCODE -ne 0) { throw "$mod failed" }
    $version = [regex]::Match([IO.File]::ReadAllText("$root\$mod\Plugin.cs"), 'BepInPlugin\("[^"]+", "[^"]+", "([^"]+)"').Groups[1].Value
    $zip = "$out\TikizTcg$mod-$version.zip"
    if (Test-Path $zip) { Remove-Item $zip }
    Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
    $archive = [IO.Compression.ZipFile]::Open($zip, 'Create')
    [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, "$out\TikizTcg$mod.dll", "BepInEx/plugins/TikizTcg$mod.dll")
    $archive.Dispose()
    "TikizTcg$mod $version"
}
