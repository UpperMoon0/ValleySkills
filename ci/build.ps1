param([string]$GamePath = $env:STARDEW_GAME_PATH)
$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($GamePath)) {
    $GamePath = Get-ItemPropertyValue -LiteralPath 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 413150' -Name InstallLocation -ErrorAction SilentlyContinue
}
if ([string]::IsNullOrWhiteSpace($GamePath)) {
    throw 'Specify -GamePath or set STARDEW_GAME_PATH to the Stardew Valley installation with SMAPI.'
}
foreach ($assembly in 'Stardew Valley.dll', 'StardewModdingAPI.dll', 'StardewValley.GameData.dll', 'smapi-internal\0Harmony.dll') {
    if (-not (Test-Path -LiteralPath (Join-Path $GamePath $assembly) -PathType Leaf)) {
        throw "Missing $assembly under $GamePath. Check the Stardew Valley and SMAPI installation."
    }
}
Set-Location "$PSScriptRoot/.."
$src = 'src'
$name = 'ValleySkills'
$manifest = Get-Content "$src/manifest.json" -Raw | ConvertFrom-Json
$version = $manifest.Version
if ($version -cnotmatch '^[0-9]+\.[0-9]+\.[0-9]+$' -or $manifest.UniqueID -cne "NsTut.$name" -or $manifest.EntryDll -cne "$name.dll") { throw 'Invalid manifest' }
foreach ($project in $src,'checks') {
    dotnet build $project -c Release "-p:GamePath=$GamePath" -p:EnableModDeploy=false
    if ($LASTEXITCODE) { throw "Failed to build $project" }
}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = (Resolve-Path "$src/bin/Release/net6.0/$name $version.zip").Path
$archive = [IO.Compression.ZipFile]::OpenRead($zip)
try {
    $expected = @("$name/manifest.json","$name/$name.dll")
    if ($name -eq 'FaultLines') {
        $expected += 'skills.json','jewelry.json','assets/items.png','assets/bench.png','assets/grinder.png' | ForEach-Object { "$name/$_" }
    }
    if (Compare-Object $expected $archive.Entries.FullName -CaseSensitive) { throw 'Unexpected archive contents' }
} finally { $archive.Dispose() }
New-Item -ItemType Directory -Force release-output | Out-Null
Copy-Item $zip "release-output/$name-$version.zip" -Force
