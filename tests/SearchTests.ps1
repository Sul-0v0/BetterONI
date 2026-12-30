#requires -Version 7.0
$ErrorActionPreference = 'Stop'
# Compile the actual option catalog and matching logic in memory. No game or settings file is loaded.
$sources = @("$PSScriptRoot\..\src\Settings.cs", "$PSScriptRoot\..\src\OptionSearch.cs", "$PSScriptRoot\..\src\Navigation.cs")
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
            foreach(string term in new[]{"输入气体","气体消耗","不消耗气体","DreamGasType","NoDreamGas"})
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
Assert-SearchResults '容量' (@('ReservoirKg') + $energy + @('GasReservoirKg','StorageLockerKg','StorageLockerSmartKg',
    'RefrigeratorKg','RationBoxKg','CreatureFeederKg','SolidConduitInboxKg','SolidConduitOutboxKg'))
Assert-SearchResults '电池 储电量' $energy
Assert-SearchResults '电池 容量 自放电'
Assert-SearchResults '火箭电池舱 储液库'
Assert-SearchResults '电池  电池' ($batteries+'BuildPinyin')
Assert-SearchResults "  电池　自放电	" $loss
Assert-SearchResults '电池 容量' $energy
Assert-SearchResults '电池 挖掘'
Assert-SearchResults '没有这样的设置'
Assert-SearchResults '.*'
foreach ($tab in '电力','温控','储存','复制人','航天','制氧','气液输送','固体运输','种植','生产','画面','通用','概览','耕牧') {
    $hits=$find.Invoke($null,[object[]]@($tab))
    for($i=0;$i -lt $catalog.Length;$i++){ if($category.GetValue($catalog[$i]) -eq $tab -and $i -notin $hits){ throw "Missing category hit $tab at $i" } }
}
Assert-SearchResults '电力 制冷'
Assert-SearchResults '复制人 日志' KeepJournals,DreamGasType,DreamGasRateG,DreamJournalsPerCycle,NoDreamGas
Assert-SearchResults '资源 挖掘' MiningPercent
Assert-SearchResults '航天 自放电'
Assert-SearchResults '制冷 降温' CoolingKDTU
Assert-SearchResults 'kDtU/S' CoolingKDTU,PowerTransformerSmallHeatW,PowerTransformerHeatW,DiffuserHeatW,GeneratorHeatRateW,WoodGasGeneratorHeatRateW,HydrogenGeneratorHeatRateW,MethaneGeneratorHeatRateW,PetroleumGeneratorHeatRateW,ElectrolyzerHeatRateW,RustDeoxidizerHeatRateW,OxyliteRefineryHeatRateW,WaterPurifierHeatRateW,DesalinatorHeatRateW,FertilizerMakerHeatRateW,OilRefineryHeatRateW,PolymerizerHeatRateW,MetalRefineryHeatRateW,GlassForgeHeatRateW,RockCrusherHeatRateW,SupermaterialRefineryHeatRateW,KilnHeatRateW,MicrobeMusherHeatRateW,CookingStationHeatRateW,GourmetCookingStationHeatRateW
Assert-SearchResults 'mj' $energy
Assert-SearchResults 'BaTtErYLoSSjpERCyClE' $loss
Assert-SearchResults '跑轮' WheelW
Assert-SearchResults '人力发电机' WheelW
Assert-SearchResults '发电功率' WheelW,CoalGeneratorW,WoodBurnerW,HydrogenGeneratorW,GasGeneratorW,PetroleumGeneratorW,GeneratorFuelRateG,WoodGasGeneratorFuelRateG,HydrogenGeneratorFuelRateG,MethaneGeneratorFuelRateG,PetroleumGeneratorFuelRateG
Assert-SearchResults '储液容量' ReservoirKg
Assert-SearchResults '储液库 储液容量' ReservoirKg
Assert-SearchResults '储液库储液容量' ReservoirKg
Assert-SearchResults '挖掘掉落 掉落比例' MiningPercent
Assert-SearchResults '喜悦反应 触发概率' JoyPercent
Assert-SearchResults '保留日志' KeepJournals,DreamJournalsPerCycle
Assert-SearchResults '不消耗气体' NoDreamGas
Assert-SearchResults '输入气体' DreamGasType
Assert-SearchResults '仓鼠轮 KW' WheelW
Assert-SearchResults '冰萝卜' CoolingKDTU
Assert-SearchResults '电线' WireKW,BasicWireKW,ConductiveWireKW,InsulatedWireKW,HeavyWireKW
Assert-SearchResults '箱子' StorageLockerKg,StorageLockerSmartKg
Assert-SearchResults '功耗' LiquidConditionerPowerW,AirConditionerPowerW,RefrigeratorPowerW,RefrigeratorSaverW,MineralDeoxidizerPowerW,ElectrolyzerPowerW,RustDeoxidizerPowerW,GasPumpPowerW,GasMiniPumpPowerW,LiquidPumpPowerW,LiquidMiniPumpPowerW,GasFilterPowerW,LiquidFilterPowerW,SolidConduitInboxPowerW,SolidTransferArmPowerW,SolidFilterPowerW,OxyliteRefineryPowerW,WaterPurifierPowerW,DesalinatorPowerW,FertilizerMakerPowerW,OilRefineryPowerW,PolymerizerPowerW,MetalRefineryPowerW,GlassForgePowerW,RockCrusherPowerW,SupermaterialRefineryPowerW,MicrobeMusherPowerW,CookingStationPowerW,GourmetCookingStationPowerW
Assert-SearchResults '冰箱' RefrigeratorKg,RefrigeratorPowerW,RefrigeratorSaverW
Assert-SearchResults '冰箱 功耗' RefrigeratorPowerW,RefrigeratorSaverW
Assert-SearchResults '冰箱 省电功耗' RefrigeratorSaverW
Assert-SearchResults '制氧 功耗' MineralDeoxidizerPowerW,ElectrolyzerPowerW,RustDeoxidizerPowerW,OxyliteRefineryPowerW
Assert-SearchResults '藻类制氧机' DiffuserOutputG,MineralDeoxidizerMinTempC,MineralDeoxidizerPressureG,MineralDeoxidizerPowerW,DiffuserHeatW,MineralDeoxidizerInAlgaeG
Assert-SearchResults '制氧 超压阈值' MineralDeoxidizerPressureG,ElectrolyzerPressureG,RustDeoxidizerPressureG
Assert-SearchResults '气液输送 超压阈值' GasVentKg,HighVentKg,LiquidVentKg
Assert-SearchResults '水泵' LiquidPumpRateG,LiquidPumpPowerW,LiquidMiniPumpRateG,LiquidMiniPumpPowerW
Assert-SearchResults '小型水泵 速率' LiquidMiniPumpRateG
Assert-SearchResults '扫地机' SweeperRange,SolidTransferArmPowerW
Assert-SearchResults '机械臂 取半径' SweeperRange
Assert-SearchResults '固体运输 功耗' SolidConduitInboxPowerW,SolidTransferArmPowerW,SolidFilterPowerW
Assert-SearchResults '运载管道入口' TubeLaunchKJ,TubeChargeKJ
Assert-SearchResults '运载管道概览'
Assert-SearchResults '管道流向' RailDirection
Assert-SearchResults '搬运上限' CarryKg
Assert-SearchResults '种植 生长时间' ($plants | ForEach-Object { $_ + 'Cycles' })
Assert-SearchResults '种植 收获数量' ($plants | ForEach-Object { $_ + 'Yield' })
Assert-SearchResults '小麦' ColdWheatCycles,ColdWheatYield
Assert-SearchResults '蘑菇' MushroomPlantCycles,MushroomPlantYield
Assert-SearchResults '蘑菇 周期' MushroomPlantCycles
Assert-SearchResults '沼浆果冻' SwampHarvestPlantYield
Assert-SearchResults '种植 生长时间 收获数量'
Assert-SearchResults '水库' ReservoirKg
Assert-SearchResults '士气' JoyPercent
Assert-SearchResults '采矿' MiningPercent
Assert-SearchResults '自然方块 默认掉落' MiningPercent
Assert-SearchResults '无损开采' MiningPercent
Assert-SearchResults '梦境日志' KeepJournals,DreamGasType,DreamGasRateG,DreamJournalsPerCycle,NoDreamGas
Assert-SearchResults '生活质量' $qualityKeys
$buildKeys='FacadeDefaults','LockMaterials','BuildPinyin','CopyRebuild','CopyFacade','FallingSand','BulkHideIcons','PixelPalette'
$generalKeys=$buildKeys[0..6]+@('PodGoals','PixelPalette','EmptyBottles','HighPressure','LocateHijack')
Assert-SearchResults '生活质量 通用' $generalKeys
Assert-SearchResults '生活质量 建造' $buildKeys
Assert-SearchResults '通用 打印舱' PodGoals,LocateHijack
Assert-SearchResults '通用 清瓶' EmptyBottles
Assert-SearchResults '通用 量程' HighPressure
Assert-SearchResults '生产 液瓶' EmptyBottles
Assert-SearchResults '概览 高压量程' HighPressure
Assert-SearchResults '复制人 截能仪' LocateHijack
Assert-SearchResults '建造 清瓶'
Assert-SearchResults '通用 补挖' FallingSand
Assert-SearchResults '建造 补挖' FallingSand
Assert-SearchResults '建筑 补挖' FallingSand
Assert-SearchResults '生活质量 变异种子' MutantSeedHarvest,MutantSeedChancePercent,MutantSeedAgriculture
Assert-SearchResults '生活质量 变异种子 基础几率' MutantSeedChancePercent
Assert-SearchResults '生活质量 农业属性' MutantSeedAgriculture
Assert-SearchResults '数值更改 变异种子'
Assert-SearchResults '生活质量 种植' NaturalSeeds
Assert-SearchResults '自然种子' NaturalSeeds
Assert-SearchResults '自然植株' NaturalSeeds
Assert-SearchResults 'Wild Planting' NaturalSeeds
Assert-SearchResults '神经振荡器' NeuralVacillator
Assert-SearchResults '神经震荡器' NeuralVacillator
Assert-SearchResults '落沙' FallingSand
Assert-SearchResults 'Falling Sand' FallingSand
Assert-SearchResults '数值更改' $dataKeys
Assert-SearchResults '文本与界面'
Assert-SearchResults '总重' RefrigeratorKg,RationBoxKg,SolidConduitInboxKg,SolidConduitOutboxKg,ItemWeights
Assert-SearchResults '每个' DreamJournalsPerCycle,ItemWeights
foreach($word in '单重','密封圈','齿轮膏','动物油脂齿轮油','辐射药丸','Better Info Cards') {
    Assert-SearchResults $word ItemWeights
}
Assert-SearchResults '生活质量 千克' ItemWeights,HighPressure
Assert-SearchResults '画面' TranslationFix,ItemWeights,FastHome,ReturnSeconds,LiquidAppearance,NightLightPercent,LampGlarePercent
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
Assert-SearchResults '高压量程' HighPressure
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
Assert-SearchResults 'zhongliang' ItemWeights
Assert-SearchResults '文字与重量' TranslationFix,ItemWeights
Assert-SearchResults '显示与文字' TranslationFix,ItemWeights
Assert-SearchResults '按件显示重量' ItemWeights
Assert-SearchResults '建造工具' BuildPinyin,BulkHideIcons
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
foreach($q in '玻璃砖','bolizhuan','window tile','背景墙','bei jing qiang','drywall'){
    Assert-SearchResults $q BuildPinyin
}
foreach($q in 'zhinengdc','zhinengdianci','Smart　Battery'){
    Assert-SearchResults $q SmartBatteryKJ,SmartBatteryLossJPerCycle
}
Assert-SearchResults 'xixian' BasicWireKW,ConductiveWireKW,InsulatedWireKW
Assert-SearchResults 'cuxian' WireKW,HeavyWireKW
Assert-SearchResults 'Insulated Conductive Wire' InsulatedWireKW
Assert-SearchResults 'Conveyor Loader' SolidConduitInboxKg,SolidConduitInboxPowerW
Assert-SearchResults 'Conveyor Loader 功耗' SolidConduitInboxPowerW
Assert-SearchResults 'Natural Gas Generator' GasGeneratorW,MethaneGeneratorFuelRateG,MethaneGeneratorHeatRateW
Assert-SearchResults 'Wood Burner' WoodBurnerW,WoodGasGeneratorFuelRateG,WoodGasGeneratorHeatRateW
Assert-SearchResults 'auto sweeper' SweeperRange,SolidTransferArmPowerW
Assert-SearchResults 'Anti Entropy Thermo-Nullifier' CoolingKDTU
Assert-SearchResults 'Bristle Blossom' PrickleFlowerCycles,PrickleFlowerYield
Assert-SearchResults 'Dream Journal' KeepJournals,DreamGasType,DreamGasRateG,DreamJournalsPerCycle,NoDreamGas
foreach($q in 'microchip','Microchips','微芯片','weixinpian','wei xin pian','wxp'){
    Assert-SearchResults $q PowerControlStationSeconds,StationOrders,StationInventory
}
foreach($q in 'Micronutrient Fertilizer','微肥','weifei','wei fei'){
    Assert-SearchResults $q FarmStationSeconds,StationOrders,StationInventory
}
Assert-SearchResults 'Move This Here' TranslationFix
[Array]::Reverse($catalog)
try {
    Assert-SearchResults '电池' (@('BuildPinyin')+$batteries[7..0])
    Assert-SearchResults '冰箱' RefrigeratorSaverW,RefrigeratorPowerW,RefrigeratorKg
    Assert-SearchResults '蘑菇' MushroomPlantYield,MushroomPlantCycles
    Assert-SearchResults '火箭电池舱' BatteryLossJPerCycle,BatteryKJ
    Assert-SearchResults '火箭电池舱 储电容量' BatteryKJ
    Assert-SearchResults '电池舱自放电' BatteryLossJPerCycle
    Assert-SearchResults '生活质量 翻译' TranslationFix
    Assert-SearchResults '翻译修正' TranslationFix
}
finally { [Array]::Reverse($catalog) }
"PASS $($catalog.Length) catalog entries by key, title, parameter and prefab, 9 tabs, battery capacity and discharge, machine power, crops, aliases, help, units, Unicode whitespace, AND, empty and absent results, unique catalog order"


