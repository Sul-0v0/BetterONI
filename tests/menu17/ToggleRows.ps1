#requires -Version 7.4
$ErrorActionPreference='Stop'
$src=Join-Path $PSScriptRoot '../../src'
$prefs=Get-Content -LiteralPath "$src/MenuPreferences.cs" -Raw -Encoding UTF8
foreach($name in 'QualityMenu','OptionsWindow') {
    $view=Get-Content -LiteralPath "$src/$name.cs" -Raw -Encoding UTF8
    if(([regex]::Matches($view,'owner\.BindToggle\(')).Count -ne 1 -or
       $view -notmatch 'if\(o\.IsToggle\)\s*\{\s*if\(!inactive\) owner\.BindToggle\(') {
        throw "Only active feature rows should receive a double-click handler in $name"
    }
    if($view -notmatch 'button\.onClick\.AddListener\(delegate\s*\{\s*owner\.ToggleFold\(') {
        throw "$name should still fold on a single click"
    }
}
# Compile the actual pair detector and event handlers. These doubles supply
# only the event data Unity would normally pass to the row.
$pair=$prefs.IndexOf('internal sealed class ToggleClicks')
$hit=$prefs.IndexOf('internal sealed class ToggleRowHit')
$code=$prefs.Substring($pair,$prefs.IndexOf('public sealed partial class OptionsWindow')-$pair)
$code+=$prefs.Substring($hit)
$test=@'
using System;
namespace OxygenOptional {
    class MonoBehaviour { public readonly object gameObject=new object(); }
    interface IPointerDownHandler { void OnPointerDown(PointerEventData e); }
    interface IPointerClickHandler { void OnPointerClick(PointerEventData e); }
    sealed class PointerEventData {
        public enum InputButton { Left,Right }
        public InputButton button;
        public object lastPress,pointerPress;
        public bool dragging;
    }
    public static class ToggleTests {
        static void Check(bool ok,string description) { if(!ok) throw new Exception(description); }
        static int now,toggles;
        static object previous;
        static readonly ToggleClicks pairs=new ToggleClicks();
        static ToggleRowHit Row() {
            var row=new ToggleRowHit {Clicks=pairs};
            row.Click=delegate {if(pairs.Pair(row,now,300)) toggles++;};
            return row;
        }
        static void Click(ToggleRowHit row,int at,bool right=false,bool drag=false) {
            now=at;
            var e=new PointerEventData {lastPress=previous,dragging=drag,
                button=right?PointerEventData.InputButton.Right:PointerEventData.InputButton.Left};
            row.OnPointerDown(e);
            previous=e.pointerPress=row.gameObject;
            row.OnPointerClick(e);
        }
        public static void Run() {
            var a=Row(); var b=Row();
            Click(a,0);
            Check(toggles==0,"single click");
            Click(a,300); Click(a,320);
            Check(toggles==1,"inclusive boundary and triple click");
            Click(a,430);
            Check(toggles==2,"two pairs");
            Click(a,500); Click(a,801);
            Check(toggles==2,"timeout");
            Click(b,902); Click(a,999);
            Check(toggles==2,"different rows");
            previous=new object();
            Click(a,1100);
            Check(toggles==2,"intervening child button");
            Click(a,1150,true); Click(a,1190,true);
            Click(a,1210,false,true); Click(a,1300);
            Check(toggles==2,"right clicks and drags");
            pairs.Clear();
            Check(!pairs.Pair(a,1350,150) && !pairs.Pair(a,1501,150) && pairs.Pair(a,1651,150),"minimum interval");
            Check(!pairs.Pair(a,2000,600) && pairs.Pair(a,2600,600),"extended interval");
            Check(!pairs.Pair(a,int.MaxValue-100,300) && pairs.Pair(a,int.MinValue+99,300),"timer rollover");
            Console.WriteLine("PASS toggle rows, child controls, independent folds, timing and pointer boundaries");
        }
    }
'@
Add-Type -TypeDefinition ($test+[Environment]::NewLine+$code) -CompilerOptions '/langversion:5'
[OxygenOptional.ToggleTests]::Run()
