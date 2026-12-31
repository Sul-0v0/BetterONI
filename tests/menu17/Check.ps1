#requires -Version 7.4
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot/../../src").Path
$files='Settings','MenuEnglish','MenuText','GuideEnglish','OptionSearch'|ForEach-Object {"$src/$_.cs"}
$lines=Get-Content -LiteralPath $files -Encoding UTF8
$using=@($lines -cmatch '^using ' |Sort-Object -Unique)
$checks=@'
namespace OxygenOptional {
    static class Localization {
        public static string code;
        public static string GetCurrentLanguageCode(){return code;}
    }
    public static class MenuTests {
        static void Check(bool ok,string detail) {if(!ok)throw new Exception(detail);}
        static void Search(string query,string key) {
            Check(OptionSearch.Find(query).Contains(Array.IndexOf(Option.All,Option.ByKey(key))),query+" -> "+key);
        }
        public static void Run() {
            Localization.code="zh_klei";
            MenuText.Configure("auto");
            Check(!MenuText.English && MenuText.T("模组设置")=="模组设置","follow Chinese");
            MenuText.Configure("en");
            Check(MenuText.English && MenuText.T("规则调整")=="Game Rules","explicit English");
            Check(Localization.code=="zh_klei","menu must not change the game locale");
            int entries=0;
            foreach(var o in Option.All) {
                foreach(var raw in new[]{o.Category,o.BuildingTitle,o.Parameter,o.Help,o.Unit,o.Alt,o.SectionTitle,
                                          o.Format(o.Stock,false),o.Display(o.Max)}) {
                    if(String.IsNullOrEmpty(raw))continue;
                    string value=MenuText.T(raw);
                    foreach(char ch in value) Check(ch<'一'||ch>'龥',o.Key+" / "+value);
                    entries++;
                }
            }
            Check(MenuText.Input(MenuText.T(Option.UnlimitedLabel))==Option.UnlimitedLabel,"unlimited input");
            Check(MenuText.Input(MenuText.T("原版"))=="原版","color input");
            Check(MenuText.Liquid("LiquidCarbonDioxide","x")=="Liquid Carbon Dioxide","element name");
            Search("Game Rules Smart Battery","SmartBatteryKJ");
            Search("Scale byproducts","MethaneGeneratorLinkOutputs");
            Search("Keep harvest cost","ColdWheatKeepCropCost");
            Search("Recipe time","MetalRefineryRecipeTimePercent");
            Search("Coal yield","HatchCoalPercent");
            Search("Polluted Brine","DesalinatorMurkyBrinePercent");
            Search("Plastic Monomer","PolymerizerFeedKg");
            Search("Large Gas Cargo Canister","GasCargoBayClusterKg");
            Search("natural tile","NaturalTileKg");
            Search("natural backwall","NaturalWallKg");
            Search("radiation reaction","RadiationThreshold");
            Search("Somnium Synthesizer","DreamGasType");
            Search("Hide Starving Critter Alerts","CritterHunger");
            Search("Salt Water Geyser","GeyserKg_salt_water");
            Search("Gold Volcano","GeyserKg_molten_gold");
            Search("Natural Gas Geyser","GeyserKg_methane");
            Search("High Gas Pressure","HighGasOverlay");
            foreach(string code in new[]{"en","",null}) {
                Localization.code=code;
                MenuText.Configure("auto");
                Check(MenuText.English,"follow game "+code);
                MenuText.Configure("zh");
                Check(!MenuText.English && MenuText.Liquid("Water","x")=="水","explicit Chinese");
            }
            Search("规则调整 电线","WireKW");
            Search("数值更改 电线","WireKW");
            Search("Game Rules Smart Battery","SmartBatteryKJ");
            Search("Natural Construction","NaturalWallKg");
            var s=new Settings();
            var tile=Option.ByKey("NaturalTileKg");var wall=Option.ByKey("NaturalWallKg");
            Check(s.GetOrStock(tile)==2000 && s.GetOrStock(wall)==250,"initial masses");
            s.Set(tile,1250);s.Set(wall,50);
            Check(s.GetOrStock(tile)==1250 && s.GetOrStock(wall)==50,"independent masses");
            Check(s.Get("NaturalTile")==0 && s.Get("NaturalWall")==0,"presets cannot enable gameplay");
            Console.WriteLine("PASS {0} catalog strings, language choice, input, search and terrain presets",entries);
        }
    }
}
'@
$source=($using+($lines -cnotmatch '^using ')+$checks) -join [Environment]::NewLine
$refs=@([Newtonsoft.Json.Linq.JObject].Assembly.Location,'System.Console','System.Collections','System.Runtime.Serialization.Primitives','System.Linq.Expressions')
Add-Type -TypeDefinition $source -ReferencedAssemblies $refs -CompilerOptions '/nowarn:1701','/langversion:5'
[OxygenOptional.MenuTests]::Run()
