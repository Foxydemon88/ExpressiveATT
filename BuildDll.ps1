param(
    [Parameter(Mandatory = $true)]
    [string]$GameDir,

    [string]$MelonLoaderPath = "",

    [string]$ModsPath = ""
)

$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$project = Join-Path $root "src\FacialExpressionsMod\FacialExpressionsMod.csproj"
$source = Join-Path $root "src\FacialExpressionsMod\FacialExpressionsMod.cs"
$dll = Join-Path $root "src\FacialExpressionsMod\bin\Release\net472\FacialExpressionsMod.dll"

if (-not (Test-Path -LiteralPath $project)) {
    throw "Project file not found: $project"
}

if (-not (Test-Path -LiteralPath $source)) {
    throw "Source file not found: $source"
}

if (-not (Test-Path -LiteralPath $GameDir)) {
    throw "GameDir not found: $GameDir"
}

$managedPath = Get-ChildItem -LiteralPath $GameDir -Directory |
    Where-Object { $_.Name -like "*_Data" } |
    ForEach-Object { Join-Path $_.FullName "Managed" } |
    Where-Object { Test-Path -LiteralPath $_ } |
    Select-Object -First 1

if (-not $managedPath) {
    throw "Could not find a *_Data\Managed folder under $GameDir"
}

if (-not $MelonLoaderPath) {
    $MelonLoaderPath = Join-Path $GameDir "MelonLoader\net472"
}

if (-not (Test-Path -LiteralPath (Join-Path $MelonLoaderPath "MelonLoader.dll"))) {
    throw "Could not find MelonLoader.dll in $MelonLoaderPath"
}

$msbuild = Get-Command msbuild.exe -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source -First 1
if (-not $msbuild) {
    $msbuildCandidates = @(
        "${env:ProgramFiles(x86)}\Microsoft Visual Studio\2019\Community\MSBuild\Current\Bin\MSBuild.exe",
        "${env:ProgramFiles(x86)}\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe",
        "${env:ProgramFiles}\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe"
    )

    $msbuild = $msbuildCandidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
}

if ($msbuild) {
    & $msbuild $project /p:Configuration=Release /p:GameManagedPath="$managedPath" /p:MelonLoaderPath="$MelonLoaderPath"
}

if (-not $msbuild -or $LASTEXITCODE -ne 0) {
    Write-Host "MSBuild failed or was unavailable. Falling back to csc.exe."
    $csc = "${env:windir}\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    if (-not (Test-Path -LiteralPath $csc)) {
        $csc = "${env:windir}\Microsoft.NET\Framework\v4.0.30319\csc.exe"
    }

    if (-not (Test-Path -LiteralPath $csc)) {
        throw "csc.exe was not found. Install Visual Studio Build Tools or the .NET Framework developer pack."
    }

    $outputDir = Split-Path -Parent $dll
    New-Item -ItemType Directory -Force -Path $outputDir | Out-Null

    & $csc /target:library /out:$dll `
        /reference:"$MelonLoaderPath\MelonLoader.dll" `
        /reference:"$managedPath\UnityEngine.dll" `
        /reference:"$managedPath\UnityEngine.CoreModule.dll" `
        /reference:"$managedPath\UnityEngine.IMGUIModule.dll" `
        /reference:"$managedPath\UnityEngine.InputLegacyModule.dll" `
        /reference:"${env:windir}\Microsoft.NET\Framework64\v4.0.30319\System.Core.dll" `
        $source

    if ($LASTEXITCODE -ne 0) {
        exit $LASTEXITCODE
    }
}

if (-not (Test-Path -LiteralPath $dll)) {
    throw "Build finished but DLL was not found: $dll"
}

Write-Host "Built: $dll"

if ($ModsPath) {
    if (-not (Test-Path -LiteralPath $ModsPath)) {
        New-Item -ItemType Directory -Force -Path $ModsPath | Out-Null
    }

    $target = Join-Path $ModsPath "FacialExpressionsMod.dll"
    Copy-Item -LiteralPath $dll -Destination $target -Force
    Write-Host "Copied: $target"
}
