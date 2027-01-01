#requires -Version 7.4
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot/../../src").Path
$files='Settings','RanchCatalog','MenuEnglish','MenuText','GuideEnglish','OptionSearch','MenuFolds','Navigation'|ForEach-Object {"$src/$_.cs"}
$lines=Get-Content -LiteralPath $files -Encoding UTF8
# Exercise the actual presentation order without loading Unity's OptionsWindow.
foreach($name in 'QualityMenu','MenuPreferences') {
    $menu=Get-Content -LiteralPath "$src/$name.cs" -Raw -Encoding UTF8
    $start=$menu.IndexOf('namespace OxygenOptional {')
    $lines+=$menu.Substring($start,$menu.IndexOf('public sealed partial class OptionsWindow')-$start)+'}'
}
$using=@($lines -cmatch '^using ' |Sort-Object -Unique)
$checks=@'
namespace OxygenOptional {
    static class Debug { public static void LogWarning(string message) { } }
    static class Localization {
        public static string code;
        public static string GetCurrentLanguageCode(){return code;}
    }
    public static class MenuTests {
        static void Check(bool ok,string detail) {if(!ok)throw new Exception(detail);}
        static void Search(string query,string key) {
            Check(OptionSearch.Find(query).Contains(Array.IndexOf(Option.All,Option.ByKey(key))),query+" -> "+key);
        }
        static void CheckDefaults(MenuPreferences p) {
            Check(p.Language=="auto","follow game language by default");
            Check(p.DoubleClickMs==300,"default feature double-click interval");
            Check(p.Quality!=p.Data,"independent display preferences");
            foreach(bool quality in new[]{true,false}) {
                var m=p.For(quality);
                var view=new MenuFolds();
                string a=quality?"Q:Pod":"Battery", b=quality?"Q:Drag":"Wire";
                view.Register(a,m.First,false,m.Single);
                view.Register(b,m.First,false,m.Single);
                Check(!view.IsOpen(a) && !view.IsOpen(b) && !m.Animate,"collapsed, instant expansion");
                view.Toggle(a,m.Single);
                view.Toggle(b,m.Single);
                Check(view.IsOpen(a) && view.IsOpen(b),"multiple groups can stay open");
            }
        }
        static void Preferences() {
            string dir=Directory.CreateTempSubdirectory("OO-menu-").FullName;
            string file=Path.Combine(dir,"menu.json"), oldPath=Store.FilePath;
            Store.FilePath=Path.Combine(dir,"settings.json");
            try {
                CheckDefaults(MenuPreferences.Load());
                Check(!File.Exists(file),"opening preferences does not write a file");
                File.WriteAllText(file,@"{""Quality"":{""Single"":true,""Animate"":true},""Data"":{""First"":true},""Language"":""en""}");
                var saved=MenuPreferences.Load();
                Check(saved.DoubleClickMs==300,"old preferences use default double-click timing");
                Check(saved.Language=="en" && saved.Quality.Single && !saved.Quality.First && saved.Quality.Animate &&
                    !saved.Data.Single && saved.Data.First && !saved.Data.Animate,"old preferences with missing fields");
                var pending=saved.Copy();
                pending.DoubleClickMs=120;
                Check(pending.DoubleClickMs==150 && saved.DoubleClickMs==300 && MenuPreferences.Load().DoubleClickMs==300,
                    "minimum and draft-only timing changes");
                pending.DoubleClickMs=900;
                Check(pending.DoubleClickMs==600,"maximum interval");
                pending.DoubleClickMs=420;
                pending.Save();
                Check(MenuPreferences.Load().DoubleClickMs==420 && pending.Copy().DoubleClickMs==420,
                    "custom double-click timing persists");
                pending.RestoreDefaults();
                CheckDefaults(pending);
                Check(saved.Quality.Single && saved.Data.First && MenuPreferences.Load().Language=="en","restore only edits the draft");
                pending.Save();
                CheckDefaults(MenuPreferences.Load());
                Check(!File.Exists(Store.FilePath),"display preferences never save gameplay changes");
                File.WriteAllText(file,@"{""Quality"":null,""Data"":{""Single"":true},""Language"":""zh""}");
                var partial=MenuPreferences.Load();
                Check(partial.Language=="zh" && partial.Data.Single && !partial.Quality.Single,"keep valid sections");
            } finally {
                Store.FilePath=oldPath;
                File.Delete(file);
                File.Delete(file+".bak");
                Directory.Delete(dir);
            }
            Console.WriteLine("PASS display defaults, saved preferences and reset in both sections");
        }
        static void GeneralMenu() {
            var tab=CategoryNavigation.ForSection(true).Active;
            Check(tab.Name==Categories.General,"quality opens on General");
            var cards=QualityGroup.Catalog().FindAll(g=>Option.ByKey(g.Keys[0]).Category==tab.Name);
            Check(String.Join(",",cards.ConvertAll(g=>g.Id))==
                "Pod,Drag,RememberToolFilters,FallingSand,Terrain,DigBothLayers,Build,Copy,BuildPinyin,BulkHideIcons,EmptyBottles",
                "General card order");
            Check(cards[5].Single && !cards[5].Guide,"independent two-layer digging switch");
            var names=MenuText.English
                ?new[]{"Printing Pod","Drag Selection","Remember Tool Filters","Dig Fallen Material","Natural Construction","Dig Both Layers"}
                :new[]{"打印舱","框选辅助","记住工具筛选","坠落物补挖","自然建造","一次挖掉地块和背景墙"};
            for(int i=0;i<names.Length;i++) {
                var card=cards[i];
                Check(MenuText.T(card.Title??Option.ByKey(card.Id).Name)==names[i],"General title "+i);
                var hits=OptionSearch.Find(names[i]);
                Check(hits.Exists(id=>Array.IndexOf(card.Keys,Option.All[id].Key)>=0),"search "+names[i]);
            }
            foreach(bool first in new[]{false,true}) {
                var view=new MenuFolds { Scroll=0f };
                foreach(var card in cards) if(!card.Single) view.Register("Q:"+card.Id,first,false,false);
                foreach(var card in cards) Check(view.IsOpen("Q:"+card.Id)==(first && card.Id=="Pod"),
                    "first group preference "+card.Id);
            }
        }
        public static void Run() {
            Preferences();
            Localization.code="zh_klei";
            MenuText.Configure("auto");
            Check(!MenuText.English && MenuText.T("模组设置")=="模组设置","follow Chinese");
            var zhEffects=new[]{"原版","琥珀改色","蜜桃星芒","桃花瓣","轻烟","青桃星芒"};
            for(int i=0;i<zhEffects.Length;i++)
                Check(MenuText.ExuberantName(i)==zhEffects[i],"Chinese Exuberant label "+i);
            GeneralMenu();
            var overlays=QualityGroup.Catalog().FindAll(g=>Option.ByKey(g.Keys[0]).Category=="概览");
            int rail=overlays.FindIndex(g=>g.Id=="RailDirection");
            Check(overlays.Count==7 && rail>=0 && rail+1<overlays.Count && overlays[rail+1].Id=="RailCargoVisibility" &&
                overlays[rail+1].Single && !overlays[rail+1].Guide,"independent cargo visibility switch below rail direction");
            Search("修复轨道货物穿墙显示","RailCargoVisibility");
            var graphics=QualityGroup.Catalog().FindAll(g=>Option.ByKey(g.Keys[0]).Category==Categories.Graphics);
            Check(String.Join(",",graphics.ConvertAll(g=>g.Id))=="Light,Camera,Text,LiquidAppearance,WallCover" &&
                !graphics[4].Single && graphics[4].Guide && graphics[4].Title=="墙板遮挡管线" &&
                String.Join(",",graphics[4].Keys)=="WallHidesUtilities,PlateHidesUtilities,GlassHidesUtilities",
                "wall cover group and illustrated guide after liquid appearance");
            foreach(var key in graphics[4].Keys)Search("墙板遮挡管线",key);
            MenuText.Configure("en");
            Check(MenuText.T("双击间隔")=="Double-click Interval" && MenuText.T("毫秒")=="ms" &&
                MenuText.T("双击功能行即可切换开关。间隔可设为 150 至 600 毫秒。").StartsWith("Double-click"),
                "translated double-click settings");
            Check(MenuText.English && MenuText.T("规则调整")=="Game Rules","explicit English");
            GeneralMenu();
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
            Search("Restore Exuberant Crop Colors","ExuberantNaturalColor");
            Search("Exuberant Plant Effect","ExuberantEffect");
            var cargo=Option.ByKey("RailCargoVisibility");
            Check(MenuText.T(cargo.Name)=="Fix Conveyor Cargo Visibility" &&
                MenuText.T(cargo.Help).Contains("Shipping Overlay"),"rail cargo visibility label and overlay exception");
            Search("Fix Conveyor Cargo Visibility","RailCargoVisibility");
            Search("Shipping Overlay stalled cargo","RailCargoVisibility");
            Check(MenuText.T(graphics[4].Title)=="Walls Hide Utilities","translated wall cover group");
            var wallNames=new[]{"Drywall","Tempshift Plate","Glass Backwall"};
            for(int i=0;i<wallNames.Length;i++){
                var utility=Option.ByKey(graphics[4].Keys[i]);
                Check(MenuText.T(utility.Name)==wallNames[i] && MenuText.T(utility.Help).Contains("Overlays"),
                    "wall rendering label and help "+i);
                foreach(var term in new[]{"Walls Hide Utilities",wallNames[i],"墙板 贴纸","画面 电弧蛞蝓"})Search(term,utility.Key);
            }
            var effect=Option.ByKey("ExuberantEffect");
            var enEffects=new[]{"Original","Amber Tint","Peach Sparkles","Peach Petals","Wisps","Jade Sparkles"};
            Check(effect.Max==enEffects.Length-1 && MenuText.T("原版")=="Default","only the effect uses Original");
            int[] order={0,1,2,5,3,4};
            for(int i=0;i<order.Length;i++) {
                int next=order[(i+1)%order.Length];
                Check(Option.StepExuberant(order[i],1)==next && Option.StepExuberant(next,-1)==order[i],
                    "Exuberant arrows and wraparound "+order[i]+" <-> "+next);
            }
            for(int n=0;n<enEffects.Length;n++) {
                Check(MenuText.ExuberantName(n)==enEffects[n],"English Exuberant label "+n);
                Search(enEffects[n],effect.Key);
                Search(zhEffects[n],effect.Key);
            }
            Search("radiation reaction","RadiationThreshold");
            Search("Somnium Synthesizer","DreamGasType");
            Search("Hide Starving Critter Alerts","CritterHunger");
            Search("Salt Water Geyser","GeyserKg_salt_water");
            Search("Gold Volcano","GeyserKg_molten_gold");
            Search("Natural Gas Geyser","GeyserKg_methane");
            Search("Gas Vents Shutoff Pressure","GeyserKg_methane");
            Search("Geysers and Fissures Shutoff Pressure","GeyserKg_oil_drip");
            Search("Volcanoes Shutoff Pressure","GeyserKg_molten_gold");
            Check(MenuText.T(Option.SpringTip).Contains("kg/tile") && MenuText.T(Option.SpringTip).Contains("Analyze"),
                "translated pressure tooltip");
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
            Console.WriteLine("PASS {0} catalog strings, bilingual General order, first group, language choice, input, search and terrain presets",entries);
        }
    }
}
'@
$source=($using+($lines -cnotmatch '^using ')+$checks) -join [Environment]::NewLine
$refs=@([Newtonsoft.Json.Linq.JObject].Assembly.Location,'System.Console','System.Collections','System.Runtime.Serialization.Primitives','System.Linq.Expressions')
Add-Type -TypeDefinition $source -ReferencedAssemblies $refs -CompilerOptions '/nowarn:1701','/langversion:5'
[OxygenOptional.MenuTests]::Run()
