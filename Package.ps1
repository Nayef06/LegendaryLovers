param(
    [string]$GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Lethal Company',
    [string]$BepInExCore = (Join-Path $GameDir 'BepInEx\core')
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
Add-Type -AssemblyName System.Drawing
$manifest = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'manifest.json') | ConvertFrom-Json
$version = $manifest.version_number
if ($manifest.name -cne 'LegendaryLovers' -or $version -notmatch '^\d+\.\d+\.\d+$') {
    throw 'Invalid package name or version.'
}
$icon = [Drawing.Image]::FromFile((Join-Path $PSScriptRoot 'icon.png'))
try {
    if ($icon.Width -ne 256 -or $icon.Height -ne 256 -or $icon.RawFormat.Guid -ne [Drawing.Imaging.ImageFormat]::Png.Guid) {
        throw 'Thunderstore requires a 256 x 256 PNG icon.'
    }
} finally { $icon.Dispose() }

$project = Join-Path $PSScriptRoot 'Template\Template.csproj'
dotnet build $project -c Release "-p:GameDir=$GameDir" "-p:BepInExCore=$BepInExCore"
if ($LASTEXITCODE -ne 0) { throw 'Release build failed.' }
$dll = Join-Path $PSScriptRoot 'Template\bin\Release\netstandard2.1\LegendaryLovers.dll'
$plugin = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'Template\Plugin.cs')
if ([Reflection.AssemblyName]::GetAssemblyName($dll).Version.ToString(3) -ne $version -or
    !$plugin.Contains('"' + $version + '"')) {
    throw 'Manifest, assembly and BepInEx versions must match.'
}

$folder = Join-Path $PSScriptRoot "build\LegendaryLovers-$version"
$zip = "$folder.zip"
$pluginPath = 'BepInEx/plugins/LegendaryLovers.dll'
New-Item -ItemType Directory -Path (Join-Path $folder 'BepInEx\plugins') -Force | Out-Null
$files = 'manifest.json','README.md','CHANGELOG.md','LICENSE','icon.png'
foreach ($name in $files) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot $name) -Destination $folder -Force
}
Copy-Item -LiteralPath $dll -Destination (Join-Path $folder $pluginPath) -Force

# Only add package files, with forward slashes and no enclosing directory.
$temp = "$zip.$([guid]::NewGuid()).tmp"
$archive = [IO.Compression.ZipFile]::Open($temp, [IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($name in ($files + $pluginPath)) {
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, (Join-Path $folder $name), $name) | Out-Null
    }
} finally { $archive.Dispose() }
Move-Item -LiteralPath $temp -Destination $zip -Force
Write-Output "Local Thunderstore package at $zip"
