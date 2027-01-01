#requires -Version 7.2
param([string]$DLL="$PSScriptRoot/../../package/OxygenOptional/OxygenOptional.dll")
$ErrorActionPreference='Stop'
$assets=Join-Path $PSScriptRoot '../../assets/Exuberant/anim/assets'
# Load only the manifest from an in-memory copy. No Unity or game types are needed.
$assembly=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $DLL).Path))
$prefix='OxygenOptional.Exuberant.'
$names=@($assembly.GetManifestResourceNames() | Where-Object { $_.StartsWith($prefix,[StringComparison]::Ordinal) })
if($names.Count -ne 12){throw "Expected 12 embedded Exuberant resources, found $($names.Count)"}

function Read-Asset([string]$Stem,[string]$Suffix) {
    $name="$prefix$Stem$Suffix"
    if($name -cnotin $names){throw "Missing resource $name"}
    $source=[IO.File]::ReadAllBytes((Join-Path $assets "$Stem/$Stem$Suffix"))
    $stream=$assembly.GetManifestResourceStream($name)
    try {
        $reader=[IO.BinaryReader]::new($stream)
        $bytes=$reader.ReadBytes([int]$stream.Length)
        if(!$bytes.Length -or ![Collections.StructuralComparisons]::StructuralEqualityComparer.Equals($source,$bytes)){throw "Asset mismatch $name"}
        return [IO.BinaryReader]::new([IO.MemoryStream]::new($bytes,$false))
    } finally { $stream.Dispose() }
}
function Read-Label([IO.BinaryReader]$Reader) {
    $n=$Reader.ReadInt32()
    if($n -lt 1 -or $n -gt 1024){throw "Invalid KAnim name length $n"}
    return [Text.Encoding]::ASCII.GetString($Reader.ReadBytes($n))
}
function Test-Atlas([IO.BinaryReader]$Png) {
    # Our atlases are non-interlaced, 256 x 256, 8-bit RGBA.
    $header=[BitConverter]::ToString($Png.ReadBytes(29)).Replace('-','')
    if($header -cne '89504E470D0A1A0A0000000D4948445200000100000001000806000000'){throw 'Unexpected PNG header'}
    $data=[IO.MemoryStream]::new()
    try {
        [void]$Png.ReadUInt32() # IHDR CRC
        do {
            $size=[Net.IPAddress]::NetworkToHostOrder($Png.ReadInt32())
            if($size -lt 0 -or $size -gt $Png.BaseStream.Length){throw 'Invalid PNG chunk'}
            $kind=[Text.Encoding]::ASCII.GetString($Png.ReadBytes(4))
            $block=$Png.ReadBytes($size)
            if($kind -ceq 'IDAT'){$data.Write($block,0,$size)}
            [void]$Png.ReadUInt32()
        } until($kind -ceq 'IEND')
        if($Png.BaseStream.Position -ne $Png.BaseStream.Length){throw 'Unexpected bytes after IEND'}
        $data.Position=0
        $z=[IO.Compression.ZLibStream]::new($data,[IO.Compression.CompressionMode]::Decompress)
        try {
            $buffer=[byte[]]::new(8192)
            $total=0
            while(($read=$z.Read($buffer,0,$buffer.Length)) -gt 0){
                $total+=$read
                if($total -gt 256*1025){throw 'Oversized atlas'}
            }
            if($total -ne 256*1025){throw 'Missing RGBA scanlines'}
        } finally { $z.Dispose() }
    } finally { $data.Dispose() }
}
function Test-SymbolTable([IO.BinaryReader]$Reader,$Ids,[string]$Stem) {
    if($Reader.ReadInt32() -ne $Ids.Count){throw 'Symbol count mismatch'}
    $table=@{}
    foreach($i in 1..$Ids.Count){
        $id=$Reader.ReadInt32()
        $label=Read-Label $Reader
        if(!$Ids.Contains($id) -or !$label.StartsWith($Stem+'_')){throw "Unmatched symbol $label"}
        $table.Add($id,$label)
    }
    if($Reader.BaseStream.Position -ne $Reader.BaseStream.Length){throw 'Unexpected KAnim trailer'}
    return $table
}
$sparkleTracks=@{}
function Test-Frames([IO.BinaryReader]$Build,[IO.BinaryReader]$Anim,[string]$Stem) {
    if([Text.Encoding]::ASCII.GetString($Build.ReadBytes(4)) -cne 'BILD' -or $Build.ReadInt32() -ne 10){throw 'Expected BILD 10'}
    $count=$Build.ReadInt32()
    if($count -ne 4 -or $Build.ReadInt32() -ne $count -or (Read-Label $Build) -cne $Stem){throw 'Invalid build header'}
    $ids=[Collections.Generic.HashSet[int]]::new()
    foreach($i in 1..$count){
        $id=$Build.ReadInt32()
        if(!$ids.Add($id) -or $Build.ReadInt32() -ne $id){throw 'Duplicate or mismatched build symbol'}
        # Channel, flags, number of frames, source frame, duration, texture index.
        foreach($expected in 0,0,1,0,1,0){if($Build.ReadInt32() -ne $expected){throw 'Invalid sprite definition'}}
        foreach($expected in 0,0,128,128){if($Build.ReadSingle() -ne $expected){throw 'Invalid sprite bounds'}}
        $u=$Build.ReadSingle(); $v=$Build.ReadSingle()
        if($u -notin 0,.5 -or $v -notin 0,.5 -or $Build.ReadSingle() -ne ($u+.5) -or $Build.ReadSingle() -ne ($v+.5)){throw 'Invalid atlas UV'}
    }
    $symbols=Test-SymbolTable $Build $ids $Stem
    if([Text.Encoding]::ASCII.GetString($Anim.ReadBytes(4)) -cne 'ANIM' -or $Anim.ReadInt32() -ne 5){throw 'Expected ANIM 5'}
    $elements=$Anim.ReadInt32()
    $frames=$Anim.ReadInt32()
    $fps=if($Stem -ceq 'oo_ripe_petal'){27}else{30}
    if($frames -ne 120 -or $Anim.ReadInt32() -ne 1 -or (Read-Label $Anim) -cne 'idle' -or
       !$ids.Contains($Anim.ReadInt32()) -or $Anim.ReadSingle() -ne $fps -or $Anim.ReadInt32() -ne $frames){throw "Expected one 120-frame idle loop at $fps fps"}
    $peak=0
    if($Stem -in 'oo_ripe_honey','oo_ripe_jade'){
        # The two palettes have separate symbol IDs but must play the same marks at the same time.
        $track=[Collections.Generic.List[string]]::new()
        $sparkleTracks[$Stem]=$track
        $stars=0
        $edge=0.0
        $low=$high=0
    }else{$track=$null}
    for($frame=0;$frame -lt $frames;$frame++){
        for($n=0;$n -lt 4;$n++){if(![float]::IsFinite($Anim.ReadSingle())){throw "Bad bounds at $frame"}}
        $length=$Anim.ReadInt32()
        if($null -ne $track){$track.Add("frame=$frame length=$length")}
        if($length -lt 0 -or $length -gt 120){throw "Invalid element count at $frame"}
        $peak=[Math]::Max($peak,$length)
        $elements-=$length
        for($j=0;$j -lt $length;$j++){
            $id=$Anim.ReadInt32()
            if(!$ids.Contains($id) -or $Anim.ReadInt32() -ne 0 -or $Anim.ReadInt32() -ne $id -or $Anim.ReadInt32() -ne 0){throw "Bad symbol at $frame"}
            # Alpha/RGB, affine transform, then depth.
            if($null -ne $track){
                $track.Add($symbols[$id].Substring($Stem.Length))
                $transform=$Anim.ReadBytes(44)
                $track.Add([Convert]::ToBase64String($transform))
                # The sprite is a 128 px square, centred at (tx,ty), with 200 units per cell.
                $x=[BitConverter]::ToSingle($transform,32)
                $y=-[BitConverter]::ToSingle($transform,36)
                $halfWidth=64*([Math]::Abs([BitConverter]::ToSingle($transform,16))+
                               [Math]::Abs([BitConverter]::ToSingle($transform,24)))
                $edge=[Math]::Max($edge,([Math]::Abs($x)+$halfWidth)/200.0)
                if($symbols[$id].EndsWith('_spark')){
                    $stars++
                    if($y -lt 72){$low++}
                    if($y -gt 160){$high++}
                }
                $Anim.BaseStream.Position-=44
            }
            for($n=0;$n -lt 11;$n++){if(![float]::IsFinite($Anim.ReadSingle())){throw "Invalid element at $frame"}}
        }
    }
    if($null -ne $track){
        if($edge -gt .42 -or $peak -gt 4 -or $stars -lt 145 -or $low -lt 10 -or $high -lt 10){
            throw "Unexpected sparkle footprint or cadence: edge=$edge, peak=$peak, stars=$stars, low=$low, high=$high"
        }
        "PASS $Stem stays within $([Math]::Round($edge,3)) cells of its plant centre, $stars main-star frames"
    }
    if($elements -ne 0 -or $peak -lt 1 -or $Anim.ReadInt32() -ne $peak){throw 'Element totals differ'}
    $animSymbols=Test-SymbolTable $Anim $ids $Stem
    foreach($id in $ids){if($symbols[$id] -cne $animSymbols[$id]){throw 'Build and animation symbol names differ'}}
    "PASS $Stem PNG/BILD/ANIM matched source, $count sprites, $frames frames at $fps fps, peak $peak"
}

foreach($effect in 'honey','petal','ripe','jade'){
    $stem="oo_ripe_$effect"
    $png=$build=$anim=$null
    try {
        $png=Read-Asset $stem '.png'
        $build=Read-Asset $stem '_build.bytes'
        $anim=Read-Asset $stem '_anim.bytes'
        Test-Atlas $png
        Test-Frames $build $anim $stem
    } catch {throw "$stem failed: $($_.Exception.Message)"}
    finally {foreach($reader in $png,$build,$anim){if($reader){$reader.Dispose()}}}
}
if(($sparkleTracks.oo_ripe_honey -join '|') -cne ($sparkleTracks.oo_ripe_jade -join '|')){throw 'Sparkle motions differ'}
if((Get-FileHash "$assets/oo_ripe_honey/oo_ripe_honey.png").Hash -eq (Get-FileHash "$assets/oo_ripe_jade/oo_ripe_jade.png").Hash){throw 'Identical sparkle palettes'}
'PASS Peach and Jade Sparkles use distinct atlases and identical marks and transforms in all 120 frames'
'PASS 4 animation sets, 12 embedded resources, 480 frames'
& "$PSScriptRoot/Guide.ps1" -DLL $DLL
