param([string]$Game = "E:\Steam\steamapps\common\OxygenNotIncluded", [switch]$Preview, [switch]$QualityTest, [switch]$Q43, [switch]$LiquidLab, [switch]$StandaloneLiquid)
$ErrorActionPreference='Stop'
$managed=Join-Path $Game "OxygenNotIncluded_Data\Managed"
$refs=@('mscorlib','System','System.Core','netstandard','UnityEngine','UnityEngine.CoreModule','UnityEngine.AssetBundleModule','UnityEngine.UI','UnityEngine.UIModule','UnityEngine.InputLegacyModule','UnityEngine.TextRenderingModule','UnityEngine.TextCoreTextEngineModule','UnityEngine.TextCoreFontEngineModule','Unity.TextMeshPro','Newtonsoft.Json','0Harmony','FMODUnity','Assembly-CSharp','Assembly-CSharp-firstpass') | ForEach-Object {"/reference:$managed\$_.dll"}
$files=Get-ChildItem -LiteralPath "$PSScriptRoot\src" -Filter *.cs | Sort-Object Name | Select-Object -ExpandProperty FullName
$files+=Get-ChildItem -LiteralPath "$PSScriptRoot\src\Standalone" -Filter *.cs | Sort-Object Name | Select-Object -ExpandProperty FullName
if ($Q43 -and ($LiquidLab -or $QualityTest -or $Preview)) { throw "Choose one isolated output" }
if ($LiquidLab) {
    if ($Preview -or $QualityTest) { throw 'LiquidLab always uses a separate output directory.' }
}
$refs+="/reference:$managed\UnityEngine.ImageConversionModule.dll"
$icons='BrandIcon','QualityIcon','DataIcon','LiquidLatest','LiquidClassic' | ForEach-Object { "/resource:$PSScriptRoot\assets\Colony\$_.png,OxygenOptional.$_.png" }
$icons+=Get-ChildItem -LiteralPath "$PSScriptRoot\assets\Colony" -File -Filter 'Guide*' |
    Where-Object { $_.Extension -in '.png','.jpg' } | Sort-Object Name |
    ForEach-Object { "/resource:$($_.FullName),OxygenOptional.$($_.Name)" }
foreach($name in 'Sandstone','Granite','SandstoneIcon','GraniteIcon','NaturalTileIcon','NaturalWallIcon'){
    $icons+="/resource:$PSScriptRoot\assets\Terrain\$name.png,OxygenOptional.Terrain.$name.png"
}
foreach($effect in 'honey','petal','ripe','jade'){
    $stem="oo_ripe_$effect"
    foreach($suffix in '.png','_anim.bytes','_build.bytes'){
        $icons+="/resource:$PSScriptRoot\assets\Exuberant\anim\assets\$stem\$stem$suffix,OxygenOptional.Exuberant.$stem$suffix"
    }
}
foreach($i in 0..5) {
    $icons+="/resource:$PSScriptRoot\assets\Exuberant\previews\Bloom$i.bytes,OxygenOptional.GuideBloom$i.bytes"
}
if ($Preview -and $QualityTest) {throw 'Choose one output directory.'}
$outDir = if ($Q43) { "$PSScriptRoot\work\q43\package\OxygenOptional" } elseif ($LiquidLab) { "$PSScriptRoot\work\liquid\lab\OxygenOptional" } elseif ($Preview) { "$PSScriptRoot\work\preview-build" } elseif ($QualityTest) {
    "$PSScriptRoot\work\quality\package\OxygenOptional"
} else { "$PSScriptRoot\package\OxygenOptional" }
if ($StandaloneLiquid) {
    if ($Q43 -or $LiquidLab -or $QualityTest -or $Preview) {throw 'StandaloneLiquid uses a separate output directory.'}
    $outDir="$PSScriptRoot\work\new-liquid-live\package\OxygenOptional"
}
[void][IO.Directory]::CreateDirectory($outDir)
$out=Join-Path $outDir 'OxygenOptional.dll'
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:library /noconfig /nostdlib /codepage:65001 /utf8output /optimize+ @refs @icons "/out:$out" @files
if ($LASTEXITCODE) {throw "Build failed"}
if ($QualityTest -or $LiquidLab -or $Q43 -or $StandaloneLiquid) {
    foreach ($name in 'mod.yaml','mod_info.yaml') {
        Copy-Item -LiteralPath "$PSScriptRoot\package\OxygenOptional\$name" -Destination $outDir
    }
}
Get-FileHash -LiteralPath $out | Format-List

