#requires -Version 7.0
param([string]$Game = 'E:\Steam\steamapps\common\OxygenNotIncluded')
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$managed = (Resolve-Path -LiteralPath "$Game\OxygenNotIncluded_Data\Managed").Path
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$refs = 'mscorlib','System','System.Core','netstandard','Newtonsoft.Json' | ForEach-Object { "/reference:$managed\$_.dll" }

# Compile the real session and settings code as a single C# 5 assembly, isolated from Unity.
$checks = @'
using System;
using System.IO;
namespace OxygenOptional {
    public static class InteractionTests {
        static void Check(bool ok, string description) {
            if (!ok) throw new Exception(description);
        }
        // Compile the actual row handlers with a minimal view. Exercise the
        // same draft, parent/child settings and remembered values as a click.
        sealed class TestRow {
            TestRow owner { get { return this; } }
            TestRow[] rows=new TestRow[0];
            int hintUpdates;
            void RefreshRuleHelp() { hintUpdates++; }
            Settings draft;
            int index,remembered;
            int[] rememberedChildren;
            int[] chanceWeights;
            static class Entry { internal static bool Available(Option item) { return true; } }
            Option o;
            bool inactive,Editing,refilter;
            Option invalidInput;
            static class NativeUI {
                internal static int sounds;
                internal static void PlayToggle(bool on) { sounds++; }
            }
            void Commit() { Editing=false; Set(o.Example,false); }
            int refreshCount;
            void Refresh(bool reset,bool sliding=false) { refreshCount++; }
            void Info() {}
            // MENU HANDLERS
            // ROW HANDLERS
            internal void CheckRuleHints() {
                draft=new Settings();
                var water=new TestRow {o=Option.ByKey("ColdWheatSupplyWater")};
                var soil=new TestRow {o=Option.ByKey("ColdWheatSupplyDirt")};
                var press=new TestRow {o=Option.ByKey("PolymerizerFeedKg")};
                var small=new TestRow {o=Option.ByKey("PowerTransformerSmallOutputW")};
                var large=new TestRow {o=Option.ByKey("PowerTransformerOutputW")};
                rows=new[]{this,null,water,soil,press,small,large};
                o=Option.ByKey("ColdWheatCycles");
                index=Array.IndexOf(Option.All,o);
                Set(90,false);
                Check(water.hintUpdates==1 && soil.hintUpdates==1 && small.hintUpdates==0 &&
                    large.hintUpdates==0 && press.hintUpdates==0,"only sibling crop hints refresh");
                o=Option.ByKey("BasicWireKW");
                index=Array.IndexOf(Option.All,o);
                Set(o.Example,false);
                Check(small.hintUpdates==1 && large.hintUpdates==1 && water.hintUpdates==1 &&
                    soil.hintUpdates==1 && press.hintUpdates==0,"wire rating refreshes both transformer hints");
                o=Option.ByKey("RanchBirth_Hatch_HatchHardEgg");
                index=Array.IndexOf(Option.All,o);
                var self=new TestRow {o=o.BirthGroup[0],draft=draft};
                var sage=new TestRow {o=o.BirthGroup[2],draft=draft};
                rows=new[]{this,null,self,sage,water};
                Set(1000,true);
                Set(355,true);
                Check(self.Value+Value+sage.Value==1000 && Value==355 && sage.Value>0 &&
                    self.refreshCount==2 && sage.refreshCount==2 && water.hintUpdates==1,
                    "all visible chances follow a drag through 100%");
                RestoreStock();
                Check(self.Value==self.o.Stock && Value==o.Stock && sage.Value==sage.o.Stock,
                    "clicking the stock label resets this species only");
            }
            void CheckFilters(Option option,bool adjusted,bool pending) {
                filter=0; Check(!Filtering && !Reviewing && Included(option) && ChangedInView(option)==adjusted,"all "+option.Key);
                filter=1; Check(Filtering && !Reviewing && Included(option)==adjusted,"adjusted "+option.Key);
                filter=2; Check(Filtering && Reviewing && Included(option)==pending,"pending "+option.Key);
            }
            internal void FilterAndUndo(string dir) {
                Store.Init(dir);
                var live=new Settings { Wheel=800 };
                live.Set("StationInventory",1);
                live.Set("NoDreamGas",1);
                live.LiquidStyles["CrudeOil"]=1;
                Store.Save(live);
                var session=new OptionsSession(live);
                draft=session.Draft;
                var wheel=Option.ByKey("WheelW");
                var station=Option.ByKey("StationOrders");
                var inventory=Option.ByKey("StationInventory");
                var liquid=Option.ByKey("LiquidAppearance");
                var gas=Option.ByKey("DreamGasRateG");
                Check(PendingCount()==0,"loaded custom values are not pending changes");
                CheckFilters(wheel,true,false);
                CheckFilters(station,true,false);
                CheckFilters(inventory,true,false);
                CheckFilters(liquid,true,false); // inactive master with retained liquid choices
                CheckFilters(gas,true,false);    // child alone changes the grouped row
                var hunger=Option.ByKey("CritterHunger");
                Check(hunger.Stock==0 && hunger.Example==1 && draft.GetOrStock(hunger)==0,
                    "critter notification removal is opt-in");
                // Include default-on switches and dormant presets in the same filter checks.
                foreach(string key in new[]{"CopyFacade","DragKeepVisible","CritterHunger","ParticleInjury","DragEdgeRange","RailDirection","RailCargoVisibility",
                    "WallHidesUtilities","PlateHidesUtilities","GlassHidesUtilities","DigBothLayers"}) {
                    var setting=Option.ByKey(key);
                    CheckFilters(setting,false,false);
                    draft.Set(setting,setting.Example);
                    CheckFilters(setting,true,true);
                    draft.Set(setting,setting.Stock);
                    CheckFilters(setting,false,false);
                }
                draft.Wheel=900;
                Check(PendingCount()==1 && Adjusted(wheel),"custom to custom counts as a pending edit");
                CheckFilters(wheel,true,true);
                draft.Set("StationOrders",1);
                CheckFilters(station,true,true);
                CheckFilters(inventory,true,true); // searches can find either half of the same switch
                draft.Set("StationOrders",0);
                draft.Set("StationInventory",0);
                Check(PendingCount()==2 && !Adjusted(station),"inventory-only change belongs to station");
                CheckFilters(station,false,true);
                CheckFilters(inventory,false,true);
                draft.Set("StationOrders",1);
                Check(PendingCount()==2 && Adjusted(station),"both station keys count once");
                CheckFilters(station,true,true);
                CheckFilters(inventory,true,true);
                draft.Set("LiquidAppearance",1);
                CheckFilters(liquid,true,true);
                draft.Set("LiquidAppearance",0);
                CheckFilters(liquid,true,false);
                draft.LiquidStyles.Clear();
                draft.LiquidStyles["SaltWater"]=1;
                Check(PendingCount()==3 && Differs(liquid),"same-size liquid selection replacement");
                CheckFilters(liquid,true,true);
                draft.Set("NoDreamGas",0);
                CheckFilters(gas,false,true);
                draft.Set("DreamGasType",3);
                Check(PendingCount()==4 && Differs(gas),"two gas child edits share one pending row");
                CheckFilters(gas,true,true);
                session.Reset(null);
                Check(PendingCount()==4 && !Adjusted(wheel) && !Adjusted(liquid),"pending restore to defaults");
                foreach(var option in new[]{wheel,station,inventory,liquid,gas}) CheckFilters(option,false,true);
                session.Revert();
                draft=session.Draft;
                Check(PendingCount()==0 && draft.Same(live) && Store.Read(Store.FilePath).Same(live) &&
                      !session.Dirty && !session.NeedsRestartPrompt,"undo grouped edits including hidden rows");
                foreach(var option in new[]{wheel,station,inventory,liquid,gas}) CheckFilters(option,true,false);
                draft.Set("CopyFacade",0);
                draft.Set("StationOrders",1);
                draft.LiquidStyles["SaltWater"]=1;
                draft.Set("DreamGasType",3);
                Check(PendingCount()==4,"mixed cross-section edits");
                session.Save();
                Check(PendingCount()==0 && !session.Dirty && session.NeedsRestartPrompt,
                    "saved changes leave pending view even before restart");
                foreach(var option in new[]{Option.ByKey("CopyFacade"),station,inventory,liquid,gas})
                    CheckFilters(option,true,false);
                Console.WriteLine("PASS adjusted vs pending, grouped rows, dormant liquids, mixed save and undo");
            }
            internal void Run(string dir) {
                Store.Init(dir);
                var session=new OptionsSession(Store.Saved.Copy());
                session.Draft.Set("ItemWeights",1);
                session.Draft.LiquidStyles.Add("SaltWater",1);
                session.Save();
                draft=session.Draft;
                int rows=0;
                for(index=0;index<Option.All.Length;index++) {
                    o=Option.All[index];
                    if(o.IsQuality || o.Parent!=null) continue;
                    rows++;
                    if(o.Children!=null) {
                        rememberedChildren=new int[o.Children.Length];
                        foreach(var child in o.Children) draft.Set(child,child.Example);
                    }
                    int custom=o.Example==o.Stock?(o.Min==o.Stock?o.Max:o.Min):o.Example;
                    filter=1;
                    Set(custom,false);
                    Check(Enabled,"setup "+o.Key);
                    var saved=draft.Copy();
                    inactive=true;
                    RestoreStock();
                    Check(draft.Same(saved),"inactive "+o.Key);
                    inactive=refilter=false;
                    int sounds=NativeUI.sounds;
                    RestoreStock();
                    RestoreStock();
                    Check(!Enabled && Value==o.Stock && refilter && NativeUI.sounds==sounds+1 &&
                          draft.Same(Store.Saved),"one-way reset and filter "+o.Key);
                    CheckFilters(o,false,false);
                    refilter=false;
                    invalidInput=o;
                    Toggle();
                    Check(refilter==(o.BirthGroup!=null) && invalidInput==null && Included(o),"new edit enters pending "+o.Key);
                    Check(draft.Same(saved),"recheck "+o.Key);
                    CheckFilters(o,true,true);
                    int edited=o.BirthGroup==null?1:Array.FindAll(o.BirthGroup,p=>draft.Changed(p)).Length;
                    Check(PendingCount()==edited,"pending includes automatically adjusted siblings "+o.Key);
                    refilter=false;
                    RestoreStock();
                    Check(refilter && !Included(o) && PendingCount()==0,"leave pending when matching save "+o.Key);
                    if(o.Children!=null) {
                        draft.Set(o.Children[0],1);
                        Set(o.Stock,false);
                        Check(Enabled,"child only "+o.Key);
                        CheckFilters(o,true,true);
                        RestoreStock();
                        Check(!Enabled && draft.Same(Store.Saved),"reset bypass "+o.Key);
                    }
                }
                // A return to stock is itself pending when the saved value is custom.
                // Commit all numeric rows together, then exercise the real one-way reset.
                foreach(var item in Option.All) if(!item.IsQuality)
                    draft.Set(item,item.Example==item.Stock?(item.Min==item.Stock?item.Max:item.Min):item.Example);
                Check(PendingCount()==rows,"one pending entry per data row");
                session.Save();
                Check(PendingCount()==0,"all custom data rows saved");
                for(index=0;index<Option.All.Length;index++) {
                    o=Option.All[index];
                    if(o.IsQuality || o.Parent!=null) continue;
                    if(o.BirthGroup!=null && o.BirthGroup[0]!=o) {
                        CheckFilters(o,false,true);
                        continue;
                    }
                    CheckFilters(o,true,false);
                    refilter=false;
                    RestoreStock();
                    Check(refilter==(o.BirthGroup!=null) && Included(o),"unsaved return to stock stays visible "+o.Key);
                    CheckFilters(o,false,true);
                }
                Check(PendingCount()==rows,"all saved overrides now pending removal");
                session.Revert();
                draft=session.Draft;
                Check(PendingCount()==0 && !session.Dirty,"undo all stock clicks");
                foreach(var item in Option.All) if(!item.IsQuality && item.Parent==null)
                    CheckFilters(item,true,false);
                session.Reset(false);
                session.Save();
                Check(PendingCount()==0 && !session.Dirty,"saved resets leave pending view");
                o=Option.ByKey("WheelW");
                index=Array.IndexOf(Option.All,o);
                Editing=true;
                RestoreStock();
                Check(!Editing && !Enabled,"commit then reset");
                Toggle();
                Check(Value==o.Example,"remember pending input");
                session.Save();
                CheckFilters(o,true,false);
                RestoreStock();
                CheckFilters(o,false,true);
                Check(session.Dirty && Store.Read(Store.FilePath).Wheel==o.Example,"draft only");
                session.Revert();
                Check(!session.Dirty && session.Draft.Wheel==o.Example,"cancel stock click");
                draft=session.Draft;
                CheckFilters(o,true,false);
                RestoreStock();
                session.Save();
                CheckFilters(o,false,false);
                Check(Store.Read(Store.FilePath).Wheel==0,"explicit save");
                Console.WriteLine("PASS stock label on {0} data rows, repeat click, inactive DLC, recheck, bypass, filter, commit, cancel and save",rows);
            }
        }
        static void RegisterMenu(MenuFolds view,bool qualityFirst,bool dataFirst,bool search=false,
            bool singleQuality=false,bool singleData=false) {
            view.Begin();
            view.Register("Q:Build",qualityFirst,search,singleQuality);
            view.Register("Q:Copy",qualityFirst,search,singleQuality);
            view.Register("Generator",dataFirst,search,singleData);
            view.Register("Wire",dataFirst,search,singleData);
        }
        static void FoldChoices() {
            foreach(bool singleQuality in new[]{false,true}) foreach(bool singleData in new[]{false,true}) {
                var bulk=new MenuFolds();
                RegisterMenu(bulk,singleQuality,singleData,false,singleQuality,singleData);
                Check(bulk.CanToggleAll==(!singleQuality || !singleData) && !bulk.AnyBulkOpen,
                    "bulk controls ignore opened single groups");
                bulk.ToggleAll();
                Check(bulk.IsOpen("Q:Build") && bulk.IsOpen("Generator") &&
                    bulk.IsOpen("Q:Copy")==!singleQuality && bulk.IsOpen("Wire")==!singleData,
                    "bulk expansion protects single selections");
                RegisterMenu(bulk,false,false,false,singleQuality,singleData);
                Check(bulk.CanToggleAll==bulk.AnyBulkOpen,"collapse action only for multi-open sections");
                bulk.ToggleAll();
                Check(bulk.IsOpen("Q:Build")==singleQuality && bulk.IsOpen("Generator")==singleData &&
                    !bulk.IsOpen("Q:Copy") && !bulk.IsOpen("Wire"),"collapse leaves the single groups alone");
            }
            var one=new MenuFolds();
            one.Begin();
            one.Register("Q:Build",false,false,true);
            Check(!one.CanToggleAll && !one.AnyBulkOpen,"no expand all in single-open category");
            one.ToggleAll();
            Check(!one.IsOpen("Q:Build"),"blocked bulk action cannot expand closed single section");
            foreach(bool qualityFirst in new[]{false,true}) foreach(bool dataFirst in new[]{false,true}) {
                var view=new MenuFolds();
                RegisterMenu(view,qualityFirst,dataFirst);
                Check(view.CanToggleAll && view.AnyBulkOpen==(qualityFirst || dataFirst) &&
                      view.IsOpen("Q:Build")==qualityFirst && view.IsOpen("Generator")==dataFirst &&
                      !view.IsOpen("Q:Copy") && !view.IsOpen("Wire"),"separate first-group defaults");
                view.Toggle("Q:Build",false);
                RegisterMenu(view,qualityFirst,dataFirst);
                Check(view.IsOpen("Q:Build")!=qualityFirst,"repaint retains manual choice");
            }
            var mixed=new MenuFolds { Scroll=120 };
            RegisterMenu(mixed,true,true);
            mixed.Toggle("Q:Copy",true);
            Check(!mixed.IsOpen("Q:Build") && mixed.IsOpen("Q:Copy") && mixed.IsOpen("Generator"),
                "quality accordion leaves data open");
            mixed.Toggle("Wire",false);
            Check(mixed.IsOpen("Generator") && mixed.IsOpen("Wire"),"multiple data groups");
            mixed.Toggle("Q:Build",false);
            Check(mixed.IsOpen("Q:Build") && mixed.IsOpen("Q:Copy"),"multiple quality groups");
            mixed.Forget(false);
            RegisterMenu(mixed,false,false);
            Check(mixed.IsOpen("Q:Build") && mixed.IsOpen("Q:Copy") &&
                  !mixed.IsOpen("Generator") && !mixed.IsOpen("Wire"),"change only data preferences");
            mixed.Toggle("Generator",true);
            mixed.Toggle("Wire",true);
            Check(!mixed.IsOpen("Generator") && mixed.IsOpen("Wire") && mixed.IsOpen("Q:Copy"),
                "data accordion leaves quality open");
            mixed.Begin();
            mixed.Register("Q:Copy",false,false,false);
            mixed.Register("Wire",false,false,false);
            mixed.ToggleAll();
            Check(mixed.IsOpen("Q:Build") && !mixed.IsOpen("Q:Copy") && !mixed.IsOpen("Wire"),
                "collapse only visible groups");
            RegisterMenu(mixed,false,false);
            mixed.ToggleAll();
            RegisterMenu(mixed,false,false);
            Check(!mixed.AnyBulkOpen,"collapse all");
            mixed.ToggleAll();
            RegisterMenu(mixed,false,false);
            Check(mixed.IsOpen("Q:Build") && mixed.IsOpen("Q:Copy") &&
                  mixed.IsOpen("Generator") && mixed.IsOpen("Wire"),"explicit expand all across both sections");
            var search=new MenuFolds();
            RegisterMenu(search,false,false,true);
            Check(search.IsOpen("Q:Build") && search.IsOpen("Generator") &&
                  !search.IsOpen("Q:Copy") && !search.IsOpen("Wire"),"first matches open independently");
            search.Toggle("Q:Build",true);
            RegisterMenu(search,false,false,true);
            Check(!search.IsOpen("Q:Build") && mixed.IsOpen("Q:Build") && search.Scroll==0 && mixed.Scroll==120,
                "search folds and scroll positions are independent");
            Console.WriteLine("PASS independent defaults, single / multiple folds, search, and visible-list expand / collapse");
        }
        static void FirstOpen(string dir) {
            Store.Init(dir);
            var live=Store.Saved.Copy();
            var session=new OptionsSession(live);
            Check(!session.Dirty && !session.NeedsRestartPrompt, "clean open");
            session.Draft.Set("WheelW", 3400);
            session.Draft.Set("TranslationFix", 1);
            Check(session.Dirty && !session.NeedsRestartPrompt, "unsaved edits only");
            session.Revert();
            Check(!session.Dirty && !session.NeedsRestartPrompt && session.Draft.Count==0, "cancel across sections");
            session.Draft.Set("WheelW", 1950);
            session.Reset(false);
            Check(!File.Exists(Store.FilePath) && !session.Dirty && !session.NeedsRestartPrompt,
                "reset on a new profile clears the draft without writing a file");
            Console.WriteLine("PASS clean open, unsaved edits, cancel, no-op reset");
        }
        static void SavedAndPending(string dir) {
            Store.Init(dir);
            var live=Store.Saved.Copy();
            var session=new OptionsSession(live);
            session.Draft.Set("WheelW", 1950);
            session.Draft.Set("TranslationFix", 1);
            session.Draft.Set("BatteryLossJPerCycle", 0);
            session.Save();
            Check(!session.Dirty && session.NeedsRestartPrompt && live.Count==0, "saved, not live");
            var first=Store.Read(Store.FilePath);
            Check(first.Wheel==1950 && first.Loss==0 && first.Get("TranslationFix")==1, "saved values");
            session.Draft.Set("WheelW", 3400);
            session.Draft.Set("TranslationFix", 0);
            session.Draft.Set("BatteryLossJPerCycle", 400);
            Check(session.Dirty && Store.Saved.Same(first), "close with edits leaves the saved snapshot intact");
            session.Revert();
            Check(!session.Dirty && session.Draft.Same(first) && session.NeedsRestartPrompt,
                "cancel or discard restores saved choices and keeps pending restart");
            session.Draft.Set("WheelW", 400);
            Check(session.Dirty && Store.Saved.Wheel==1950 && Store.Read(Store.FilePath).Same(first),
                "editing after revert cannot mutate saved values");
            session.Revert();
            session=new OptionsSession(live);
            Check(!session.Dirty && !session.NeedsRestartPrompt && session.Draft.Same(first),
                "no repeated restart notice after deferral");
            session.Draft.Set("WheelW", 2100);
            session.Save();
            Check(session.NeedsRestartPrompt, "fresh save after deferral");
            session.Reset(false);
            Check(session.Dirty && session.NeedsRestartPrompt && session.Draft.Count==1 &&
                session.Draft.Get("TranslationFix")==1 && Store.Saved.Wheel==2100,
                "data reset leaves pending translation change in the draft");
            session.Reset(true);
            Check(session.Dirty && session.NeedsRestartPrompt && session.Draft.Same(live) &&
                Store.Read(Store.FilePath).Wheel==2100, "unsaved resets preserve the prior restart state");
            session.Save();
            Check(!session.Dirty && !session.NeedsRestartPrompt && Store.Saved.Same(live),
                "saving live settings cancels the pending restart");
            Console.WriteLine("PASS saved slider, zero loss, cross-section rollback, restart and deferral");
        }
        static void ActiveOverrides(string dir) {
            Store.Init(dir);
            var live=new Settings { Wheel=1950, Loss=0 };
            live.Set("TranslationFix", 1);
            Store.Save(live);
            var session=new OptionsSession(live);
            session.Draft.Set("WheelW", 3400);
            session.Save();
            Check(session.NeedsRestartPrompt, "changed active value");
            session.Draft.Set("WheelW", 1950);
            session.Save();
            Check(!session.NeedsRestartPrompt, "second save exactly matches live settings");
            var backup=File.ReadAllText(Store.FilePath+".bak");
            session.Draft.Set("WheelW", 2100);
            session.Reset(false);
            Check(session.Dirty && !session.NeedsRestartPrompt && session.Draft.Count==1 &&
                session.Draft.Get("TranslationFix")==1 && Store.Read(Store.FilePath).Same(live) &&
                File.ReadAllText(Store.FilePath+".bak")==backup, "reset preserves existing backup until save");
            session.Save();
            session.Reset(false);
            Check(!session.Dirty && Store.Read(Store.FilePath+".bak").Same(live) && session.NeedsRestartPrompt,
                "repeat reset retains both backup and restart reminder");
            Console.WriteLine("PASS saving live values, staged reset, preserved backup");
        }
        static void GeneralRestore(string dir) {
            Store.Init(dir);
            var moved=new[]{"EmptyBottles","PodGoals","LocateHijack"};
            var live=new Settings();
            foreach(string key in moved) live.Set(key,1);
            live.Set("GasSensorMaxKg",80);
            live.Set("LiquidSensorMaxKg",10000);
            live.Set("LiquidVentKg",Option.ByKey("LiquidVentKg").Max);
            live.Set("PillAnimation",1);
            live.Set("StationOrders",1);
            live.Set("ParticleInjury",1);
            Store.Save(live);
            var session=new OptionsSession(live);
            foreach(string old in new[]{"生产","概览","复制人"}) {
                session.Reset(true,old);
                foreach(string key in moved) Check(session.Draft.Get(key)==1,old+" leaves "+key+" alone");
                session.Revert();
            }
            session.Reset(true,"通用");
            foreach(string key in moved) Check(session.Draft.Get(key)==0,"general restores "+key);
            Check(session.Draft.Get("GasSensorMaxKg")==80 && session.Draft.Get("LiquidSensorMaxKg")==10000 && session.Draft.Get("LiquidVentKg")!=0,
                "general reset leaves pressure settings alone");
            session.Reset(false,"气液输送");
            Check(session.Draft.Get("GasSensorMaxKg")==80 && session.Draft.Get("LiquidSensorMaxKg")==10000 && session.Draft.Get("LiquidVentKg")==0,
                "plumbing reset only restores vent limits");
            session.Revert();
            session.Reset(false,"信号");
            Check(session.Draft.Get("GasSensorMaxKg")==0 && session.Draft.Get("LiquidSensorMaxKg")==0 && session.Draft.Get("LiquidVentKg")!=0,
                "signal reset only restores sensor limits");
            Check(session.Draft.Get("PillAnimation")==1 && session.Draft.Get("ParticleInjury")==1 &&
                session.Draft.Get("StationOrders")==1 && Store.Read(Store.FilePath).Same(live),
                "general reset keeps unrelated items and saved values");
            session.Revert();
            Check(session.Draft.Same(live),"cancel restores moved options");
            Console.WriteLine("PASS independent general and plumbing category restore");
        }
        static void RestoreCategory(string dir,bool quality) {
            Store.Init(dir);
            var live=new Settings { Wheel=1950, Loss=0 };
            live.Set("ItemWeights",1);
            // Dormant liquid choices belong to Graphics even when its switch is off.
            live.LiquidStyles["CrudeOil"]=1;
            Store.Save(live);
            var session=new OptionsSession(live);
            string category=quality?Categories.Graphics:Categories.Power;
            string original=File.ReadAllText(Store.FilePath);
            var expected=new Settings { Cooling=160 };
            expected.Set("ParticleInjury",1);
            if (quality) {
                expected.Wheel=3400;
                expected.Loss=0;
            } else {
                expected.Set("ItemWeights",1);
                expected.Set("LiquidAppearance",1);
                foreach(var key in new[]{"WallHidesUtilities","PlateHidesUtilities","GlassHidesUtilities"})expected.Set(key,1);
                expected.LiquidStyles["CrudeOil"]=1;
                expected.LiquidStyles["MoltenNiobium"]=1;
            }
            foreach (bool save in new[]{false,true}) {
                session.Draft.Wheel=3400;
                session.Draft.Cooling=160;
                session.Draft.Set("ParticleInjury",1);
                session.Draft.Set("LiquidAppearance",1);
                foreach(var key in new[]{"WallHidesUtilities","PlateHidesUtilities","GlassHidesUtilities"})session.Draft.Set(key,1);
                session.Draft.LiquidStyles["MoltenNiobium"]=1;
                session.Reset(quality,category);
                Check(session.Dirty && !session.NeedsRestartPrompt && session.Draft.Same(expected),
                    "restore only the selected category and retain other drafts: "+category);
                Check(Store.Saved.Same(live) && File.ReadAllText(Store.FilePath)==original &&
                    !File.Exists(Store.FilePath+".bak"), "category restore must not save: "+category);
                if (!save) {
                    session.Revert();
                    Check(!session.Dirty && !session.NeedsRestartPrompt && session.Draft.Same(live) &&
                        File.ReadAllText(Store.FilePath)==original && !File.Exists(Store.FilePath+".bak"),
                        "cancel restores saved values including dormant styles: "+category);
                } else {
                    session.Save();
                    Check(!session.Dirty && session.NeedsRestartPrompt && Store.Saved.Same(expected) &&
                        Store.Read(Store.FilePath).Same(expected) && Store.Read(Store.FilePath+".bak").Same(live),
                        "explicit save commits the restored category and all retained edits: "+category);
                }
            }
            Console.WriteLine("PASS category restore, cancel and explicit save for "+category);
        }
        static void ResetScope(string dir,bool? quality) {
            Store.Init(dir);
            var live=new Settings();
            var expected=new Settings();
            foreach (Option o in Option.All) {
                live.Set(o,o.Example);
                if (quality.HasValue && o.IsQuality!=quality.Value) expected.Set(o,o.Example);
            }
            live.LiquidStyles["CrudeOil"]=1;
            if (quality==false) expected.LiquidStyles["CrudeOil"]=1;
            Store.Save(live);
            var session=new OptionsSession(live);
            string original=File.ReadAllText(Store.FilePath);
            session.Reset(quality);
            Check(session.Dirty && !session.NeedsRestartPrompt && session.Draft.Same(expected) &&
                Store.Saved.Same(live) && File.ReadAllText(Store.FilePath)==original &&
                !File.Exists(Store.FilePath+".bak"), "confirming reset only stages the selected scope");
            session.Revert();
            Check(!session.Dirty && session.Draft.Same(live) && !session.NeedsRestartPrompt,
                "cancel undoes the confirmed reset including liquid choices");
            if (quality==true) expected.Set("WheelW",3400);
            if (quality==false) {
                expected.Set("TranslationFix",0);
                expected.LiquidStyles["MoltenNiobium"]=1;
            }
            foreach (bool cancel in new[]{true,false}) {
                session.Draft.Set("WheelW",3400);
                session.Draft.Set("TranslationFix",0);
                session.Draft.LiquidStyles["MoltenNiobium"]=1;
                session.Reset(quality);
                session.Reset(quality);
                Check(session.Dirty && !session.NeedsRestartPrompt && session.Draft.Same(expected) &&
                    Store.Saved.Same(live) && File.ReadAllText(Store.FilePath)==original &&
                    !File.Exists(Store.FilePath+".bak"), "repeat reset preserves edits outside the selected scope");
                if (cancel) {
                    session.Revert();
                    Check(!session.Dirty && session.Draft.Same(live) && !session.NeedsRestartPrompt,
                        "cancel restores all saved values including unrelated edits");
                }
            }
            session.Save();
            Check(!session.Dirty && session.NeedsRestartPrompt && Store.Saved.Same(expected) &&
                Store.Read(Store.FilePath).Same(expected) && Store.Read(Store.FilePath+".bak").Same(live),
                "only explicit save commits reset and retained drafts");
            Console.WriteLine("PASS staged reset, cancel, save, backup and restart for "+
                (!quality.HasValue?"all settings":quality.Value?"quality":"data"));
        }
        static void DraftOnlyReset(string dir,bool quality) {
            Store.Init(dir);
            var session=new OptionsSession(new Settings());
            var keep=new Settings();
            if (quality) keep.Set("WheelW", 1950);
            else keep.Set("TranslationFix", 1);
            session.Draft.Set("WheelW", 1950);
            session.Draft.Set("TranslationFix", 1);
            session.Reset(quality);
            Check(session.Draft.Same(keep) && session.Dirty && !session.NeedsRestartPrompt &&
                !File.Exists(Store.FilePath), "discard only the target draft, without creating a file");
            session.Reset(quality);
            Check(session.Draft.Same(keep) && !File.Exists(Store.FilePath), "only opposite draft exists");
            session.Reset(!quality);
            Check(!session.Dirty && !session.NeedsRestartPrompt && !File.Exists(Store.FilePath),
                "clearing both drafts leaves an untouched profile");
            Console.WriteLine("PASS draft-only reset with no disk writes for "+(quality?"quality":"data"));
        }
        static void WriteFailure(string dir) {
            Store.Init(dir);
            var live=new Settings { Wheel=1950 };
            live.Set("TranslationFix", 1);
            Store.Save(live);
            var session=new OptionsSession(live);
            string file=Store.FilePath;
            // The existing settings file cannot also be the parent directory of a new file.
            Store.FilePath=Path.Combine(file, "blocked.json");
            try {
                foreach (bool? quality in new bool?[]{false,true,null}) {
                    session.Revert();
                    session.Reset(quality);
                    var original=session.Draft.Copy();
                    bool failed=false;
                    try { session.Save(); } catch (IOException) { failed=true; }
                    Check(failed && session.Dirty && session.Draft.Same(original) && !session.NeedsRestartPrompt &&
                        Store.Saved.Same(live) && Store.Read(file).Same(live), "failed write changed session state");
                }
            } finally { Store.FilePath=file; }
            session.Save();
            Check(session.NeedsRestartPrompt && !session.Dirty && Store.Read(file).Same(new Settings()) &&
                Store.Read(file+".bak").Same(live), "retry after failed write");
            Console.WriteLine("PASS resets need no writable path, failed save retains draft, retry succeeds");
        }
        static void InvalidFile(string dir) {
            Store.Init(dir);
            Directory.CreateDirectory(Path.GetDirectoryName(Store.FilePath));
            File.WriteAllText(Store.FilePath, "{}");
            try { Store.Init(dir); } catch (InvalidDataException) {}
            Check(Store.Invalid, "missing settings version rejected");
            var session=new OptionsSession(Store.Saved.Copy());
            session.Revert();
            Check(Store.Invalid && File.ReadAllText(Store.FilePath)=="{}", "cancel leaves invalid file untouched");
            foreach (bool? quality in new bool?[]{false,true,null}) {
                bool rejected=false;
                try { session.Reset(quality); } catch (InvalidDataException) { rejected=true; }
                Check(rejected && Store.Invalid && !session.Dirty && !session.NeedsRestartPrompt &&
                    File.ReadAllText(Store.FilePath)=="{}" && !File.Exists(Store.FilePath+".bak"),
                    "reset must reject unreadable settings without overwriting either section");
            }
            session.Save();
            Check(!Store.Invalid && Store.Read(Store.FilePath).Count==0 &&
                File.ReadAllText(Store.FilePath+".bak")=="{}" && !session.NeedsRestartPrompt,
                "explicit save repairs defaults without a spurious restart");
            Console.WriteLine("PASS invalid file resists all reset scopes and repairs on explicit save");
        }
        static void LiquidChoices(string dir) {
            Store.Init(dir);
            var live=Store.Saved.Copy();
            var session=new OptionsSession(live);
            session.Draft.Set("LiquidAppearance",1);
            session.Draft.LiquidStyles["MoltenNiobium"]=1;
            session.Draft.LiquidStyles["CrudeOil"]=1;
            session.Draft.Set("ItemWeights",1);
            session.Draft.Wheel=1950;
            session.Save();
            var saved=Store.Read(Store.FilePath);
            Check(saved.Count==3 && saved.LiquidStyles.Count==2 && saved.Same(session.Draft) &&
                live.LiquidStyles.Count==0 && session.NeedsRestartPrompt,"settings use independent element tags");
            session.Draft.LiquidStyles.Remove("CrudeOil");
            Check(session.Dirty && Store.Saved.LiquidStyles.Count==2,"single removal changes only draft");
            session.Revert();
            Check(!session.Dirty && session.Draft.LiquidStyles["CrudeOil"]==1,"revert restores U58");
            session.Draft.LiquidStyles.Remove("MoltenNiobium");
            session.Reset(false);
            Check(session.Dirty && session.Draft.Wheel==0 && Store.Saved.LiquidStyles["MoltenNiobium"]==1 &&
                !session.Draft.LiquidStyles.ContainsKey("MoltenNiobium"),"data reset preserves saved and pending styles");
            session.Draft.Set("LiquidAppearance",0);
            session.Save();
            Store.Init(dir);
            Check(Store.Saved.Count==1 && Store.Saved.Get("ItemWeights")==1 &&
                Store.Saved.LiquidStyles.Count==1,"disabled liquid profile survives reopening");
            session.Reset(true);
            Check(session.Dirty && session.Draft.LiquidStyles.Count==0 &&
                Store.Read(Store.FilePath).LiquidStyles.Count==1,"quality reset leaves dormant preferences on disk");
            session.Save();
            Check(!session.Dirty && Store.Read(Store.FilePath).LiquidStyles.Count==0 && Store.Saved.Count==0,
                "saving the quality reset removes dormant preferences");
            File.WriteAllText(Store.FilePath,@"{""Version"":1,""LiquidAppearance"":true,""LiquidStyles"":{""CrudeOil"":2,""MoltenNiobium"":1}}");
            Store.Init(dir);
            Check(Store.Saved.LiquidStyles.Count==1 && Store.Saved.LiquidStyles["MoltenNiobium"]==1,"obsolete explicit new maps to follow latest");
            Store.Save(Store.Saved);
            Check(!File.ReadAllText(Store.FilePath).Contains("CrudeOil"),"legacy choice not written back");
            Console.WriteLine("PASS style copy, save, reread, cancel, off and independent resets");
        }
        static void RulePresets(string dir) {
            Store.Init(dir);
            Directory.CreateDirectory(Path.GetDirectoryName(Store.FilePath));
            File.WriteAllText(Store.FilePath,"{\"Version\":1,\"MethaneGeneratorFuelRateG\":45,\"ElectrolyzerPowerW\":60}");
            Store.Init(dir);
            var session=new OptionsSession(Store.Saved.Copy());
            var draft=session.Draft;
            Check(draft.Count==2 && draft.Get("MethaneGeneratorFuelRateG")==45 &&
                draft.Get("MethaneGeneratorLinkOutputs")==0,"legacy custom fuel must not opt into byproduct linking");
            foreach(int percent in new[]{50,100,150,200,300,400}) {
                Check(Option.SetElectrolysis(draft,percent),"electrolyzer preset "+percent);
                Check(draft.GetOrStock(Option.ByKey("ElectrolyzerInWaterG"))==10*percent &&
                    draft.GetOrStock(Option.ByKey("ElectrolyzerOutOxygenG"))==888*percent/100 &&
                    draft.GetOrStock(Option.ByKey("ElectrolyzerOutHydrogenG"))==112*percent/100 &&
                    draft.Get("ElectrolyzerPowerW")==60,"only three mass rates change "+percent);
            }
            draft.Set("ElectrolyzerOutOxygenG",1300);
            var before=draft.Copy();
            Check(!Option.SetElectrolysis(draft,500) && !Option.SetElectrolysis(draft,101) &&
                before.Same(draft),"out of range or fractional preset cannot partially modify a draft");
            var pair=Option.CargoPair("LiquidCargoBayCluster");
            Check(Option.SetProportional(draft,pair,200) && draft.Get("LiquidCargoBaySmallKg")==18000 &&
                draft.Get("LiquidCargoBayClusterKg")==54000 && draft.Count==before.Count+2,"both liquid bays only");
            Check(Store.Read(Store.FilePath).Count==2 && session.Dirty,"presets edit only the draft");
            session.Revert();
            Check(!session.Dirty && session.Draft.Same(Store.Saved),"revert restores prior independent settings");
            Console.WriteLine("PASS legacy fuel, linked hints, atomic electrolysis and cargo presets with undo");
        }
        public static void Run(string root) {
            FoldChoices();
            new TestRow().CheckRuleHints();
            RulePresets(Path.Combine(root,"presets"));
            new TestRow().FilterAndUndo(Path.Combine(root,"menu-filter"));
            new TestRow().Run(Path.Combine(root,"stock-click"));
            LiquidChoices(Path.Combine(root,"liquid"));
            FirstOpen(Path.Combine(root, "fresh"));
            GeneralRestore(Path.Combine(root,"general"));
            SavedAndPending(Path.Combine(root, "pending"));
            ActiveOverrides(Path.Combine(root, "active"));
            foreach(bool quality in new[]{false,true}) {
                RestoreCategory(Path.Combine(root, "category-"+quality),quality);
                ResetScope(Path.Combine(root, "section-"+quality),quality);
                DraftOnlyReset(Path.Combine(root, "draft-"+quality),quality);
            }
            ResetScope(Path.Combine(root,"all"),null);
            WriteFailure(Path.Combine(root, "failure"));
            InvalidFile(Path.Combine(root, "invalid"));
        }
    }
}
'@

$window = [IO.File]::ReadAllText("$root\src\OptionsWindow.cs")
if (!$window.Contains('stock.raycastTarget=true;') -or !$window.Contains('reset.onClick.AddListener(RestoreStock);')) {
    throw 'Stock label click is disconnected'
}
if ($window.Contains('还原 · ') -or !$window.Contains('MenuGlyphs.Icon(stock.transform,"RestoreStock"') -or
    !$window.Contains('ShowRestore(enabled);')) {
    throw 'Modified rows should show a restore arrow on the original value'
}
$start = $window.IndexOf('int Value { get { return o.BirthTag==null?')
$click = $window.IndexOf('void RestoreStock()', $start)
$handlers = $window.Substring($start,$window.IndexOf('void ChooseGas()', $start)-$start) +
    $window.Substring($click,$window.IndexOf('internal void Commit()', $click)-$click)
$checks = $checks.Replace('// ROW HANDLERS',$handlers)

# Use the window's real filter and pending-count rules, including parent/child
# rows, paired station switches and retained liquid styles. No Unity views.
$menu = [IO.File]::ReadAllText("$root\src\MenuNavigation.cs")
$state = $menu.IndexOf('int filter;')
$adjusted = $menu.IndexOf('bool Adjusted(Option o)')
$clear = $window.IndexOf('void ClearInvalid(Option option)')
$menuHandlers = $menu.Substring($state,$menu.IndexOf('bool InResults', $state)-$state) +
    $menu.Substring($adjusted,$menu.IndexOf('void UpdateCounts()', $adjusted)-$adjusted) +
    $window.Substring($clear,$window.IndexOf('void Info(', $clear)-$clear)
$checks = $checks.Replace('// MENU HANDLERS',$menuHandlers)

$run = Join-Path $root ('work\interaction-' + [Guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($run)
$context = [Runtime.Loader.AssemblyLoadContext]::new('InteractionTests', $true)
try {
    $source = Join-Path $run 'Checks.cs'
    $dll = Join-Path $run 'InteractionTests.dll'
    [IO.File]::WriteAllText($source, $checks)
    & $compiler /nologo /noconfig /nostdlib /target:library /define:LIQUID_LAB /langversion:5 /codepage:65001 /utf8output /optimize+ @refs "/out:$dll" "$root\src\Settings.cs" "$root\src\RanchCatalog.cs" "$root\src\OptionsSession.cs" "$root\src\MenuFolds.cs" $source
    if ($LASTEXITCODE) { throw 'Interaction test compilation failed' }
    [void]$context.LoadFromAssemblyPath("$managed\Newtonsoft.Json.dll")
    $stream = [IO.File]::OpenRead($dll)
    try { $suite = $context.LoadFromStream($stream).GetType('OxygenOptional.InteractionTests', $true) }
    finally { $stream.Dispose() }
    $suite.GetMethod('Run').Invoke($null, @($run.ToString()))
} finally {
    $context.Unload()
    $resolved = (Resolve-Path -LiteralPath $run).Path
    if ($resolved -eq $run -and (Split-Path -Parent $resolved) -eq "$root\work" -and
        (Split-Path -Leaf $resolved) -match '^interaction-[a-f0-9]{32}$') {
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}
