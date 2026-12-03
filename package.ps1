[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$binary = Join-Path $PSScriptRoot 'artifacts\bin\Codex.CleanHealthCondition.dll'
if (!(Test-Path -LiteralPath $binary -PathType Leaf)) { throw 'Run build.ps1 before packaging.' }
$assemblyVersion = [Reflection.AssemblyName]::GetAssemblyName($binary).Version
$version = '{0}.{1}.{2}' -f $assemblyVersion.Major, $assemblyVersion.Minor, $assemblyVersion.Build
$mainSource = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'src\CleanHealthCondition.Original.cs'))
if (!$mainSource.Contains('"' + $version + '"')) { throw 'The compiled version and source version differ.' }
$directory = Join-Path $PSScriptRoot 'artifacts\release'
$null = New-Item -ItemType Directory -Path $directory -Force
$output = Join-Path $directory ('CleanHealthCondition-' + $version + '.zip')
$staged = Join-Path $directory ('.CleanHealthCondition-' + [Guid]::NewGuid() + '.zip')
$items = [ordered]@{
    'BepInEx/plugins/Codex.CleanHealthCondition.dll' = $binary
    'BepInEx/plugins/CleanHealthCondition/README.md' = Join-Path $PSScriptRoot 'README.md'
    'BepInEx/plugins/CleanHealthCondition/CHANGELOG.md' = Join-Path $PSScriptRoot 'CHANGELOG.md'
    'BepInEx/plugins/CleanHealthCondition/LICENSE' = Join-Path $PSScriptRoot 'LICENSE'
    'BepInEx/plugins/CleanHealthCondition/ASSETS.md' = Join-Path $PSScriptRoot 'ASSETS.md'
}
Add-Type -AssemblyName System.IO.Compression.FileSystem
try {
    $archive = [IO.Compression.ZipFile]::Open($staged, [IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($item in $items.GetEnumerator()) {
            $null = [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $item.Value, $item.Key,
                [IO.Compression.CompressionLevel]::Optimal)
        }
    } finally { $archive.Dispose() }
    [IO.File]::Copy($staged, $output, $true)
} finally {
    if (Test-Path -LiteralPath $staged -PathType Leaf) { Remove-Item -LiteralPath $staged }
}
Get-Item -LiteralPath $output
