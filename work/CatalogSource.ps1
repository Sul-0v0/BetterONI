# Read only the option catalog and navigation for tools that run without Unity.
param([Parameter(Mandatory)][ValidatePattern('^[A-Za-z_][A-Za-z_0-9]*$')][string]$Namespace)
$settings = Get-Content -LiteralPath "$PSScriptRoot\..\src\Settings.cs" -Raw -Encoding UTF8
$navigation = Get-Content -LiteralPath "$PSScriptRoot\..\src\Navigation.cs" -Raw -Encoding UTF8
$catalog = $settings.Substring(0, $settings.IndexOf('internal static class Store')) + '}'
$catalog += [Environment]::NewLine + ((Get-Content -LiteralPath "$PSScriptRoot\..\src\RanchCatalog.cs" -Raw -Encoding UTF8) -replace '(?m)^using .+;', '')
$source = ($catalog -replace '(?m)^using Newtonsoft\..+;', '') + [Environment]::NewLine +
    ($navigation -replace '(?m)^using .+;', '')
# Different Add-Type callers can share one PowerShell session.
$source.Replace('namespace OxygenOptional {', "namespace $Namespace {")
