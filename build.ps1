param(
    [string]$GameDir = "D:\steam\steamapps\common\Usagi Shima Bunny Island",
    [switch]$Deploy
)

$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$src = Join-Path $root "src"
$managed = Join-Path $GameDir "Usagi Shima_Data\Managed"
$core = Join-Path $GameDir "BepInEx\core"
$dist = Join-Path $root "dist\UsagiShima.CustomItems"
$dll = Join-Path $dist "UsagiShima.CustomItems.dll"

if (-not (Test-Path $managed)) { throw "找不到游戏 Managed 目录: $managed" }
if (-not (Test-Path $core)) { throw "找不到 BepInEx core 目录（先装 BepInEx）: $core" }

$csc = Get-ChildItem "C:\Program Files\dotnet\sdk" -Directory |
    Sort-Object Name -Descending |
    ForEach-Object { Join-Path $_.FullName "Roslyn\bincore\csc.dll" } |
    Where-Object { Test-Path $_ } |
    Select-Object -First 1
if (-not $csc) { throw "找不到 csc.dll，请安装 .NET SDK 6+" }

$refNames = @(
    "mscorlib.dll"
    "netstandard.dll"
    "System.dll"
    "System.Core.dll"
    "UnityEngine.CoreModule.dll"
    "UnityEngine.AudioModule.dll"
    "UnityEngine.TextRenderingModule.dll"
    "UnityEngine.IMGUIModule.dll"
    "UnityEngine.ImageConversionModule.dll"
    "UnityEngine.JSONSerializeModule.dll"
    "UnityEngine.InputLegacyModule.dll"
    "UnityEngine.Physics2DModule.dll"
    "UnityEngine.dll"
    "Newtonsoft.Json.dll"
    "Assembly-CSharp.dll"
    "Assembly-CSharp-firstpass.dll"
)

$refs = @()
foreach ($n in $refNames) { $refs += ("-r:`"" + (Join-Path $managed $n) + "`"") }
$refs += "-r:`"$(Join-Path $core 'BepInEx.dll')`""
$refs += "-r:`"$(Join-Path $core '0Harmony.dll')`""

New-Item -ItemType Directory -Force -Path $dist | Out-Null

$sources = Get-ChildItem $src -Filter *.cs -Recurse | ForEach-Object { "`"$($_.FullName)`"" }

$cscArgs = @(
    "-nologo"
    "-target:library"
    "-nostdlib+"
    "-langversion:latest"
    "-optimize+"
    "-deterministic"
    "-out:`"$dll`""
) + $refs + $sources

& dotnet $csc @cscArgs
if ($LASTEXITCODE -ne 0) { throw "编译失败 (exit $LASTEXITCODE)" }

Copy-Item (Join-Path $root "manifest.json") $dist -Force
foreach ($extra in @("art", "sounds", "README.md")) {
    $p = Join-Path $root $extra
    if (Test-Path $p) { Copy-Item $p $dist -Recurse -Force }
}

Write-Host "编译完成: $dll"

if ($Deploy) {
    $pluginDir = Join-Path $GameDir "BepInEx\plugins"
    Copy-Item $dist $pluginDir -Recurse -Force
    Write-Host "已部署到: $(Join-Path $pluginDir 'UsagiShima.CustomItems')"
}


