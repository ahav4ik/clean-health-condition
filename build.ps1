[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$GamePath
)

$ErrorActionPreference = 'Stop'
$game = (Resolve-Path -LiteralPath $GamePath).Path
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$core = Join-Path $game 'BepInEx\core'
$managed = Join-Path $game 'EscapeFromTarkov_Data\Managed'
if (!(Test-Path -LiteralPath $compiler -PathType Leaf)) {
    throw 'The 64-bit .NET Framework C# compiler was not found. Install .NET Framework 4.8.'
}

$assemblies = @('BepInEx.dll', '0Harmony.dll' | ForEach-Object { Join-Path $core $_ })
$assemblies += @('UnityEngine.dll', 'UnityEngine.CoreModule.dll', 'UnityEngine.UI.dll', 'UnityEngine.UIModule.dll',
    'netstandard.dll', 'Assembly-CSharp.dll', 'ItemTemplate.Types.dll', 'ItemComponent.Types.dll', 'Sirenix.Serialization.dll' |
    ForEach-Object { Join-Path $managed $_ })
foreach ($assembly in $assemblies) {
    if (!(Test-Path -LiteralPath $assembly -PathType Leaf)) { throw "Missing build reference: $assembly" }
}
$sources = @('CleanHealthCondition.Original.cs', 'CleanHealthCondition.ReferenceArt.cs',
    'CleanHealthCondition.NativeFill.cs', 'CleanHealthCondition.Shadow.cs' |
    ForEach-Object { Join-Path $PSScriptRoot ('src\' + $_) })
$manifest = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'assets\resources.json') -Raw | ConvertFrom-Json
$resources = @($manifest.PSObject.Properties | ForEach-Object {
    $path = Join-Path $PSScriptRoot ('assets\' + $_.Value)
    if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Missing artwork resource: $path" }
    '/resource:' + $path + ',' + $_.Name
})
$outputDirectory = Join-Path $PSScriptRoot 'artifacts\bin'
$null = New-Item -ItemType Directory -Path $outputDirectory -Force
$output = Join-Path $outputDirectory 'Codex.CleanHealthCondition.dll'
$stagingDirectory = Join-Path $outputDirectory ('.build-' + [Guid]::NewGuid())
$null = New-Item -ItemType Directory -Path $stagingDirectory
$staged = Join-Path $stagingDirectory 'Codex.CleanHealthCondition.dll'
try {
    $references = @($assemblies | ForEach-Object { '/reference:' + $_ })
    & $compiler /nologo /target:library /optimize+ /warnaserror+ ('/out:' + $staged) $references $resources $sources
    if ($LASTEXITCODE -ne 0) { throw "Compilation failed with exit code $LASTEXITCODE." }
    [IO.File]::Copy($staged, $output, $true)
} finally {
    if (Test-Path -LiteralPath $staged -PathType Leaf) { Remove-Item -LiteralPath $staged }
    if (Test-Path -LiteralPath $stagingDirectory -PathType Container) { Remove-Item -LiteralPath $stagingDirectory }
}
Get-Item -LiteralPath $output
