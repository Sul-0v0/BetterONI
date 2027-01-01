#requires -Version 7.0
$ErrorActionPreference = 'Stop'
# Compile the actual option catalog and matching logic in memory. No game or settings file is loaded.
$sources = @("$PSScriptRoot\..\src\Settings.cs", "$PSScriptRoot\..\src\RanchCatalog.cs", "$PSScriptRoot\..\src\OptionSearch.cs", "$PSScriptRoot\..\src\Navigation.cs")
$refs = @([Newtonsoft.Json.Linq.JObject].Assembly.Location, 'System.Collections', 'System.Runtime.Serialization.Primitives', 'System.Linq.Expressions')
# The fixture needs the same internal constructors as the real catalog. Keep these
# synthetic settings out of Option.All, including during the search assertions.
$fixture = @'
namespace OxygenOptional {
    public static class BuildingSearchChecks {
        static void Check(bool ok,string reason) {
            if(!ok) throw new Exception(reason);
        }
        static void Match(Option[] items,string query,params int[] expected) {
            var hits=OptionSearch.FindIn(items,query);
            Check(String.Join(",",hits)==String.Join(",",expected),
                "Building search "+query+" returned indices ["+String.Join(",",hits)+"]");
        }
        static void MatchRows(string query,params string[] expected) {
            var rows=OptionLayout.DisplayRows(OptionSearch.Find(query));
            var keys=rows.ConvertAll(i=>Option.All[i].Key);
            Check(String.Join(",",keys)==String.Join(",",expected),
                "Displayed rows for "+query+" were ["+String.Join(",",keys)+"]");
        }
        public static void Run() {
            MatchRows("梦境合成仪","DreamJournalsPerCycle","DreamGasRateG");
            MatchRows("Dream Journal","DreamJournalsPerCycle","DreamGasRateG");
            foreach(string term in new[]{"保留日志","日志消耗","KeepJournals"})
                MatchRows(term,"DreamJournalsPerCycle");
            MatchRows("气体消耗","DreamGasRateG","RanchFood_PuftAlpha");
            var pip=Option.ByKey("RanchBirth_Squirrel_SquirrelEgg");
            var available=new List<int>{Array.IndexOf(Option.All,pip),Array.IndexOf(Option.All,pip.BirthGroup[1])};
            Check(OptionLayout.DisplayRows(available).Count==2,"no hidden DLC eggs in normal view");
            Check(OptionLayout.DisplayRows(available,true).Count==3,"expand one matching group before DLC filter");
            foreach(string term in new[]{"输入气体","不消耗气体","DreamGasType","NoDreamGas"})
                MatchRows(term,"DreamGasRateG");
            const string title="人力发电机", category=Categories.Power;
            var generator=new Building("ManualGenerator",title,category);
            var other=new Building("OtherGenerator",title,category);
            var cooler=new Building("MassiveHeatSink","反熵中和器",Categories.Temperature);
            // Separate objects with matching IDs must share a header. A matching
            // translated title alone must never join two different buildings.
            var items=Option.Catalog(
                new Option("WheelW",generator,"发电功率","",400,4000,400,800,50,"W"),
                new Option("TestCooling",cooler,"制冷量","",80,500,80,160,10,"kDTU/s"),
                new Option("TestOther",other,"运转噪声","",1,10,1,2,1,"dB"),
                new Option("TestRun",new Building("ManualGenerator",title,category),
                    "运行时间","",1,100,1,10,1,"s"));
            Check(items.Length==4 && items[0].Key=="WheelW" && items[1].Key=="TestCooling" &&
                items[2].Key=="TestOther" && items[3].Key=="TestRun","source indices must remain unchanged");
            Check(items[0].BuildingId=="ManualGenerator" && items[3].BuildingId==items[0].BuildingId &&
                items[0].GroupId=="ManualGenerator" && items[3].GroupId==items[0].GroupId &&
                items[0].BuildingTitle==title && items[3].BuildingTitle==title,"same ID did not form a group");
            Check(items[0].Parameter=="发电功率" && items[3].Parameter=="运行时间" &&
                items[0].Name==items[0].Parameter && items[3].Name==items[3].Parameter,"missing parameter labels");
            Check(items[1].GroupId=="MassiveHeatSink" && items[2].GroupId=="OtherGenerator" &&
                items[1].BuildingTitle=="反熵中和器" && items[1].Name=="制冷量" &&
                items[2].BuildingTitle==title && items[2].Name=="运转噪声",
                "single-parameter cards need a separate heading and parameter label");
            Match(items,title,0,2,3);
            Match(items,"人力发电机 发电功率",0);
            Match(items,"人力发电机运行时间",3);
            Match(items,"运行时间",3);
            Match(items,"运转噪声",2);
            Match(items,"制冷量",1);
            Match(items,"发电功率 运行时间");
            Match(items,"人力发电机 制冷量");
            // Bind's fallback and the offline settings search use the same terms.
            // Exercise it without a running game or the optional local PO.
            var wire=OptionSearch.BuildingWords("WireRubber","绝缘导线",null);
            Check(wire.Matches("绝缘线") && wire.Matches("xixian") && wire.Matches("细线") &&
                  wire.Matches("Insulated Conductive Wire") && !wire.Matches("粗线"),"insulated wire aliases");
            var glass=OptionSearch.BuildingWords("GlassTile","窗户砖",null);
            Check(glass.Matches("玻璃砖") && glass.Matches("bo li zhuan") && glass.Matches("window tile"),"window tile alias");
            var smart=OptionSearch.BuildingWords("BatterySmart","智能蓄电池",null);
            foreach(var q in new[]{"智能蓄电池","zndc","znxdc","zhinengdc","zhinengdianci","smart battery"})
                Check(smart.Matches(q),"battery query "+q);
            var mod=OptionSearch.BuildingWords("OtherGenerator","新发电机","New Generator");
            Check(mod.Matches("new generator"),"uncatalogued live English name");
            bool conflict=false;
            try {
                Option.Catalog(items[0],new Option("BadHeat",new Building("ManualGenerator",title,Categories.Temperature),
                    "产热量","",1,10,1,2,1,"kDTU/s"));
            } catch(InvalidOperationException) { conflict=true; }
            Check(conflict,"one building cannot be split across categories");
            Check(items[3].BuildingTitle==title,"filtering down to one parameter lost the group header");
            var renamed=Option.Catalog(
                new Option("TestWheelA",generator,"功率","",1,100,1,10,1,"W"),
                new Option("TestWheelB",new Building("ManualGenerator","人力跑轮",category),
                    "运行时间","",1,100,1,10,1,"s"));
            Check(renamed[0].GroupId=="ManualGenerator" && renamed[1].GroupId==renamed[0].GroupId,
                "a different display name must not split one building ID");
            for(int i=0;i<Option.All.Length;i++) {
                var o=Option.All[i];
                Check(OptionSearch.Find(o.Key.ToLowerInvariant()).Contains(i),"key not searchable: "+o.Key);
                Check(OptionSearch.Find(o.BuildingTitle+o.Name).Contains(i),"title and parameter not searchable: "+o.Key);
                if(o.BuildingId!=null)
                    Check(OptionSearch.Find(o.BuildingId).Contains(i),"prefab not searchable: "+o.Key);
                if(o.IsQuality && o.IsToggle) Check(o.GroupId==null,"quality switch became a data card");
                else Check(!String.IsNullOrEmpty(o.GroupId) && !String.IsNullOrEmpty(o.BuildingTitle) &&
                    !String.IsNullOrEmpty(o.Name) && o.BuildingTitle!=o.Name,"missing title or parameter on "+o.Key);
            }
            Check(Option.ByKey("WheelW").GroupId=="ManualGenerator" && Option.ByKey("WheelW").BuildingTitle==title &&
                Option.ByKey("WheelW").Name=="发电功率" && Option.ByKey("MiningPercent").GroupId=="MiningPercent" &&
                Option.ByKey("JoyPercent").GroupId=="JoyPercent","building and non-building card identities");
        }
    }
}
'@
# Add-Type accepts a single in-memory translation unit. Put top-level using
# declarations before the namespaces from both source files.
$lines = Get-Content -LiteralPath $sources -Encoding UTF8
$imports = @($lines -cmatch '^using ' | Sort-Object -Unique)
$source = ($imports + ($lines -cnotmatch '^using ') + $fixture) -join [Environment]::NewLine
$types = Add-Type -TypeDefinition $source -ReferencedAssemblies $refs -CompilerOptions '/nowarn:1701','/langversion:5' -PassThru
[OxygenOptional.BuildingSearchChecks]::Run()
$flags = [Reflection.BindingFlags]'NonPublic, Static'
$option = $types | Where-Object FullName -eq 'OxygenOptional.Option'
$search = $types | Where-Object FullName -eq 'OxygenOptional.OptionSearch'
$catalog = $option.GetField('All', $flags).GetValue($null)
$key = $option.GetField('Key', [Reflection.BindingFlags]'NonPublic, Instance')
$find = $search.GetMethod('Find', $flags)

function Assert-SearchResults($query, [string[]]$expected = @()) {
    $arguments = [object[]]::new(1)
    $arguments[0] = $query
    $indices = $find.Invoke($null, $arguments)
    $last = -1
    $actual = foreach ($index in $indices) {
        if ($index -le $last -or $index -ge $catalog.Length) { throw "Duplicate, unordered or invalid index $index for '$query'" }
        $last = $index
        $key.GetValue($catalog[$index])
    }
    if (($actual -join ',') -cne ($expected -join ',')) {
        throw "Search '$query' expected [$($expected -join ',')] but returned [$($actual -join ',')]"
    }
}

$all = foreach ($item in $catalog) { $key.GetValue($item) }
$isQuality = $option.GetField('IsQuality', [Reflection.BindingFlags]'NonPublic, Instance')
$category = $option.GetField('Category', [Reflection.BindingFlags]'NonPublic, Instance')
$dataKeys = foreach ($item in $catalog) { if (!$isQuality.GetValue($item)) { $key.GetValue($item) } }
$qualityKeys = foreach ($item in $catalog) { if ($isQuality.GetValue($item)) { $key.GetValue($item) } }
$batteries = 'BatteryKJ','BatteryLossJPerCycle','SmallBatteryKJ','SmallBatteryLossJPerCycle',
    'JumboBatteryKJ','JumboBatteryLossJPerCycle','SmartBatteryKJ','SmartBatteryLossJPerCycle'
$energy = 'BatteryKJ','SmallBatteryKJ','JumboBatteryKJ','SmartBatteryKJ'
$loss = 'BatteryLossJPerCycle','SmallBatteryLossJPerCycle','JumboBatteryLossJPerCycle','SmartBatteryLossJPerCycle'
$watts = 'LiquidConditionerPowerW','AirConditionerPowerW','RefrigeratorPowerW','RefrigeratorSaverW',
    'MineralDeoxidizerPowerW','ElectrolyzerPowerW','RustDeoxidizerPowerW','GasPumpPowerW','GasMiniPumpPowerW',
    'LiquidPumpPowerW','LiquidMiniPumpPowerW','GasFilterPowerW','LiquidFilterPowerW',
    'SolidConduitInboxPowerW','SolidTransferArmPowerW','SolidFilterPowerW'
$plants = 'BasicSingleHarvestPlant','PrickleFlower','MushroomPlant','ColdWheat','SpiceVine',
    'BasicFabricPlant','SwampLily','SeaLettuce','BeanPlant','SaltPlant','SwampHarvestPlant'
Assert-SearchResults $null $all
Assert-SearchResults '' $all
Assert-SearchResults " 	`n　" $all
Assert-SearchResults '电池' ($batteries+'BuildPinyin')
Assert-SearchResults '蓄电池' ($batteries[2..7]+'BuildPinyin')
Assert-SearchResults '小电池' SmallBatteryKJ,SmallBatteryLossJPerCycle
Assert-SearchResults '大电池' JumboBatteryKJ,JumboBatteryLossJPerCycle
Assert-SearchResults '智能电池' SmartBatteryKJ,SmartBatteryLossJPerCycle
Assert-SearchResults '智能电池 自放电' SmartBatteryLossJPerCycle
Assert-SearchResults '大电池 储能' JumboBatteryKJ
Assert-SearchResults '电力 电池 储电量' BatteryKJ,SmallBatteryKJ,JumboBatteryKJ,SmartBatteryKJ
Assert-SearchResults '电力 电池舱' BatteryKJ,BatteryLossJPerCycle
Assert-SearchResults '电池舱' BatteryKJ,BatteryLossJPerCycle
Assert-SearchResults '火箭电池舱' BatteryKJ,BatteryLossJPerCycle
Assert-SearchResults '火箭电池舱 容量' BatteryKJ
Assert-SearchResults '火箭电池舱 自放电' BatteryLossJPerCycle
Assert-SearchResults '火箭电池舱储电容量' BatteryKJ
Assert-SearchResults '火箭电池舱自放电' BatteryLossJPerCycle
Assert-SearchResults '电池舱自放电' BatteryLossJPerCycle
Assert-SearchResults '自放电' $loss
Assert-SearchResults '损耗' $loss
Assert-SearchResults '储电容量' $energy
Assert-SearchResults '储能' $energy
$cargo='SolidCargoBaySmallKg','CargoBayClusterKg','LiquidCargoBaySmallKg','LiquidCargoBayClusterKg','GasCargoBaySmallKg','GasCargoBayClusterKg'
Assert-SearchResults '容量' (@('ReservoirKg') + $energy + @('GasReservoirKg','StorageLockerKg','StorageLockerSmartKg',
    'RefrigeratorKg','RationBoxKg','CreatureFeederKg','SolidConduitInboxKg','SolidConduitOutboxKg') + $cargo)
Assert-SearchResults '电池 储电量' $energy
Assert-SearchResults '电池 容量 自放电'
Assert-SearchResults '火箭电池舱 储液库'
Assert-SearchResults '电池  电池' ($batteries+'BuildPinyin')
Assert-SearchResults "  电池　自放电	" $loss
Assert-SearchResults '电池 容量' $energy
Assert-SearchResults '电池 挖掘'
Assert-SearchResults '没有这样的设置'
Assert-SearchResults '.*'
foreach ($tab in '电力','温控','储存','复制人','航天','制氧','气液输送','固体运输','信号','种植','畜牧','生产','间歇泉','画面','通用','概览','耕牧') {
    $hits=$find.Invoke($null,[object[]]@($tab))
    for($i=0;$i -lt $catalog.Length;$i++){ if($category.GetValue($catalog[$i]) -eq $tab -and $i -notin $hits){ throw "Missing category hit $tab at $i" } }
}
Assert-SearchResults '电力 制冷'
Assert-SearchResults '复制人 日志' KeepJournals,DreamGasType,DreamGasRateG,DreamJournalsPerCycle,NoDreamGas
Assert-SearchResults '资源 挖掘' MiningPercent
Assert-SearchResults '航天 自放电'
Assert-SearchResults '制冷 降温' CoolingKDTU
Assert-SearchResults 'kDtU/S' CoolingKDTU,PowerTransformerSmallHeatW,PowerTransformerHeatW,DiffuserHeatW,GeneratorHeatRateW,WoodGasGeneratorHeatRateW,HydrogenGeneratorHeatRateW,MethaneGeneratorHeatRateW,PetroleumGeneratorHeatRateW,ElectrolyzerHeatRateW,RustDeoxidizerHeatRateW,OxyliteRefineryHeatRateW,WaterPurifierHeatRateW,DesalinatorHeatRateW,FertilizerMakerHeatRateW,OilRefineryHeatRateW,PolymerizerHeatRateW,MetalRefineryHeatRateW,GlassForgeHeatRateW,RockCrusherHeatRateW,SupermaterialRefineryHeatRateW,KilnHeatRateW,MicrobeMusherHeatRateW,CookingStationHeatRateW,GourmetCookingStationHeatRateW,AirFilterHeatRateW
Assert-SearchResults 'mj' $energy
Assert-SearchResults 'BaTtErYLoSSjpERCyClE' $loss
Assert-SearchResults '跑轮' WheelW
Assert-SearchResults '人力发电机' WheelW
Assert-SearchResults '发电功率' WheelW,CoalGeneratorW,WoodBurnerW,HydrogenGeneratorW,GasGeneratorW,PetroleumGeneratorW,GeneratorFuelRateG,WoodGasGeneratorFuelRateG,HydrogenGeneratorFuelRateG,MethaneGeneratorFuelRateG,PetroleumGeneratorFuelRateG,GeneratorLinkOutputs,WoodGasGeneratorLinkOutputs,MethaneGeneratorLinkOutputs,PetroleumGeneratorLinkOutputs
Assert-SearchResults '储液容量' ReservoirKg
Assert-SearchResults '储液库 储液容量' ReservoirKg
Assert-SearchResults '储液库储液容量' ReservoirKg
Assert-SearchResults '挖掘掉落 掉落比例' MiningPercent
Assert-SearchResults '喜悦反应 触发概率' JoyPercent
Assert-SearchResults '保留日志' KeepJournals,DreamJournalsPerCycle
Assert-SearchResults '不消耗气体' NoDreamGas
Assert-SearchResults '输入气体' DreamGasType
Assert-SearchResults '仓鼠轮 KW' WheelW
Assert-SearchResults '冰萝卜' CoolingKDTU,MassiveHeatSinkHydrogenG
Assert-SearchResults '电线' WireKW,BasicWireKW,ConductiveWireKW,InsulatedWireKW,HeavyWireKW,WallHidesUtilities,PlateHidesUtilities,GlassHidesUtilities,WireLocator,PowerTransformerSmallOutputW,PowerTransformerOutputW
Assert-SearchResults '数值更改 电线' WireKW,BasicWireKW,ConductiveWireKW,InsulatedWireKW,HeavyWireKW,PowerTransformerSmallOutputW,PowerTransformerOutputW
Assert-SearchResults '电线桥' BasicWireKW,WireLocator
Assert-SearchResults '概览 额定功率' WireLocator
Assert-SearchResults '箱子' StorageLockerKg,StorageLockerSmartKg
Assert-SearchResults '功耗' LiquidConditionerPowerW,AirConditionerPowerW,RefrigeratorPowerW,RefrigeratorSaverW,MineralDeoxidizerPowerW,ElectrolyzerPowerW,RustDeoxidizerPowerW,GasPumpPowerW,GasMiniPumpPowerW,LiquidPumpPowerW,LiquidMiniPumpPowerW,GasFilterPowerW,LiquidFilterPowerW,SolidConduitInboxPowerW,SolidTransferArmPowerW,SolidFilterPowerW,OxyliteRefineryPowerW,WaterPurifierPowerW,DesalinatorPowerW,FertilizerMakerPowerW,OilRefineryPowerW,PolymerizerPowerW,MetalRefineryPowerW,GlassForgePowerW,RockCrusherPowerW,SupermaterialRefineryPowerW,MicrobeMusherPowerW,CookingStationPowerW,GourmetCookingStationPowerW,AirFilterPowerW
Assert-SearchResults '冰箱' RefrigeratorKg,RefrigeratorPowerW,RefrigeratorSaverW
Assert-SearchResults '冰箱 功耗' RefrigeratorPowerW,RefrigeratorSaverW
Assert-SearchResults '冰箱 省电功耗' RefrigeratorSaverW
Assert-SearchResults '制氧 功耗' MineralDeoxidizerPowerW,ElectrolyzerPowerW,RustDeoxidizerPowerW,OxyliteRefineryPowerW,AirFilterPowerW
Assert-SearchResults '藻类制氧机' DiffuserOutputG,MineralDeoxidizerMinTempC,MineralDeoxidizerPressureG,MineralDeoxidizerPowerW,DiffuserHeatW,MineralDeoxidizerInAlgaeG
Assert-SearchResults '制氧 超压阈值' MineralDeoxidizerPressureG,ElectrolyzerPressureG,RustDeoxidizerPressureG
Assert-SearchResults '气液输送 超压阈值' GasVentKg,HighVentKg,LiquidVentKg
Assert-SearchResults '永不超压' GasVentKg,HighVentKg,LiquidVentKg
Assert-SearchResults '排液口 永不超压' LiquidVentKg
# Keep all 27 pressure settings explicit so a missing, duplicated or misgrouped
# geyser cannot pass just because the expected list also came from the catalog.
$gasSprings = 'steam','hot_steam','hot_hydrogen','methane','hot_co2','chlorine_gas','chlorine_gas_cool','hot_po2','slimy_po2' |
    ForEach-Object { 'GeyserKg_' + $_ }
$liquidSprings = 'hot_water','salt_water','filthy_water','slush_water','slush_salt_water','murky_brine','liquid_sulfur','liquid_co2','oil_drip' |
    ForEach-Object { 'GeyserKg_' + $_ }
$volcanoes = 'big_volcano','small_volcano','molten_gold','molten_iron','molten_copper','molten_aluminum','molten_tungsten','molten_niobium','molten_cobalt' |
    ForEach-Object { 'GeyserKg_' + $_ }
$springs = $gasSprings + $liquidSprings + $volcanoes
$pressure = @('MineralDeoxidizerPressureG','ElectrolyzerPressureG','RustDeoxidizerPressureG','GasVentKg','HighVentKg','LiquidVentKg') + $springs
Assert-SearchResults '超压' $pressure
Assert-SearchResults '超压阈值' $pressure
Assert-SearchResults '生活质量 超压'
Assert-SearchResults '间歇泉 超压' $springs
Assert-SearchResults '停喷' $springs
Assert-SearchResults '停喷气压' $gasSprings
Assert-SearchResults '停喷压力' $springs
Assert-SearchResults '间歇泉 shutoff pressure' $springs
Assert-SearchResults '喷发压力' $springs
Assert-SearchResults '基础停喷阈值' $springs
Assert-SearchResults '气体喷孔低温蒸汽喷孔' GeyserKg_steam
Assert-SearchResults '液体泉与裂缝盐水泉' GeyserKg_salt_water
Assert-SearchResults '火山与金属火山金火山' GeyserKg_molten_gold
Assert-SearchResults '喷口' $gasSprings
Assert-SearchResults '液体泉与裂缝' $liquidSprings
Assert-SearchResults '火山' $volcanoes
Assert-SearchResults '间歇泉 低温蒸汽喷孔' GeyserKg_steam
Assert-SearchResults '间歇泉 低温' GeyserKg_steam,GeyserKg_chlorine_gas_cool,GeyserKg_slush_water,GeyserKg_slush_salt_water
Assert-SearchResults '间歇泉 永不超压'
Assert-SearchResults '水泵' LiquidPumpRateG,LiquidPumpPowerW,LiquidMiniPumpRateG,LiquidMiniPumpPowerW
Assert-SearchResults '小型水泵 速率' LiquidMiniPumpRateG
Assert-SearchResults '扫地机' SweeperRange,SolidTransferArmPowerW
Assert-SearchResults '机械臂 取半径' SweeperRange
Assert-SearchResults '固体运输 功耗' SolidConduitInboxPowerW,SolidTransferArmPowerW,SolidFilterPowerW
Assert-SearchResults '运载管道入口' TubeLaunchKJ,TubeChargeKJ
Assert-SearchResults '运载管道概览'
Assert-SearchResults '管道流向' RailDirection
foreach($query in '修复轨道货物穿墙显示','概览 轨道堵塞','读档 静止 货物','重载存档 透墙','普通视图 运输概览','Fix Conveyor Cargo Visibility','Rail Cargo Reload','Shipping Overlay Blocked Walls'){
    Assert-SearchResults $query RailCargoVisibility
}
Assert-SearchResults '搬运上限' CarryKg
$cropCosts = 'BasicSingleHarvestPlantSupplyDirt','BasicSingleHarvestPlantKeepCropCost','PrickleFlowerSupplyWater','PrickleFlowerKeepCropCost',
    'MushroomPlantSupplySlimeMold','MushroomPlantKeepCropCost','ColdWheatSupplyWater','ColdWheatSupplyDirt','ColdWheatKeepCropCost',
    'SpiceVineSupplyDirtyWater','SpiceVineSupplyPhosphorite','SpiceVineKeepCropCost','BasicFabricPlantSupplyDirtyWater',
    'BasicFabricPlantKeepCropCost','SeaLettuceSupplySaltWater','SeaLettuceKeepCropCost','BeanPlantSupplyEthanol','BeanPlantSupplyDirt',
    'BeanPlantKeepCropCost','SaltPlantSupplySand','SaltPlantKeepCropCost','SwampHarvestPlantSupplyDirtyWater','SwampHarvestPlantKeepCropCost'
Assert-SearchResults '种植 生长时间' (@($plants | ForEach-Object { $_ + 'Cycles' }) + $cropCosts)
Assert-SearchResults '种植 收获数量' ($plants | ForEach-Object { $_ + 'Yield' })
Assert-SearchResults '小麦' ColdWheatCycles,ColdWheatYield,ColdWheatSupplyWater,ColdWheatSupplyDirt,ColdWheatKeepCropCost
Assert-SearchResults '蘑菇' MushroomPlantCycles,MushroomPlantYield,MushroomPlantSupplySlimeMold,MushroomPlantKeepCropCost
Assert-SearchResults '蘑菇 周期' MushroomPlantCycles,MushroomPlantSupplySlimeMold,MushroomPlantKeepCropCost
Assert-SearchResults '沼浆果冻' SwampHarvestPlantYield
Assert-SearchResults '种植 生长时间 收获数量'
Assert-SearchResults '水库' ReservoirKg
Assert-SearchResults '士气' JoyPercent
Assert-SearchResults '采矿' MiningPercent,AutoMinerUranium
Assert-SearchResults '自然方块 默认掉落' MiningPercent
Assert-SearchResults '无损开采' MiningPercent
Assert-SearchResults '梦境日志' KeepJournals,DreamGasType,DreamGasRateG,DreamJournalsPerCycle,NoDreamGas
Assert-SearchResults '生活质量' $qualityKeys
$buildKeys='FacadeDefaults','LockMaterials','BuildPinyin','CopyRebuild','CopyFacade','NaturalTile','NaturalTileKg','NaturalWall','NaturalWallKg','FallingSand'
$dragKeys='DragKeepVisible','DragRoomArea','DragFontPercent','DragTextContrast','DragTextRGB','DragTintRGB','DragEdgePan','DragEdgeRange','DragEdgeSpeed'
$generalKeys=$buildKeys+@('DigBothLayers','BulkHideIcons','PodGoals','EmptyBottles','LocateHijack')+$dragKeys+@('BuildFavorites','RememberToolFilters')
Assert-SearchResults '生活质量 通用' $generalKeys
Assert-SearchResults '扩展像素屏配色'
Assert-SearchResults 'PixelPalette'
foreach($query in '框选辅助','kuangxuanfuzhu','框选尺寸','kuangxuanchicun','Smart Drag Tool','智能拖动') {
    Assert-SearchResults $query $dragKeys
}
Assert-SearchResults '框选辅助 贴边' DragEdgePan,DragEdgeRange,DragEdgeSpeed
Assert-SearchResults '框选尺寸 贴边自动移镜' DragEdgePan
Assert-SearchResults '框选尺寸 触发范围' DragEdgeRange
Assert-SearchResults '框选尺寸 移镜速度' DragEdgeSpeed
foreach($query in '可用房间面积','房间可用面积','房间面积','fangjianmianji','可用格数','框选 房间','Room Area') {
    Assert-SearchResults $query DragRoomArea
}
Assert-SearchResults '框选 字号' DragFontPercent
Assert-SearchResults 'chicunzihao' DragFontPercent
Assert-SearchResults '选框颜色' DragTintRGB
Assert-SearchResults '通用 RGB' DragTextRGB,DragTintRGB
Assert-SearchResults '通用 字色' DragTextRGB
Assert-SearchResults '锁定文字颜色' DragTextContrast
Assert-SearchResults '通用 白字' DragTextContrast
Assert-SearchResults '跨屏' DragKeepVisible
Assert-SearchResults '生活质量 建造' ($buildKeys+@('BulkHideIcons','BuildFavorites'))
Assert-SearchResults '建造偏好' FacadeDefaults,LockMaterials,BuildFavorites
foreach($query in '收藏','收藏栏','常用建筑','通用 收藏') {
    Assert-SearchResults $query BuildFavorites
}
foreach($query in '工具筛选','通用 工具筛选','挖掘 拆除','筛选偏好','工具筛选 拆除') {
    Assert-SearchResults $query RememberToolFilters
}
Assert-SearchResults '概览 筛选器出口' FilterOutlets
Assert-SearchResults '筛选器' GasFilterPowerW,LiquidFilterPowerW,SolidFilterPowerW,FilterOutlets
Assert-SearchResults '概览 白框' HighGasOverlay
Assert-SearchResults '概览 斜纹' HighGasOverlay
Assert-SearchResults '概览 淡红虚线' HighGasOverlay
Assert-SearchResults '概览 绿色虚线' HighGasOverlay
Assert-SearchResults '去除小动物饥饿提醒' CritterHunger
Assert-SearchResults '关闭小动物饥饿提醒' CritterHunger
Assert-SearchResults '高压气体' HighGasOverlay
Assert-SearchResults '耕牧 物种' CritterSpecies
Assert-SearchResults '小动物传感器' CritterSpecies
Assert-SearchResults '装载器' SolidConduitInboxKg,SolidConduitInboxPowerW,LoaderRedStop
Assert-SearchResults '生产 红灯' LoaderRedStop
Assert-SearchResults '金属精炼器' MetalRefineryPowerW,MetalRefineryHeatRateW,RefineryForecast,MetalRefineryRecipeTimePercent
Assert-SearchResults '生产 炼钢' RefineryForecast
Assert-SearchResults '冷却液 相变' RefineryForecast
Assert-SearchResults '航天物流' RailGunReturn,CargoReasons
Assert-SearchResults '航天 尾料' RailGunReturn
Assert-SearchResults '星际发射器 退料' RailGunReturn
Assert-SearchResults '火箭 装卸' CargoReasons
Assert-SearchResults '通用 打印舱' PodGoals,LocateHijack
Assert-SearchResults '通用 清瓶' EmptyBottles
Assert-SearchResults '通用 量程'
Assert-SearchResults '生产 液瓶' EmptyBottles
Assert-SearchResults '生活质量 高压量程'
Assert-SearchResults '复制人 截能仪' LocateHijack
Assert-SearchResults '建造 清瓶'
Assert-SearchResults '通用 补挖' FallingSand
Assert-SearchResults '建造 补挖' FallingSand
Assert-SearchResults '建筑 补挖' FallingSand
Assert-SearchResults '生活质量 变异种子' MutantSeedHarvest,MutantSeedChancePercent,MutantSeedAgriculture
Assert-SearchResults '生活质量 变异种子 基础几率' MutantSeedChancePercent
Assert-SearchResults '生活质量 农业属性' MutantSeedAgriculture
Assert-SearchResults '生活质量 耕牧 旺盛' ExuberantNaturalColor,ExuberantEffect
Assert-SearchResults '旺盛变异特效' ExuberantEffect
foreach($effect in '旺盛 原版','琥珀改色','蜜桃星芒','青桃星芒','桃花瓣','轻烟','Exuberant Original','Amber Tint','Peach Sparkles','Jade Sparkles','Peach Petals','Wisps'){
    Assert-SearchResults $effect ExuberantEffect
}
foreach($removed in '蜜橘金','蜜桃粉','果汁飞溅','薄荷露珠','Tangerine Gold','Peach Pink','Juice Splash','Mint Dew'){
    Assert-SearchResults $removed
}
Assert-SearchResults '旺盛变异 滤镜' ExuberantNaturalColor
Assert-SearchResults 'Exuberant Crop Tint' ExuberantNaturalColor
Assert-SearchResults '数值更改 变异种子'
Assert-SearchResults '生活质量 种植' NaturalSeeds
Assert-SearchResults '自然种子' NaturalSeeds
Assert-SearchResults '自然植株' NaturalSeeds
Assert-SearchResults 'Wild Planting' NaturalSeeds
Assert-SearchResults '神经振荡器' NeuralVacillator
Assert-SearchResults '神经震荡器' NeuralVacillator
Assert-SearchResults '落沙' FallingSand
Assert-SearchResults 'Falling Sand' FallingSand
foreach($q in '双层挖掘','一次挖两层','格子 天然背景墙','自然方块 背景墙','地块 背景墙','Dig Both Layers','Tiles Backwall') {
    Assert-SearchResults $q DigBothLayers
}
Assert-SearchResults '数值更改' $dataKeys
Assert-SearchResults '规则调整' $dataKeys
Assert-SearchResults '自然土块' NaturalTile,NaturalTileKg
Assert-SearchResults '自然背景墙' NaturalWall,NaturalWallKg
Assert-SearchResults '建造质量' NaturalTileKg,NaturalWallKg
Assert-SearchResults '辐射接触反应' RadiationThreshold
Assert-SearchResults '文本与界面'
Assert-SearchResults '总重' RefrigeratorKg,RationBoxKg,SolidConduitInboxKg,SolidConduitOutboxKg,ItemWeights
Assert-SearchResults '每个' DreamJournalsPerCycle,ItemWeights
foreach($word in '单重','密封圈','齿轮膏','动物油脂齿轮油','辐射药丸','Better Info Cards') {
    Assert-SearchResults $word ItemWeights
}
Assert-SearchResults '生活质量 千克' ItemWeights,HighGasOverlay
Assert-SearchResults '画面' TranslationFix,ItemWeights,FastHome,ReturnSeconds,LiquidAppearance,WallHidesUtilities,PlateHidesUtilities,GlassHidesUtilities,NightLightPercent,LampGlarePercent
foreach($word in '墙板遮挡管线','画面 电弧蛞蝓','贴纸','隐藏管线','Walls Hide Utilities') {
    Assert-SearchResults $word WallHidesUtilities,PlateHidesUtilities,GlassHidesUtilities
}
Assert-SearchResults 'Overlay Conveyor Rails' RailCargoVisibility,WallHidesUtilities,PlateHidesUtilities,GlassHidesUtilities
Assert-SearchResults '干板墙 电线' WallHidesUtilities
Assert-SearchResults 'Drywall Wires' WallHidesUtilities
Assert-SearchResults '变温板 轨道' PlateHidesUtilities
Assert-SearchResults 'Tempshift Plate Wires' PlateHidesUtilities
Assert-SearchResults '玻璃墙 管线' GlassHidesUtilities
Assert-SearchResults 'Glass Backwall' GlassHidesUtilities
foreach($word in '百科','图鉴','小技巧','离线小技巧','Codex','土星动物捕草放氢说明') {
    Assert-SearchResults $word
}
foreach($word in '置顶','按下限补货','指定下一份','补弹阈值','预选画作','新打印人员自动编号','区分仿生人','绿色标题') {
    Assert-SearchResults $word
}
Assert-SearchResults '滚动查看全部目标' PodGoals
Assert-SearchResults '状态和饮食面板自适应' StaffSize
Assert-SearchResults '放大人员管理面板' StaffSize
Assert-SearchResults '默认外观' FacadeDefaults
Assert-SearchResults '拼音' BuildPinyin
foreach($q in '乳化器','超冷','黏胶','建造 乳化器','通用 超冷'){
    Assert-SearchResults $q BuildPinyin
}
Assert-SearchResults '数值更改 乳化器'
foreach($query in '气压传感器高压量程','数值更改 信号 气压','Atmo Sensor','qiyachuanganqi') {
    Assert-SearchResults $query GasSensorMaxKg
}
foreach($query in '液压传感器','信号 液压','水压传感器','Hydro Sensor','yeyachuanganqi') {
    Assert-SearchResults $query LiquidSensorMaxKg
}
foreach($query in '高压量程','量程上限','数值更改 传感器','自动化 量程') {
    Assert-SearchResults $query GasSensorMaxKg,LiquidSensorMaxKg
}
Assert-SearchResults '传感器' GasSensorMaxKg,LiquidSensorMaxKg,CritterSpecies
Assert-SearchResults '信号' GasSensorMaxKg,LiquidSensorMaxKg,WallHidesUtilities,PlateHidesUtilities,GlassHidesUtilities,CritterSpecies,LoaderRedStop,LogicGateFilterMaxSeconds,LogicGateBufferMaxSeconds
Assert-SearchResults '气液输送 量程'
foreach($word in '原油','熔融铌','旧版','MoltenNiobium','CrudeOil') {
    if($word -eq "原油" -or $word -eq "CrudeOil") {
        if([array]::IndexOf($catalog,($catalog | Where-Object {$key.GetValue($_) -eq "LiquidAppearance"})) -notin $find.Invoke($null,[object[]]@($word))){throw "Missing oil alias"}
        continue
    }
    Assert-SearchResults $word LiquidAppearance
}
Assert-SearchResults '简体中文' TranslationFix
Assert-SearchResults '翻译' TranslationFix
Assert-SearchResults '翻译修正' TranslationFix
Assert-SearchResults '生活质量 翻译修正' TranslationFix
Assert-SearchResults '数值更改 翻译修正'
Assert-SearchResults '汉化' TranslationFix
Assert-SearchResults '生活质量 汉化' TranslationFix
Assert-SearchResults '数值更改 翻译'
Assert-SearchResults '生活质量 电池' BuildPinyin
Assert-SearchResults '数值更改 电池' $batteries
Assert-SearchResults '细线' BasicWireKW,ConductiveWireKW,InsulatedWireKW
Assert-SearchResults '粗线' WireKW,HeavyWireKW
Assert-SearchResults 'zhinengdianchi' SmartBatteryKJ,SmartBatteryLossJPerCycle
Assert-SearchResults 'smart battery' SmartBatteryKJ,SmartBatteryLossJPerCycle
foreach($q in 'chongjian','chong jian','fu zhi chong jian','fuzhianpaichongjian','复制 chongjian','Copy Settings Rebuild'){
    Assert-SearchResults $q CopyRebuild
}
Assert-SearchResults 'zhongjian'
Assert-SearchResults 'zhongliang' ItemWeights,NaturalTileKg,NaturalWallKg
Assert-SearchResults '文字与重量' TranslationFix,ItemWeights
Assert-SearchResults '显示与文字' TranslationFix,ItemWeights
Assert-SearchResults '按件显示重量' ItemWeights
Assert-SearchResults '建造工具' BuildPinyin,BulkHideIcons
Assert-SearchResults '隐藏提示' BulkHideIcons
Assert-SearchResults '屏蔽通知' BulkHideIcons
Assert-SearchResults 'Suppress Notifications' BulkHideIcons
Assert-SearchResults '快捷切换工具筛选'
Assert-SearchResults 'FilterCycle'
Assert-SearchResults '光线修改' NightLightPercent,LampGlarePercent
Assert-SearchResults '物品光' LampGlarePercent
Assert-SearchResults '夜间灯光' NightLightPercent
Assert-SearchResults '流明石英' LampGlarePercent
Assert-SearchResults '微芯片与微肥' StationOrders,StationInventory
Assert-SearchResults '基础收获几率' MutantSeedChancePercent
Assert-SearchResults '人员面板' DietScroll,StaffSize
Assert-SearchResults '空闲走动' NearIdle,SuitReturnSeconds
Assert-SearchResults 'shengzhang' ($plants | ForEach-Object { $_ + 'Cycles' })
Assert-SearchResults 'guihuan' NearIdle,SuitReturnSeconds
Assert-SearchResults '气压服' NearIdle,SuitReturnSeconds
Assert-SearchResults '气压服柜' SuitReturnSeconds
Assert-SearchResults '空闲时间' SuitReturnSeconds
Assert-SearchResults '检查站显示服装余量'
Assert-SearchResults 'budan'
Assert-SearchResults 'fuzhishezhi' CopyRebuild,CopyFacade
Assert-SearchResults 'drywall' BuildPinyin,WallHidesUtilities
foreach($q in '玻璃砖','bolizhuan','window tile'){
    Assert-SearchResults $q BuildPinyin
}
foreach($q in '背景墙','bei jing qiang'){
    Assert-SearchResults $q BuildPinyin,NaturalWall,NaturalWallKg,DigBothLayers,GlassHidesUtilities,RememberToolFilters
}
foreach($q in 'zhinengdc','zhinengdianci','Smart　Battery'){
    Assert-SearchResults $q SmartBatteryKJ,SmartBatteryLossJPerCycle
}
Assert-SearchResults 'xixian' BasicWireKW,ConductiveWireKW,InsulatedWireKW
Assert-SearchResults 'cuxian' WireKW,HeavyWireKW
Assert-SearchResults 'Insulated Conductive Wire' InsulatedWireKW
Assert-SearchResults 'Conveyor Loader' SolidConduitInboxKg,SolidConduitInboxPowerW
Assert-SearchResults 'Conveyor Loader 功耗' SolidConduitInboxPowerW
Assert-SearchResults 'Natural Gas Generator' GasGeneratorW,MethaneGeneratorFuelRateG,MethaneGeneratorHeatRateW,MethaneGeneratorLinkOutputs,MethaneGeneratorCarbonDioxideG,MethaneGeneratorDirtyWaterG
Assert-SearchResults 'Wood Burner' WoodBurnerW,WoodGasGeneratorFuelRateG,WoodGasGeneratorHeatRateW,WoodGasGeneratorLinkOutputs,WoodGasGeneratorCarbonDioxideG
Assert-SearchResults 'auto sweeper' SweeperRange,SolidTransferArmPowerW
Assert-SearchResults 'Anti Entropy Thermo-Nullifier' CoolingKDTU,MassiveHeatSinkHydrogenG
Assert-SearchResults 'Bristle Blossom' PrickleFlowerCycles,PrickleFlowerYield,PrickleFlowerSupplyWater,PrickleFlowerKeepCropCost
Assert-SearchResults 'Dream Journal' KeepJournals,DreamGasType,DreamGasRateG,DreamJournalsPerCycle,NoDreamGas
foreach($q in 'microchip','Microchips','微芯片','weixinpian','wei xin pian','wxp'){
    Assert-SearchResults $q PowerControlStationSeconds,StationOrders,StationInventory
}
foreach($q in 'Micronutrient Fertilizer','微肥','weifei','wei fei'){
    Assert-SearchResults $q FarmStationSeconds,StationOrders,StationInventory
}
Assert-SearchResults 'Move This Here' TranslationFix
foreach($q in '食盐','翻译 食盐','公用餐桌','调谐仪','地质调谐仪','画面 调谐仪') {
    Assert-SearchResults $q TranslationFix
}
Assert-SearchResults '数值更改 调谐仪'
Assert-SearchResults '数值更改 食盐'
Assert-SearchResults '数值更改 信号' GasSensorMaxKg,LiquidSensorMaxKg,LogicGateFilterMaxSeconds,LogicGateBufferMaxSeconds
Assert-SearchResults '规则调整 信号 延时' LogicGateFilterMaxSeconds,LogicGateBufferMaxSeconds
$ranch = @($catalog | Where-Object { $category.GetValue($_) -eq '畜牧' } | ForEach-Object { $key.GetValue($_) })
Assert-SearchResults '畜牧' $ranch
Assert-SearchResults '畜牧 初始几率' @($ranch -like 'RanchBirth_*')
Assert-SearchResults '畜牧 pachouzzz'
Assert-SearchResults 'hao chi ha qi kuang wu' HatchMineralKg,HatchCoalPercent,RanchFood_Hatch_Food
Assert-SearchResults '好吃哈奇 初始几率' RanchBirth_Hatch_HatchEgg,RanchBirth_Hatch_HatchHardEgg,RanchBirth_Hatch_HatchVeggieEgg,RanchBirth_HatchHard_HatchEgg,RanchBirth_HatchVeggie_HatchEgg,RanchBirth_HatchMetal_HatchEgg
Assert-SearchResults '航天 货舱容量' $cargo
Assert-SearchResults '燃料 副产物随燃料' GeneratorLinkOutputs,WoodGasGeneratorLinkOutputs,MethaneGeneratorLinkOutputs,PetroleumGeneratorLinkOutputs
Assert-SearchResults '按原配比' ElectrolyzerInWaterG,ElectrolyzerOutOxygenG,ElectrolyzerOutHydrogenG
Assert-SearchResults 'Robo-Miner' AutoMinerUranium
Assert-SearchResults '空气净化器' AirFilterThroughputPercent,AirFilterMediumKg,AirFilterOxygenKg,AirFilterClayKg,AirFilterPowerW,AirFilterHeatRateW
Assert-SearchResults '脱盐器 处理量' DesalinatorSaltWaterPercent,DesalinatorBrinePercent,DesalinatorMurkyBrinePercent
Assert-SearchResults '允许末包超额' OutboxLastPacket
Assert-SearchResults '工时 倍率' MetalRefineryRecipeTimePercent,GlassForgeRecipeTimePercent,RockCrusherRecipeTimePercent,KilnRecipeTimePercent,SupermaterialRefineryRecipeTimePercent
[Array]::Reverse($catalog)
try {
    Assert-SearchResults '电池' (@('BuildPinyin')+$batteries[7..0])
    Assert-SearchResults '冰箱' RefrigeratorSaverW,RefrigeratorPowerW,RefrigeratorKg
    Assert-SearchResults '蘑菇' MushroomPlantKeepCropCost,MushroomPlantSupplySlimeMold,MushroomPlantYield,MushroomPlantCycles
    Assert-SearchResults '火箭电池舱' BatteryLossJPerCycle,BatteryKJ
    Assert-SearchResults '火箭电池舱 储电容量' BatteryKJ
    Assert-SearchResults '电池舱自放电' BatteryLossJPerCycle
    Assert-SearchResults '生活质量 翻译' TranslationFix
    Assert-SearchResults '翻译修正' TranslationFix
    Assert-SearchResults '建造偏好' BuildFavorites,LockMaterials,FacadeDefaults
    Assert-SearchResults '背景墙' RememberToolFilters,GlassHidesUtilities,DigBothLayers,NaturalWallKg,NaturalWall,BuildPinyin
    Assert-SearchResults '信号' LogicGateBufferMaxSeconds,LogicGateFilterMaxSeconds,LoaderRedStop,CritterSpecies,GlassHidesUtilities,PlateHidesUtilities,WallHidesUtilities,LiquidSensorMaxKg,GasSensorMaxKg
    Assert-SearchResults '间歇泉 低温' GeyserKg_slush_salt_water,GeyserKg_slush_water,GeyserKg_chlorine_gas_cool,GeyserKg_steam
}
finally { [Array]::Reverse($catalog) }
"PASS $($catalog.Length) catalog entries by key, title, parameter and prefab, 13 populated data tabs, 27 geysers, build preferences, translations, signal sensors, battery capacity and discharge, machine power, crops, aliases, help, units, Unicode whitespace, AND, empty and absent results, unique catalog order"


