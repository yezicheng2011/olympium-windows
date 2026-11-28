param(
    [ValidateSet("all", "win-x64", "win-x86", "win-arm64")]
    [string]$Target = "all",
    [string]$Version = "1.0.0"
)

$ErrorActionPreference = "Stop"
$Root = Split-Path -Parent $MyInvocation.MyCommand.Path
$OutDir = Join-Path $Root "dist"
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

$rids = if ($Target -eq "all") { @("win-x64", "win-x86", "win-arm64") } else { @($Target) }

foreach ($rid in $rids) {
    $stage = Join-Path $OutDir "Olympium-Windows-$Version-$rid"
    if (Test-Path $stage) { Remove-Item -Recurse -Force $stage }
    Write-Host "==> Publishing Olympium for Windows ($rid)..."
    dotnet publish (Join-Path $Root "OlympiumWindows.vbproj") `
        -c Release -r $rid --self-contained true `
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
        -o $stage

    Copy-Item (Join-Path $Root "LICENSE"), (Join-Path $Root "NOTICE"), (Join-Path $Root "THIRD_PARTY_NOTICES.md") -Destination $stage -Force
    $zipPath = Join-Path $OutDir "Olympium-Windows-$Version-$rid.zip"
    if (Test-Path $zipPath) { Remove-Item -Force $zipPath }
    Compress-Archive -Path $stage -DestinationPath $zipPath
    Write-Host "    Created $zipPath"
}

Write-Host "Done. All Windows artifacts are in $OutDir"
