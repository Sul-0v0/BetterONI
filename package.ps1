$ErrorActionPreference = 'Stop'
$package = Join-Path $PSScriptRoot 'package\OxygenOptional'
$dist = Join-Path $PSScriptRoot '发布'
[void][IO.Directory]::CreateDirectory($dist)
$names = @('mod.yaml','mod_info.yaml','OxygenOptional.dll')
foreach ($name in $names) {
    if (!(Test-Path -LiteralPath "$package\$name" -PathType Leaf)) { throw "Missing $name" }
}
if ((Get-ChildItem -LiteralPath $package -Force).Count -ne 3) {throw 'Unexpected release files'}
$version = [regex]::Match((Get-Content -LiteralPath "$package\mod_info.yaml" -Raw),'(?m)^version:\s*"([\d.]+)"').Groups[1].Value
if (!$version) {throw 'Missing version'}
$zipPath = "$dist\OxygenOptional-v$version.zip"
Add-Type -AssemblyName System.IO.Compression.FileSystem
$staging = "$zipPath.$([guid]::NewGuid().ToString('N')).tmp"
$zip = [IO.Compression.ZipFile]::Open($staging,[IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($name in $names) {
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, "$package\$name", "OxygenOptional/$name")
    }
} finally { $zip.Dispose() }
$zip = [IO.Compression.ZipFile]::OpenRead($staging)
try {
    if($zip.Entries.Count -ne 3) {throw 'Invalid file count'}
    foreach ($name in $names) {
        $entry = $zip.GetEntry("OxygenOptional/$name")
        $stream=$entry.Open()
        try { $hash=(Get-FileHash -InputStream $stream -Algorithm SHA256).Hash } finally { $stream.Dispose() }
        if ($hash -ne (Get-FileHash -LiteralPath "$package\$name").Hash) { throw "Invalid archive entry $name" }
        Write-Output "OK $name $hash"
    }
} finally { $zip.Dispose() }
Move-Item -LiteralPath $staging -Destination $zipPath -Force
Get-Item -LiteralPath $zipPath | Select-Object FullName,Length
