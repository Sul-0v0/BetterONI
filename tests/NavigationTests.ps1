$ErrorActionPreference='Stop'
$source = & "$PSScriptRoot\..\work\CatalogSource.ps1" -Namespace NavigationTests
Add-Type -TypeDefinition ($source + @'
namespace NavigationTests {
    public static class NavChecks {
        static void Check(bool ok,string message) {
            if(!ok) throw new Exception(message);
        }
        static void CheckStrip(CategoryNavigation nav,int strip,int selected) {
            int count=nav.Groups.Count;
            Check(nav.StripCount==(count+4)/5 && nav.StripIndex==strip,"strip index/count");
            Check(nav.FirstTab==strip*5 && nav.TabCount==Math.Min(5,count),"fixed slots");
            Check(nav.VisibleTabCount==Math.Min(5,count-strip*5),"visible slots");
            Check(nav.HasPrevious==(strip>0) && nav.HasNext==(strip+1<nav.StripCount),"overflow controls");
            float stride=OptionLayout.TabStride(nav);
            float right=OptionLayout.TabLeft+stride*nav.VisibleTabCount-OptionLayout.TabGap;
            Check(stride-OptionLayout.TabGap>=108 && Math.Abs(right-(count>5?588:728))<.01,
                "category tabs must fill the row up to the fixed pager");
            Check(nav.Selected==selected && selected>=nav.FirstTab &&
                selected<nav.FirstTab+nav.VisibleTabCount,"remembered visible tab");
        }
        static void CatalogOrder() {
            string[] tabs={"电力","温控","储存","复制人","制氧","气液输送","固体运输","信号","种植","生产","间歇泉","畜牧","航天"};
            string[][] keys={
                new[]{"WheelW","WireKW","BatteryKJ","BatteryLossJPerCycle","BasicWireKW","ConductiveWireKW","InsulatedWireKW","HeavyWireKW","SmallBatteryKJ","SmallBatteryLossJPerCycle","JumboBatteryKJ","JumboBatteryLossJPerCycle","SmartBatteryKJ","SmartBatteryLossJPerCycle","CoalGeneratorW","WoodBurnerW","HydrogenGeneratorW","GasGeneratorW","PetroleumGeneratorW","PowerTransformerSmallHeatW","PowerTransformerHeatW","PowerControlStationSeconds","GeneratorFuelRateG","GeneratorHeatRateW","WoodGasGeneratorFuelRateG","WoodGasGeneratorHeatRateW","HydrogenGeneratorFuelRateG","HydrogenGeneratorHeatRateW","MethaneGeneratorFuelRateG","MethaneGeneratorHeatRateW","PetroleumGeneratorFuelRateG","PetroleumGeneratorHeatRateW","PowerTransformerSmallOutputW","PowerTransformerOutputW","GeneratorLinkOutputs","GeneratorCarbonDioxideG","WoodGasGeneratorLinkOutputs","WoodGasGeneratorCarbonDioxideG","MethaneGeneratorLinkOutputs","MethaneGeneratorCarbonDioxideG","MethaneGeneratorDirtyWaterG","PetroleumGeneratorLinkOutputs","PetroleumGeneratorCarbonDioxideG","PetroleumGeneratorDirtyWaterG"},
                new[]{"CoolingKDTU","LiquidConditionerDeltaC","LiquidConditionerPowerW","AirConditionerDeltaC","AirConditionerPowerW","MassiveHeatSinkHydrogenG"},
                new[]{"ReservoirKg","MiningPercent","GasReservoirKg","StorageLockerKg","StorageLockerSmartKg","RefrigeratorKg","RationBoxKg","CreatureFeederKg","RefrigeratorPowerW","RefrigeratorSaverW","AutoMinerUranium"},
                new[]{"JoyPercent","KeepJournals","CarryKg","TubeLaunchKJ","TubeChargeKJ","DreamGasType","DreamGasRateG","DreamJournalsPerCycle","NoDreamGas"},
                new[]{"DiffuserOutputG","MineralDeoxidizerMinTempC","MineralDeoxidizerPressureG","MineralDeoxidizerPowerW","DiffuserHeatW","ElectrolyzerMinTempC","ElectrolyzerPressureG","ElectrolyzerPowerW","RustDeoxidizerPressureG","RustDeoxidizerPowerW","MineralDeoxidizerInAlgaeG","ElectrolyzerInWaterG","ElectrolyzerOutOxygenG","ElectrolyzerOutHydrogenG","ElectrolyzerHeatRateW","RustDeoxidizerInRustG","RustDeoxidizerInSaltG","RustDeoxidizerOutOxygenG","RustDeoxidizerOutChlorineGasG","RustDeoxidizerOutIronOreG","RustDeoxidizerHeatRateW","OxyliteRefineryPowerW","OxyliteRefineryHeatRateW","OxyliteRefineryInOxygenG","OxyliteRefineryInGoldG","OxyliteRefineryOutOxyRockG","AirFilterThroughputPercent","AirFilterMediumKg","AirFilterOxygenKg","AirFilterClayKg","AirFilterPowerW","AirFilterHeatRateW"},
                new[]{"GasPumpRateG","GasPumpPowerW","GasMiniPumpRateG","GasMiniPumpPowerW","LiquidPumpRateG","LiquidPumpPowerW","LiquidMiniPumpRateG","LiquidMiniPumpPowerW","GasVentKg","HighVentKg","LiquidVentKg","GasFilterPowerW","LiquidFilterPowerW","WaterPurifierPowerW","WaterPurifierHeatRateW","WaterPurifierInFilterG","WaterPurifierInDirtyWaterG","WaterPurifierOutWaterG","WaterPurifierOutToxicSandG","DesalinatorPowerW","DesalinatorHeatRateW","DesalinatorSaltWaterPercent","DesalinatorBrinePercent","DesalinatorMurkyBrinePercent"},
                new[]{"SolidConduitInboxKg","SolidConduitOutboxKg","SolidConduitInboxPowerW","SweeperRange","SolidTransferArmPowerW","SolidFilterPowerW","OutboxLocalLimit","OutboxLastPacket"},
                new[]{"GasSensorMaxKg","LiquidSensorMaxKg","LogicGateFilterMaxSeconds","LogicGateBufferMaxSeconds"},
                new[]{"BasicSingleHarvestPlantCycles","BasicSingleHarvestPlantYield","PrickleFlowerCycles","PrickleFlowerYield","MushroomPlantCycles","MushroomPlantYield","ColdWheatCycles","ColdWheatYield","SpiceVineCycles","SpiceVineYield","BasicFabricPlantCycles","BasicFabricPlantYield","SwampLilyCycles","SwampLilyYield","SeaLettuceCycles","SeaLettuceYield","BeanPlantCycles","BeanPlantYield","SaltPlantCycles","SaltPlantYield","SwampHarvestPlantCycles","SwampHarvestPlantYield","FarmStationSeconds","FertilizerMakerPowerW","FertilizerMakerHeatRateW","FertilizerMakerInDirtyWaterG","FertilizerMakerInDirtG","FertilizerMakerInPhosphoriteG","FertilizerMakerOutFertilizerG","BasicSingleHarvestPlantSupplyDirt","BasicSingleHarvestPlantKeepCropCost","PrickleFlowerSupplyWater","PrickleFlowerKeepCropCost","MushroomPlantSupplySlimeMold","MushroomPlantKeepCropCost","ColdWheatSupplyWater","ColdWheatSupplyDirt","ColdWheatKeepCropCost","SpiceVineSupplyDirtyWater","SpiceVineSupplyPhosphorite","SpiceVineKeepCropCost","BasicFabricPlantSupplyDirtyWater","BasicFabricPlantKeepCropCost","SeaLettuceSupplySaltWater","SeaLettuceKeepCropCost","BeanPlantSupplyEthanol","BeanPlantSupplyDirt","BeanPlantKeepCropCost","SaltPlantSupplySand","SaltPlantKeepCropCost","SwampHarvestPlantSupplyDirtyWater","SwampHarvestPlantKeepCropCost"},
                new[]{"OilRefineryPowerW","OilRefineryHeatRateW","OilRefineryInCrudeOilG","OilRefineryOutPetroleumG","OilRefineryOutMethaneG","PolymerizerPowerW","PolymerizerHeatRateW","PolymerizerOutPolypropyleneG","MetalRefineryPowerW","MetalRefineryHeatRateW","GlassForgePowerW","GlassForgeHeatRateW","RockCrusherPowerW","RockCrusherHeatRateW","SupermaterialRefineryPowerW","SupermaterialRefineryHeatRateW","KilnHeatRateW","MicrobeMusherPowerW","MicrobeMusherHeatRateW","CookingStationPowerW","CookingStationHeatRateW","GourmetCookingStationPowerW","GourmetCookingStationHeatRateW","GourmetCookingStationInMethaneG","GourmetCookingStationOutCarbonDioxideG","MetalRefineryRecipeTimePercent","GlassForgeRecipeTimePercent","RockCrusherRecipeTimePercent","KilnRecipeTimePercent","SupermaterialRefineryRecipeTimePercent","PolymerizerFeedKg","PolymerizerSteamKg","PolymerizerCO2Kg"},
                new[]{"GeyserKg_steam","GeyserKg_hot_steam","GeyserKg_hot_hydrogen","GeyserKg_methane","GeyserKg_hot_co2","GeyserKg_chlorine_gas","GeyserKg_chlorine_gas_cool","GeyserKg_hot_po2","GeyserKg_slimy_po2","GeyserKg_hot_water","GeyserKg_salt_water","GeyserKg_filthy_water","GeyserKg_slush_water","GeyserKg_slush_salt_water","GeyserKg_murky_brine","GeyserKg_liquid_sulfur","GeyserKg_liquid_co2","GeyserKg_oil_drip","GeyserKg_big_volcano","GeyserKg_small_volcano","GeyserKg_molten_gold","GeyserKg_molten_iron","GeyserKg_molten_copper","GeyserKg_molten_aluminum","GeyserKg_molten_tungsten","GeyserKg_molten_niobium","GeyserKg_molten_cobalt"},
                Array.ConvertAll(Array.FindAll(Option.All,o=>o.Key=="HatchMineralKg" || o.Key=="HatchCoalPercent" ||
                    o.Key.StartsWith("RanchFood_") || o.Key.StartsWith("RanchYield_") || o.Key.StartsWith("RanchBirth_")),o=>o.Key),
                new[]{"SolidCargoBaySmallKg","CargoBayClusterKg","LiquidCargoBaySmallKg","LiquidCargoBayClusterKg","GasCargoBaySmallKg","GasCargoBayClusterKg"}
            };
            for(int pass=0;pass<2;pass++) {
                if(pass==1) Array.Reverse(Option.All);
                try {
                    var nav=CategoryNavigation.ForSection(false);
                    var quality=CategoryNavigation.ForSection(true);
                    Check(nav.Groups.Count==tabs.Length && nav.StripCount==3 && nav.VisibleTabCount==5,
                        "expected thirteen data categories");
                    CheckStrip(nav,0,0);
                    CheckStrip(quality,0,0);
                    var seen=new HashSet<int>();
                    for(int i=0;i<nav.Groups.Count;i++) {
                        nav.Select(i);
                        CheckStrip(nav,i/5,i);
                        var group=nav.Active;
                        Check(group.Name==tabs[i],"wrong tab at "+i);
                        var expected=new HashSet<string>(keys[i]);
                        int previous=-1;
                        foreach(int id in group.Items) {
                            Check(!Option.All[id].IsQuality && seen.Add(id),"duplicate or misplaced row "+id);
                            Check(id>previous && expected.Remove(Option.All[id].Key),"unexpected or reordered "+Option.All[id].Key+" in "+group.Name);
                            previous=id;
                        }
                        Check(expected.Count==0,"missing "+String.Join(",",expected)+" in "+group.Name);
                        group.Scroll=(i+1)/10f;
                    }
                    Check(nav.VisibleTabCount==3 && nav.Active.Name=="航天","last real tab");
                    nav.ShiftStrip(-1); CheckStrip(nav,1,9);
                    Check(nav.Active.Name=="生产","production selection retained");
                    Func<int,string> card=id=>Option.All[id].GroupId;
                    var crops=nav.Groups.Find(g=>g.Name=="种植").Items.FindAll(i=>Option.All[i].Key.EndsWith("Cycles") || Option.All[i].Key.EndsWith("Yield"));
                    var ordered=OptionLayout.Order(crops,card);
                    for(int start=0;start<ordered.Count;start+=2)
                        Check(OptionLayout.BuildingCount(ordered,start,card)==2,"each crop must share one heading");
                    Check(OptionLayout.OrderedHeight(ordered,id=>false,card)==11*256+10*10,"crop scrolling height");
                    nav.ShiftStrip(-1); CheckStrip(nav,0,4);
                    Check(nav.Active.Name=="制氧" && nav.Active.Scroll==.5f,"first strip lost original selection");
                    nav.ShiftStrip(1); CheckStrip(nav,1,9);
                    Check(nav.Active.Scroll==1f && quality.Active.Scroll==1f,"production scroll lost or leaked into quality");
                    Check(quality.Active.Name=="通用" &&
                        String.Join(",",quality.Groups.ConvertAll(g=>g.Name))=="通用,画面,生产,耕牧,复制人,概览,航天",
                        "quality opens on General in a stable order");
                    var trimmed=CategoryNavigation.ForSection(true,o=>o.Category!="通用" && o.Category!="生产");
                    Check(trimmed.Active.Name=="画面" && trimmed.Groups.Count==5,"empty quality tabs are skipped");
                    var general=quality.Active;
                    var generalKeys=new HashSet<string>{"FacadeDefaults","LockMaterials","BuildPinyin",
                        "CopyRebuild","CopyFacade","FallingSand","DigBothLayers","BulkHideIcons","NaturalTile","NaturalWall","NaturalTileKg","NaturalWallKg",
                        "EmptyBottles","PodGoals","LocateHijack","BuildFavorites","RememberToolFilters",
                        "DragKeepVisible","DragRoomArea","DragFontPercent","DragTextContrast","DragTextRGB","DragTintRGB",
                        "DragEdgePan","DragEdgeRange","DragEdgeSpeed"};
                    foreach(int id in general.Items)
                        Check(generalKeys.Remove(Option.All[id].Key),"unexpected general feature");
                    Check(generalKeys.Count==0,"missing general feature");
                    foreach(var group in quality.Groups) {
                        foreach(int id in group.Items)
                            Check(Option.All[id].IsQuality && seen.Add(id),"misplaced feature "+id);
                        if(group.Name=="耕牧") {
                            var expected=new HashSet<string>{"MutantSeedHarvest","MutantSeedChancePercent","MutantSeedAgriculture","ExuberantNaturalColor","ExuberantEffect","NaturalSeeds","AutoCompost","CritterSpecies"};
                            foreach(int id in group.Items)
                                Check(expected.Remove(Option.All[id].Key),"unexpected seed feature");
                            Check(expected.Count==0 && OptionLayout.ContentHeight(group.Items,id=>Option.All[id].IsToggle,card)==794,
                                "quality seed controls must stay together outside the crop tab");
                        }
                    }
                    Check(seen.Count==Option.All.Length,"unreachable catalog entry");
                } finally { if(pass==1) Array.Reverse(Option.All); }
            }
            var extended=new CategoryNavigation(new[]{"新甲","电力",null,"新乙","新甲","温控"},
                Categories.DataOrder);
            Check(extended.Groups.Count==4 && extended.Groups[0].Name=="电力" &&
                extended.Groups[1].Name=="温控" && extended.Groups[2].Name=="新甲" &&
                extended.Groups[3].Name=="新乙" && String.Join(",",extended.Groups[2].Items)=="0,4",
                "hide empty tabs and append new ones in first-use order");
            var sixth=new CategoryNavigation(new[]{"自动化","航天","温控","电力","复制人","储存"},Categories.DataOrder);
            sixth.ShiftStrip(1);
            Check(sixth.VisibleTabCount==1 && sixth.Active.Name=="自动化" && sixth.Active.Items[0]==0,
                "sixth category must not displace the five existing tabs");
            Console.WriteLine("PASS full 5+5+3 gameplay tabs, original and reversed catalog, paired sensors and crops, hidden empty tabs and a synthetic sixth category");
        }
        static void TwelveCategories() {
            var names=new List<string>();
            for(int item=0;item<8;item++)
                for(int i=1;i<=12;i++) names.Add("category"+i);
            var nav=new CategoryNavigation(names);
            CheckStrip(nav,0,0);
            nav.Select(2); nav.Active.Scroll=.375f;
            nav.ShiftStrip(1); CheckStrip(nav,1,5);
            nav.Select(7); nav.Active.Scroll=0f;
            nav.ShiftStrip(1); CheckStrip(nav,2,10);
            Check(nav.VisibleTabCount==2 && nav.Groups[nav.FirstTab].Name=="category11"
                && nav.Groups[nav.FirstTab+1].Name=="category12","last strip borrows earlier tabs");
            nav.Select(11); nav.Active.Scroll=.821f;
            nav.ShiftStrip(1); CheckStrip(nav,2,11);
            nav.ShiftStrip(-1); CheckStrip(nav,1,7);
            Check(nav.Active.Scroll==0f,"middle strip lost its bottom position");
            nav.ShiftStrip(-1); CheckStrip(nav,0,2);
            Check(nav.Active.Scroll==.375f,"first strip lost its scroll position");
            nav.GoToStrip(2); CheckStrip(nav,2,11);
            Check(nav.Active.Scroll==.821f,"last strip lost its scroll position");
            nav.Select(5); CheckStrip(nav,1,5);
            Check(nav.Active.Scroll==1f,"different category inherited scroll");
            nav.Active.Scroll=.234f;
            nav.GoToStrip(0); nav.GoToStrip(1); CheckStrip(nav,1,5);
            Check(nav.Active.Scroll==.234f,"new selection lost its scroll position");
            nav.Select(7); Check(nav.Active.Scroll==0f,"category lost its own scroll position");
            nav.GoToStrip(-1); nav.GoToStrip(3); nav.Select(-1); nav.Select(12);
            nav.ShiftStrip(0); CheckStrip(nav,1,7);

            // Jump across an unvisited middle strip, then approach it from the right.
            nav=new CategoryNavigation(names);
            nav.Select(11); CheckStrip(nav,2,11);
            Check(nav.Active.Scroll==1f,"new navigation should start at the top");
            nav.ShiftStrip(-1); CheckStrip(nav,1,5);
            nav.ShiftStrip(-1); CheckStrip(nav,0,0);
            nav.ShiftStrip(-1); CheckStrip(nav,0,0);
            nav.GoToStrip(2); CheckStrip(nav,2,11);
        }
        static void IndependentSections() {
            // Both sections contain a category with the same name. Keep the full catalog
            // numbering even across interleaved rows, including a gap at either end.
            var dataNames=new List<string>();
            var qualityNames=new List<string>();
            for(int row=0;row<4;row++) {
                for(int group=0;group<7;group++) {
                    dataNames.Add(group==1?"共享名称":"数据"+group);
                    qualityNames.Add(null);
                    if(group<6){
                        dataNames.Add(null);
                        qualityNames.Add(group==1?"共享名称":"生活"+group);
                    }
                }
            }
            var data=new CategoryNavigation(dataNames);
            var quality=new CategoryNavigation(qualityNames);
            Check(data.Groups.Count==7 && quality.Groups.Count==6,"hidden groups leaked into another section");
            for(int i=0;i<7;i++) {
                var group=data.Groups[i];
                Check(group.Name==dataNames[2*i] && group.Items.Count==4,"data group order or size");
                for(int j=0;j<4;j++) Check(group.Items[j]==13*j+2*i,"renumbered data setting");
                if(i==6) continue;
                group=quality.Groups[i];
                Check(group.Name==qualityNames[2*i+1] && group.Items.Count==4,"quality group order or size");
                for(int j=0;j<4;j++) Check(group.Items[j]==13*j+2*i+1,"renumbered quality setting");
            }
            data.Select(1); data.Active.Scroll=.25f;
            quality.Select(1);
            Check(quality.Active.Scroll==1f,"same category name inherited scroll from other section");
            quality.Active.Scroll=.75f;
            data.ShiftStrip(1); CheckStrip(data,1,5);
            CheckStrip(quality,0,1);
            data.Select(6); data.Active.Scroll=0;
            quality.ShiftStrip(1); CheckStrip(quality,1,5);
            Check(data.VisibleTabCount==2 && quality.VisibleTabCount==1,"incorrect partial strip per section");
            data.ShiftStrip(-1); CheckStrip(data,0,1);
            CheckStrip(quality,1,5);
            quality.ShiftStrip(-1); CheckStrip(quality,0,1);
            Check(data.Active.Scroll==.25f && quality.Active.Scroll==.75f,"same-name scroll positions not independent");
            data.GoToStrip(1); CheckStrip(data,1,6);
            Check(data.Active.Scroll==0 && quality.Selected==1,"returning to data lost state");
        }
        static void Layout() {
            Check(OptionLayout.DataHeight==154 && OptionLayout.FeatureHeight==71 &&
                OptionLayout.ListHeight==482,"row and viewport sizes");
            Check(OptionLayout.SearchHeight==32 && OptionLayout.SearchGap==12 &&
                OptionLayout.FooterHeight==63,"search and footer sizes");
            Check(OptionLayout.Height(false)==OptionLayout.BuildingHeight(1) && OptionLayout.Gap(false)==10,"data row metrics");
            Check(OptionLayout.Height(true)==71 && OptionLayout.Gap(true)==8,"feature row metrics");

            var rows=new List<int>();
            Check(OptionLayout.ContentHeight(rows,id=>true)==0,"empty results should have no trailing gap");
            // Search returns catalog IDs, which need not match the displayed row indices.
            Func<int,bool> compact=id=>id==9 || id==14;
            Check(OptionLayout.ContentHeight(new[]{9,11,14},compact)==314,"mixed results ending in a feature");
            Check(OptionLayout.ContentHeight(new[]{3,9,11},compact)==397,"mixed results ending in data");
            int features=0;
            for(int n=1;n<=40;n++) {
                int key=100+5*n;
                rows.Add(key);
                int dataHeight=OptionLayout.ContentHeight(rows,id=>false);
                int featureHeight=OptionLayout.ContentHeight(rows,id=>true);
                Check(dataHeight==164*n-10 && featureHeight==79*n-8,"uniform row layout at "+n);
                Check((dataHeight<=OptionLayout.ListHeight)==(n<=3),"data scroll threshold at "+n);
                Check((featureHeight<=OptionLayout.ListHeight)==(n<=6),"feature scroll threshold at "+n);
                if(key%3==0) features++;
                int expected=(n-features)*164+features*79-(key%3==0?8:10);
                Check(OptionLayout.ContentHeight(rows,id=>id%3==0)==expected,"mixed layout at "+n);
            }
            Check(OptionLayout.CategoryTop-OptionLayout.HeaderBottom==20 && OptionLayout.FirstRow==140 &&
                OptionLayout.PagerX+OptionLayout.PagerWidth==728 && OptionLayout.ArrowWidth>=36,
                "header spacing and category pager");
            Check(OptionLayout.WindowHeight(OptionLayout.FirstRow)==741,"same height with or without pager");
        }
        static void BuildingLayout() {
            Func<int,string> group=id=>id==4 || id==5 ? "BatteryModule" :
                id==0 || id==10 ? "ManualGenerator" : id==9 ? null : "Data"+id;
            Func<int,bool> compact=id=>id==9;
            var storage=new[]{3,4,5};
            Check(OptionLayout.BuildingCount(storage,0,group)==1 &&
                OptionLayout.BuildingCount(storage,1,group)==2,"one reservoir heading and one battery heading");
            Check(OptionLayout.ContentHeight(new[]{0,1,2},compact,group)==OptionLayout.ListHeight,
                "three one-parameter cards exactly fill the viewport");
            Check(OptionLayout.ContentHeight(new[]{0,1,2,3},compact,group)==646,
                "four one-parameter cards scroll");
            Check(OptionLayout.BuildingHeight(2)==256 &&
                OptionLayout.ContentHeight(new[]{4,5},compact,group)==256,"two battery controls with one heading");
            foreach(int match in new[]{3,4,5,0,10}) {
                var one=new[]{match};
                Check(OptionLayout.BuildingCount(one,0,group)==1 && OptionLayout.BuildingHeight(1)==154 &&
                    OptionLayout.ContentHeight(one,compact,group)==154,"single filtered building row "+match+" retains heading");
            }
            int height=OptionLayout.ContentHeight(storage,compact,group);
            Check(height==420 && height<=OptionLayout.ListHeight,"reservoir and battery group fit together");
            Check(OptionLayout.ContentHeight(new[]{3,4,5,9},compact,group)==501,"scroll threshold after battery group");
            Check(OptionLayout.ContentHeight(new[]{9,4,5},compact,group)==335,"compact row before group");
            Check(OptionLayout.ContentHeight(new[]{5,4,9},compact,group)==337,"reversed grouped rows before compact row");
            Check(OptionLayout.ContentHeight(new[]{4,3,5},compact,group)==420,"nonadjacent battery rows share a heading");
            Check(OptionLayout.ContentHeight(new[]{0,1,10},compact,group)==420,"new generator parameter joins the original");
            // Order follows first occurrence in the current results, not numeric catalog ID.
            int[] source={9,10,5,1,0,2,4};
            int[] expected={9,10,0,5,4,1,2};
            IList<int> ordered=OptionLayout.Order(source,group);
            Check(ordered.Count==source.Length,"ordering lost a row");
            for(int i=0;i<expected.Length;i++) Check(ordered[i]==expected[i],"wrong grouped result at "+i);
            Check(OptionLayout.BuildingCount(ordered,1,group)==2 && OptionLayout.BuildingCount(ordered,3,group)==2 &&
                OptionLayout.BuildingCount(ordered,5,group)==1 && OptionLayout.BuildingCount(ordered,0,group)==0,
                "independent multi-parameter cards, single-parameter cards and a feature");
            int mixed=71+8+256+10+256+10+154+10+154;
            Check(OptionLayout.ContentHeight(source,compact,group)==mixed &&
                OptionLayout.OrderedHeight(ordered,compact,group)==mixed &&
                OptionLayout.ContentHeight(ordered,compact,group)==mixed,"raw and ordered results must have identical height");
            Check(String.Join(",",source)=="9,10,5,1,0,2,4","ordering or measuring changed source indices");
        }
        static void DreamLayout() {
            var category=CategoryNavigation.ForSection(false).Groups.Find(g=>g.Name==Categories.Duplicants);
            Func<int,string> group=i=>Option.All[i].GroupId;
            Func<int,bool> compact=i=>false;
            const string tank="MegaBrainTank";
            var inputs=category.Items.FindAll(i=>group(i)==tank);
            var rows=OptionLayout.DisplayRows(inputs);
            Check(inputs.Count==5 && rows.Count==2 && Option.All[rows[0]].Key=="DreamJournalsPerCycle" &&
                Option.All[rows[1]].Key=="DreamGasRateG","dream journal editor precedes gas editor");
            var all=OptionLayout.Order(OptionLayout.DisplayRows(category.Items),group);
            int first=all.IndexOf(rows[0]);
            Check(all.Count==category.Items.Count-3 && first>=0 && OptionLayout.BuildingCount(all,first,group)==2 &&
                all[first+1]==rows[1],"dream editors must share one heading");
            int full=OptionLayout.OrderedHeight(rows,compact,group);
            Check(full==352 && full<=OptionLayout.ListHeight && OptionLayout.RowHeight(tank)==150,
                "dream card fits expanded");
            var folds=new CardFolds(rows,group,full);
            Check(OptionLayout.OrderedHeight(rows,compact,group,folds)==OptionLayout.BuildingHeader,
                "collapsed dream card only reserves its header");
            folds.Toggle(tank);
            Check(OptionLayout.OrderedHeight(rows,compact,group,folds)==full,"reopened dream card");
            foreach(int id in inputs) {
                var one=OptionLayout.DisplayRows(new[]{id});
                var option=Option.All[id];
                Check(one.Count==1 && Option.All[one[0]]==(option.Parent??option) &&
                    OptionLayout.OrderedHeight(one,compact,group)==202,"single dream search row "+option.Key);
            }
            Console.WriteLine("PASS dream card, five saved fields, two editors, expanded, filtered and folded heights");
        }
        static void FoldingLayout() {
            var nav=CategoryNavigation.ForSection(false);
            Func<int,string> group=i=>Option.All[i].GroupId;
            Func<int,bool> compact=i=>false;
            foreach(var category in nav.Groups) {
                var items=OptionLayout.Order(OptionLayout.DisplayRows(category.Items),group);
                int full=OptionLayout.OrderedHeight(items,compact,group);
                int cards=0;
                for(int i=0;i<items.Count;i+=OptionLayout.BuildingCount(items,i,group)) {
                    Check(group(items[i])!=null,"missing card id");
                    cards++;
                }
                var folds=category.Folds=new CardFolds(items,group,full);
                int headers=cards*OptionLayout.BuildingHeader+(cards-1)*OptionLayout.Gap(false);
                int first=OptionLayout.BuildingCount(items,0,group);
                int initial=headers;
                Check(folds.Multiple==(cards>1) && folds.AllClosed &&
                    OptionLayout.OrderedHeight(items,compact,group,folds)==initial,"initial fold layout "+category.Name);
                folds.ToggleAll();
                Check(!folds.AllClosed,"toggle opens all");
                folds.ToggleAll();
                Check(folds.AllClosed && OptionLayout.OrderedHeight(items,compact,group,folds)==headers,
                    "no space reserved for hidden rows "+category.Name);
                folds.Toggle(group(items[0]));
                Check(!folds.AllClosed && OptionLayout.OrderedHeight(items,compact,group,folds)==headers+first*OptionLayout.RowHeight(group(items[0])),
                    "all parameters open together "+category.Name);
                Check(OptionLayout.OrderedHeight(items,compact,group)==full,"search ignores category folds");
                folds.ToggleAll();
                folds.ToggleAll();
                Check(OptionLayout.OrderedHeight(items,compact,group,folds)==full,"show all "+category.Name);
            }
            nav.Active.Folds.ToggleAll();
            nav.ShiftStrip(1);
            Check(!nav.Active.Folds.AllClosed,"independent second page");
            nav.ShiftStrip(-1);
            Check(nav.Active.Folds.AllClosed,"return to collapsed first page");
        }
        public static string Run() {
            CatalogOrder();
            TwelveCategories();
            IndependentSections();
            Layout();
            BuildingLayout();
            DreamLayout();
            FoldingLayout();
            Check(CategoryNavigation.RowsPerPage==3,"three rows per viewport");
            for(int n=1;n<=40;n++) {
                var names=new List<string>();
                // Interleave rows from different groups. Some have just one item.
                for(int j=0;j<17;j++) for(int i=0;i<n;i++)
                    if(j<=(i*5)%17) names.Add("category"+i);
                var nav=new CategoryNavigation(names);
                Check(nav.Groups.Count==n && nav.TabCount==Math.Min(n,5),"group count");
                CheckStrip(nav,0,0);
                var ids=new HashSet<int>();
                var categories=new HashSet<int>();
                do {
                    int start=nav.FirstTab;
                    int end=start+nav.VisibleTabCount;
                    for(int i=start;i<end;i++){
                        Check(categories.Add(i),"duplicated category across strips");
                        nav.Select(i); var g=nav.Active;
                        CheckStrip(nav,i/5,i);
                        Check(g.Name=="category"+i && nav.FirstTab==start,"unstable tab");
                        Check(g.Scroll==1f,"new group did not start at the top");
                        Check(g.Items.Count==1+(i*5)%17,"missing rows in category");
                        int previous=-1;
                        foreach(int id in g.Items) {
                            Check(names[id]==g.Name,"wrong category");
                            Check(ids.Add(id),"duplicated row");
                            Check(id>previous,"catalog order changed");
                            previous=id;
                        }
                        g.Scroll=i/(float)n;
                    }
                    if(!nav.HasNext)break;
                    nav.ShiftStrip(1);
                    CheckStrip(nav,start/5+1,start+5);
                } while(true);
                Check(categories.Count==n && ids.Count==names.Count,"missing category or row");
                nav.ShiftStrip(1);
                CheckStrip(nav,nav.StripCount-1,n-1);
                while(nav.HasPrevious) {
                    int prev=nav.FirstTab;
                    nav.ShiftStrip(-1);
                    CheckStrip(nav,prev/5-1,prev-1);
                }
                for(int strip=0;strip<nav.StripCount;strip++) {
                    nav.GoToStrip(strip);
                    CheckStrip(nav,strip,Math.Min(n,(strip+1)*5)-1);
                }
                for(int i=n-1;i>=0;i--) {
                    nav.Select(i);
                    CheckStrip(nav,i/5,i);
                    Check(nav.Active.Scroll==i/(float)n,"lost independent scroll on return");
                }
            }
            return "PASS 1-40 categories, 1-17 items, fixed strips 5+5+2, interleaved sections, original indices, independent tabs and scroll positions, 0-40 data/feature/mixed rows, nonadjacent groups 256/154, storage 420, full page 482, scroll thresholds, card folding across categories, search and page memory";
        }
    }
}
'@)
[NavigationTests.NavChecks]::Run()
