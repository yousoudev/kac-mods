[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$GameDir,
    [switch]$Test,
    [switch]$Package
)
$ErrorActionPreference = 'Stop'
$managed = Join-Path (Resolve-Path $GameDir) 'KingdomsAndCastles_Data/Managed'
$repo = (Resolve-Path "$PSScriptRoot/../..").Path
$out = Join-Path $repo 'artifacts/ContourWallBuilding'
$sdk = @(dotnet --list-sdks)[-1]
if ($sdk -notmatch '^(\S+) \[(.+)\]$') { throw 'Install a .NET SDK with the Roslyn C# compiler.' }
$csc = Join-Path $Matches[2] "$($Matches[1])/Roslyn/bincore/csc.dll"
$null = New-Item -ItemType Directory -Force -Path $out
$common = @('/nologo', '/noconfig', '/nostdlib+', '/langversion:7.3', '/deterministic+', '/optimize+')
$refs = @('mscorlib', 'System', 'System.Core', 'netstandard', 'Assembly-CSharp', 'Assembly-CSharp-firstpass',
    '0Harmony', 'UnityEngine', 'UnityEngine.CoreModule', 'UnityEngine.InputLegacyModule', 'UnityEngine.UI',
    'UnityEngine.UIModule', 'UnityEngine.TextRenderingModule', 'Unity.TextMeshPro')
$references = foreach ($name in $refs) { '/reference:' + (Join-Path $managed "$name.dll") }
$sources = (Get-ChildItem "$PSScriptRoot/src/*.cs" | Sort-Object Name).FullName
$dll = Join-Path $out 'ContourWallBuilding.dll'
& dotnet $csc @common @references /target:library "/out:$dll" @sources
if ($LASTEXITCODE) { throw 'Mod compilation failed.' }
if ($Test) {
    $testExe = Join-Path $out 'RouteTests.exe'
    & dotnet $csc @common @references /target:exe "/out:$testExe" "$PSScriptRoot/src/ContourRoute.cs" "$PSScriptRoot/tests/RouteTests.cs"
    if ($LASTEXITCODE) { throw 'Test compilation failed.' }
    & $testExe
    if ($LASTEXITCODE) { throw 'Contour tests failed.' }
}
if ($Package) {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $version = (Get-Content -Raw "$PSScriptRoot/info.json" | ConvertFrom-Json).version
    $zipPath = Join-Path $out "ContourWallBuilding-$version.zip"
    $stream = [IO.File]::Open($zipPath, 'Create')
    try {
        $zip = [IO.Compression.ZipArchive]::new($stream, 'Create')
        try {
            $files = @($dll, "$PSScriptRoot/info.json", "$PSScriptRoot/README.md", "$repo/LICENSE") + $sources
            foreach ($file in $files) {
                $name = [IO.Path]::GetFileName($file)
                if ($file -in $sources) { $name = "src/$name" }
                $null = [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $file, "ContourWallBuilding/$name")
            }
        } finally { $zip.Dispose() }
    } finally { $stream.Dispose() }
    Write-Output $zipPath
}
