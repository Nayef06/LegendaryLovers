param(
    [string]$GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Lethal Company',
    [switch]$InstallOnly,
    [string]$BepInExCore
)

$ErrorActionPreference = 'Stop'
if (!$InstallOnly -and (Get-Process 'Lethal Company' -ErrorAction SilentlyContinue)) {
    throw 'Close the running Lethal Company window before starting the Aurel preview.'
}
if (!$BepInExCore) {
    $cache = Join-Path $env:APPDATA 'Thunderstore Mod Manager\DataFolder\LethalCompany\cache\BepInEx-BepInExPack'
    $BepInExCore = Get-ChildItem -LiteralPath $cache -Directory -ErrorAction SilentlyContinue |
        Sort-Object { [version]$_.Name } -Descending |
        ForEach-Object { Join-Path $_.FullName 'BepInExPack\BepInEx\core' } |
        Where-Object { Test-Path -LiteralPath (Join-Path $_ 'BepInEx.Preloader.dll') } |
        Select-Object -First 1
    if (!$BepInExCore) { $BepInExCore = Join-Path $GameDir 'BepInEx\core' }
}
$exe = Join-Path $GameDir 'Lethal Company.exe'
if (!(Test-Path -LiteralPath $exe) -or !(Test-Path -LiteralPath (Join-Path $BepInExCore 'BepInEx.Preloader.dll')) -or
    !(Test-Path -LiteralPath (Join-Path $GameDir 'winhttp.dll'))) {
    throw 'The preview requires Lethal Company and the BepInEx 5 Doorstop loader. Supply their paths with -GameDir and -BepInExCore.'
}

$project = Join-Path $PSScriptRoot 'Template\Template.csproj'
dotnet build $project -c Release "-p:GameDir=$GameDir" "-p:BepInExCore=$BepInExCore"
if ($LASTEXITCODE -ne 0) { throw "Plugin build failed ($LASTEXITCODE)." }
$profile = Join-Path $PSScriptRoot '.preview'
$core = Join-Path $profile 'BepInEx\core'
$plugins = Join-Path $profile 'BepInEx\plugins'
New-Item -ItemType Directory -Path $core,$plugins -Force | Out-Null
Get-ChildItem -LiteralPath $BepInExCore -File | Copy-Item -Destination $core -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Template\bin\Release\netstandard2.1\LegendaryLovers.dll') -Destination $plugins -Force
$preloader = Join-Path $core 'BepInEx.Preloader.dll'
$log = Join-Path $profile 'Player.log'
$launchOptions = @(
    '--doorstop-enabled', 'true',
    '--doorstop-target-assembly', ('"' + $preloader + '"'),
    '-logFile', ('"' + $log + '"')
)
if ($InstallOnly) { return }
Start-Process -FilePath $exe -WorkingDirectory $GameDir -ArgumentList $launchOptions -PassThru |
    Select-Object Id, ProcessName
