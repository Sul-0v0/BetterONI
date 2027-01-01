#requires -Version 7.2
param([string]$DLL="$PSScriptRoot/../../package/OxygenOptional/OxygenOptional.dll",[switch]$SourceOnly)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../..").Path
if(!$SourceOnly){
    $assembly=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $DLL).Path))
    $seen=@{}
    foreach($i in 0..5){
        $file="GuideBloom$i.png"
        $stream=$assembly.GetManifestResourceStream("OxygenOptional.$file")
        if(!$stream){throw "Missing $file"}
        try{
            $hash=(Get-FileHash -InputStream $stream).Hash
            if($hash -ne (Get-FileHash -LiteralPath "$root/assets/Colony/$file").Hash){throw "Stale screenshot $file"}
            if($seen[$hash]){throw "$file duplicates $($seen[$hash])"}
            $seen[$hash]=$file
        }finally{$stream.Dispose()}
    }
    'PASS six distinct in-game screenshots match embedded resources'

    # Decode one frame at a time. Each frame starts from the original RGB24
    # image, even when the previous frame changed completely different pixels.
    Add-Type -TypeDefinition @'
using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
public static class BloomMovieCheck {
    const int Pixels=864*360, Size=Pixels*3;

    public static string Verify(Stream source,int frames) {
        using(var header=new BinaryReader(source,Encoding.ASCII,true)) {
            int length=header.ReadInt32();
            // The largest legal block has one six-byte header per RGB pixel.
            if(length<8+Size+4*frames || length>8+Size+(4+9*Pixels)*frames)
                throw new InvalidDataException("Invalid uncompressed length "+length);
            using(var zip=new DeflateStream(source,CompressionMode.Decompress,true))
            using(var data=new BinaryReader(zip))
            using(var hash=SHA256.Create()) {
                if(Encoding.ASCII.GetString(data.ReadBytes(4))!="OOF1" || data.ReadInt32()!=frames)
                    throw new InvalidDataException("Expected OOF1 with "+frames+" frames");
                byte[] background=data.ReadBytes(Size);
                if(background.Length!=Size)throw new EndOfStreamException("Short 864 x 360 RGB24 background");
                var image=new byte[Size];
                var touched=new int[Pixels];
                var digests=new byte[32*frames];
                int total=8+Size;
                bool motion=false;
                for(int f=0;f<frames;f++) {
                    Buffer.BlockCopy(background,0,image,0,Size);
                    int left=data.ReadInt32();
                    total+=4;
                    if(left<0 || left>9*Pixels || left>length-total)
                        throw new InvalidDataException("Bad block length at frame "+f);
                    total+=left;
                    while(left>0) {
                        if(left<6)throw new InvalidDataException("Partial run header at frame "+f);
                        int start=data.ReadInt32(), count=data.ReadUInt16();
                        left-=6;
                        if(count==0 || count%3!=0 || start<0 || start%3!=0 || start>Size-count || count>left)
                            throw new InvalidDataException("Bad RGB run at frame "+f);
                        // No assumption about run order. Frame numbers avoid clearing the marker array.
                        for(int p=start/3;p<(start+count)/3;p++) {
                            if(touched[p]==f+1)throw new InvalidDataException("Overlapping runs at frame "+f);
                            touched[p]=f+1;
                        }
                        left-=count;
                        while(count>0) {
                            int n=data.Read(image,start,count);
                            if(n==0)throw new EndOfStreamException("Short RGB run at frame "+f);
                            start+=n;count-=n;
                        }
                    }
                    byte[] digest=hash.ComputeHash(image);
                    Buffer.BlockCopy(digest,0,digests,f*digest.Length,digest.Length);
                    for(int j=0;j<digest.Length && !motion;j++)motion=digest[j]!=digests[j];
                }
                if(total!=length || zip.ReadByte()!=-1)throw new InvalidDataException("Wrong decoded length or trailing data");
                if(!motion)throw new InvalidDataException("All decoded frames are identical");
                return Convert.ToBase64String(hash.ComputeHash(digests));
            }
        }
    }
}
'@
    $movies=@{}
    foreach($i in 0..5){
        $file="GuideBloom$i.bytes"
        $stream=$assembly.GetManifestResourceStream("OxygenOptional.$file")
        if(!$stream){throw "Missing $file"}
        try{
            $asset="$root/assets/Exuberant/previews/Bloom$i.bytes"
            if((Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash -LiteralPath $asset).Hash){throw "Stale file $asset"}
            $stream.Position=0
            $frames=if($i -lt 2){40}else{120}
            $digest=[BloomMovieCheck]::Verify($stream,$frames)
            if($movies.ContainsKey($digest)){throw "Same decoded movie as $($movies[$digest])"}
            $movies[$digest]=$file
        }catch{throw "$file failed: $($_.Exception.Message)"}
        finally{$stream.Dispose()}
    }
    'PASS six distinct animated previews match embedded resources, 560 RGB24 frames at 864 x 360'
}

# Exercise the draft and the actual guide method without Unity. Capture the
# calls into the dialog instead of substituting a second effect-name table.
$files='Settings','RanchCatalog','MenuEnglish','MenuText','GuideEnglish','OptionSearch','Navigation' |
    ForEach-Object {"$root/src/$_.cs"}
$lines=Get-Content -LiteralPath $files -Encoding utf8
$menu=Get-Content -Raw -LiteralPath "$root/src/QualityMenu.cs"
$start=$menu.IndexOf('namespace OxygenOptional {')
$lines+=$menu.Substring($start,$menu.IndexOf('public sealed partial class OptionsWindow')-$start)+'}'
$detail=Get-Content -Raw -LiteralPath "$root/src/QualityGuideDetails.cs"
$start=$detail.IndexOf('        void ExuberantExample(')
$body=$detail.Substring($start,$detail.IndexOf("`n        }",$start)+10-$start)
$checks=@'
namespace OxygenOptional {
    static class Debug { public static void LogWarning(string message) {} }
    static class Localization { public static string GetCurrentLanguageCode(){return "zh_klei";} }
    public class BloomGuideTest {
        static class Controls { public const int Title=1,Light=2; }
        static class TextAlignmentOptions { public const int Right=1; }
        string name,photo,tip,heading,stages;
        int Dialog(string title,int height,string hint) {
            heading=MenuText.T(title);tip=MenuText.T(hint);return height;
        }
        void Caption(int panel,string label,int x,int y,int w,int h,int size,int color,bool bold,int align=0) {
            if(color==Controls.Title)name=MenuText.T(label);else stages=MenuText.T(label);
        }
        void Photo(int panel,string key,int x,int y,int w,int h) {
            if(x<0 || x+w>654 || y<49 || y+h>panel-60)throw new Exception("guide bounds");
            photo=key;
        }
        /*body*/
        public static void Run() {
            var group=QualityGroup.Catalog().Find(g=>g.Id=="ExuberantEffect");
            if(group==null || !group.Guide || !group.Single)throw new Exception("effect guide missing");
            var draft=new Settings();
            var row=Option.ByKey("ExuberantEffect");
            foreach(bool en in new[]{false,true}) {
                MenuText.Configure(en?"en":"zh");
                string[] labels=en?new[]{"Original","Amber Tint","Peach Sparkles","Peach Petals","Wisps","Jade Sparkles"}:
                    new[]{"原版","琥珀改色","蜜桃星芒","桃花瓣","轻烟","青桃星芒"};
                foreach(int natural in new[]{0,1})foreach(int n in new[]{0,1,2,5,3,4,0,4,3,5,2,1,0}) {
                    draft.Set("ExuberantNaturalColor",natural);
                    draft.Set(row,n);
                    var guide=new BloomGuideTest();
                    guide.ExuberantExample(draft);
                    if(guide.photo!="Bloom"+n || guide.name!=labels[n] ||
                       guide.heading!=(en?"Exuberant Plant Effect":"旺盛变异特效") ||
                       !guide.stages.Contains(en?"Seedling":"幼苗") || !guide.tip.Contains(en?"enabled":"已开启") ||
                       guide.tip.Contains(en?"keeps the tint":"仍会染色")!=(natural==0) ||
                       draft.GetOrStock(row)!=n || draft.Get("ExuberantNaturalColor")!=natural)
                        throw new Exception("Wrong effect or tint: "+guide.photo+" "+guide.name+" "+guide.tip);
                }
            }
        }
    }
}
'@
$using=@($lines -cmatch '^using ' | Sort-Object -Unique)
$source=(($using+($lines -cnotmatch '^using ')+$checks.Replace('/*body*/',$body)) -join [Environment]::NewLine).Replace('namespace OxygenOptional {','namespace BloomGuideChecks {')
$refs=@([Newtonsoft.Json.Linq.JObject].Assembly.Location,'System.Console','System.Collections','System.Runtime.Serialization.Primitives','System.Linq.Expressions')
Add-Type -TypeDefinition $source -ReferencedAssemblies $refs -CompilerOptions '/nowarn:1701','/langversion:5'
[BloomGuideChecks.BloomGuideTest]::Run()
'PASS bilingual preview names, stage captions, draft selection, independent tint notes and unchanged settings'
