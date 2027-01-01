#requires -Version 7.0
param(
    [string]$Game = 'E:\Steam\steamapps\common\OxygenNotIncluded'
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$managed = (Resolve-Path -LiteralPath (Join-Path $Game 'OxygenNotIncluded_Data\Managed')).Path
$run = Join-Path $root ("work\settings\" + [Guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($run)
$dll = Join-Path $run 'SettingsTests.dll'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$refs = 'mscorlib','System','System.Core','netstandard','Newtonsoft.Json' | ForEach-Object { "/reference:$managed\$_.dll" }
& $compiler /nologo /noconfig /nostdlib /target:library /codepage:65001 /utf8output /optimize+ @refs "/out:$dll" "$root\src\Settings.cs" "$root\src\RanchCatalog.cs" "$PSScriptRoot\SettingsTests.cs"
if ($LASTEXITCODE) { throw 'Settings test compilation failed' }

# Use the exact Json.NET supplied by ONI instead of the version loaded by PowerShell.
$context = [Runtime.Loader.AssemblyLoadContext]::new('SettingsTests', $true)
try {
    $json = $context.LoadFromAssemblyPath("$managed\Newtonsoft.Json.dll")
    $suite = $context.LoadFromAssemblyPath($dll).GetType('OxygenOptional.SettingsTests', $true)
    Write-Output "Settings test directory $run"
    $suite.GetMethod('Run').Invoke($null, @($run.ToString(), $json.Location.ToString()))
} finally {
    $context.Unload()
}
