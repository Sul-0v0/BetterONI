$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..\..").Path
$work=Join-Path $root 'work\perf-next\compost'
[void][IO.Directory]::CreateDirectory($work)
# Compile the real lifecycle, event handlers, marking checks and queue without Unity or game binaries.
$code=Get-Content -LiteralPath "$root\src\SupplyQCompost.cs" -Encoding utf8 -Raw
$code=$code.Substring(0,$code.IndexOf('        void OnMenu('))+'        void OnMenu(object data) {} } }'
$code=$code -replace '(?m)^using (HarmonyLib|TMPro|UnityEngine.UI);',''
[IO.File]::WriteAllText("$work\CompostHandlers.cs",$code)
$exe="$work\CompostTests.exe"
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:exe /codepage:65001 /optimize+ "/out:$exe" "$work\CompostHandlers.cs" "$root\src\SupplyCompostQueue.cs" "$PSScriptRoot\CompostTests.cs"
if($LASTEXITCODE){throw 'Offline compost test build failed'}
& $exe
if($LASTEXITCODE){throw 'Offline compost test failed'}
