param([string]$BaselineSrc)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..\..").Path
$work=Join-Path $root 'work\opt163-sim'
[void][IO.Directory]::CreateDirectory($work)
function Test-CompostSource([string]$source,[string]$variant) {
    $src=(Resolve-Path -LiteralPath $source).Path
    # Compile the real lifecycle, event handlers, queue and bottle checks without ONI.
    $code=Get-Content -LiteralPath "$src\SupplyQCompost.cs" -Encoding utf8 -Raw
    $code=$code.Substring(0,$code.IndexOf('        void OnMenu('))+'        void OnMenu(object data) {} } }'
    $code=$code -replace '(?m)^using (HarmonyLib|TMPro|UnityEngine.UI);',''
    $bottle=Get-Content -LiteralPath "$src\SupplyQBottles.cs" -Encoding utf8 -Raw
    $from=$bottle.IndexOf('        internal static bool CanDump(')
    $to=$bottle.IndexOf('        protected override void OnDragTool(')
    $code+=' namespace OxygenOptional { static class SupplyBottleTool {
        static readonly System.Reflection.FieldInfo Marked=typeof(Dumpable).GetField("isMarkedForDumping");'
    $code+=$bottle.Substring($from,$to-$from)+$bottle.Substring($bottle.IndexOf('        internal static void Preview('))
    [IO.File]::WriteAllText("$work\CompostHandlers-$variant.cs",$code)
    $exe="$work\CompostTests-$variant.exe"
    & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:exe /codepage:65001 /optimize+ "/define:$variant" "/out:$exe" "$work\CompostHandlers-$variant.cs" "$src\SupplyCompostQueue.cs" "$PSScriptRoot\CompostTests.cs"
    if($LASTEXITCODE){throw "$variant offline compost test build failed"}
    Write-Output $variant
    & $exe
    if($LASTEXITCODE){throw "$variant offline compost test failed"}
}
if($BaselineSrc){Test-CompostSource $BaselineSrc 'BASELINE'}
Test-CompostSource "$root\src" 'CURRENT'
