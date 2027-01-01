using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace OxygenOptional {
    // U58-722606 liquid IDs with a distinct U60-766861 gradient, texture or
    // material effect. Exclude later elements and flat, untextured liquids.
    // Keep this independent of ElementLoader: settings are read before it runs.
    internal static class LegacyLiquidCatalog {
        static readonly HashSet<string> changed=new HashSet<string>(StringComparer.Ordinal) {
            "Brine","Chlorine","CrudeOil","DirtyWater","Ethanol","LiquidCarbonDioxide",
            "LiquidGunk","LiquidHydrogen","LiquidMethane","LiquidOxygen","LiquidPhosphorus",
            "LiquidSulfur","Magma","Mercury","Milk","MoltenAluminum","MoltenCarbon",
            "MoltenCobalt","MoltenCopper","MoltenGlass","MoltenGold","MoltenIridium",
            "MoltenIron","MoltenLead","MoltenNickel","MoltenNiobium","MoltenSalt",
            "MoltenSteel","MoltenSucrose","MoltenTungsten","MoltenUranium","Naphtha",
            "NaturalResin","NuclearWaste","Petroleum","PhytoOil","RefinedLipid","Resin",
            "SaltWater","SugarWater","SuperCoolant","ViscoGel","Water"
        };
        internal static bool Supports(string id) { return changed.Contains(id); }
    }

    // Only overrides are stored. The order of the UI never defines a setting's identity.
    internal sealed class Settings {
        readonly Dictionary<string,int> values = new Dictionary<string,int>(StringComparer.Ordinal);
        // Stable element tags only. 0 follows the game and never needs a saved entry.
        internal readonly Dictionary<string,int> LiquidStyles = new Dictionary<string,int>(StringComparer.Ordinal);
        // Old or third-party preferences survive a round trip, without counting
        // as changes or activating the renderer for a nonexistent U58 material.
        internal int LegacyLiquidCount {
            get {
                int count=0;
                foreach(var pair in LiquidStyles)
                    if(pair.Value==1 && LegacyLiquidCatalog.Supports(pair.Key)) count++;
                return count;
            }
        }

        // Keep the gameplay-facing names, including the -1 sentinel for an absent loss setting.
        // New features can use Get(key) and Set(key, value) without introducing more aliases.
        internal int Wheel   { get { return Read("WheelW"); } set { Write("WheelW",value); } }
        internal int Cooling { get { return Read("CoolingKDTU"); } set { Write("CoolingKDTU",value); } }
        internal int Wire    { get { return Read("WireKW"); } set { Write("WireKW",value); } }
        internal int Tank    { get { return Read("ReservoirKg"); } set { Write("ReservoirKg",value); } }
        internal int Battery { get { return Read("BatteryKJ"); } set { Write("BatteryKJ",value); } }
        internal int Loss    { get { return Read("BatteryLossJPerCycle",-1); } set { Write("BatteryLossJPerCycle",value,-1); } }
        internal int Mining  { get { return Read("MiningPercent"); } set { Write("MiningPercent",value); } }
        internal int Joy     { get { return Read("JoyPercent"); } set { Write("JoyPercent",value); } }
        internal int Dream   { get { return Read("KeepJournals"); } set { Write("KeepJournals",value); } }

        int Read(string key,int off=0) {
            int value;
            return values.TryGetValue(key,out value) ? value : off;
        }
        void Write(string key,int n,int off=0) {
            if(n==off) values.Remove(key);
            else values[key]=n;
        }
        internal int Get(int i) { return Get(Option.All[i]); }
        internal int Get(string key) { return Get(Option.ByKey(key)); }
        internal int Get(Option o) { return Read(o.Key,o.Off); }
        internal int GetOrStock(Option o) { return Read(o.Key,o.Stock); }
        internal void Set(int i,int n) { Set(Option.All[i],n); }
        internal void Set(string key,int n) { Set(Option.ByKey(key),n); }
        internal void Set(Option o,int n) {
            Write(o.Key,n < o.Min || n > o.Max || n == o.Stock ? o.Off : n,o.Off);
        }
        internal bool Changed(Option o) {
            if(Get(o)!=o.Off || (o.Key=="LiquidAppearance" && LegacyLiquidCount!=0)) return true;
            if(o.Children!=null) foreach(var child in o.Children) if(Get(child)!=child.Off) return true;
            return false;
        }
        internal int AdjustedCount {
            get {
                int count=0;
                foreach(var o in Option.All) if(o.Parent==null && Changed(o)) count++;
                return count;
            }
        }
        internal int Count { get { return values.Count; } }
        internal Settings Copy() {
            Settings copy=new Settings();
            foreach(var pair in values) copy.values.Add(pair.Key,pair.Value);
            foreach(var pair in LiquidStyles) copy.LiquidStyles.Add(pair.Key,pair.Value);
            return copy;
        }
        internal bool Same(Settings other) {
            if(other==null || Count!=other.Count || LiquidStyles.Count!=other.LiquidStyles.Count) return false;
            int n;
            foreach(var pair in LiquidStyles)
                if(!other.LiquidStyles.TryGetValue(pair.Key,out n) || pair.Value!=n) return false;
            foreach(var pair in values)
                if(!other.values.TryGetValue(pair.Key,out n) || pair.Value!=n) return false;
            return true;
        }
        internal static float PerCheck(int basisPoints) {
            return (float)(100.0 * (1.0 - Math.Pow(1.0 - basisPoints / 10000.0, 1.0 / 24.0)));
        }
    }

    // Display order is independent of registration order and saved keys.
    internal static class Categories {
        internal const string Graphics="画面", General="通用";
        internal const string Power="电力", Temperature="温控", Resources="储存",
            Duplicants="复制人", Space="航天", Text=Graphics, Seeds="耕牧",
            Oxygen="制氧", Plumbing="气液输送", Shipping="固体运输", Signals="信号", Farming="种植";
        internal const string Springs="间歇泉";
        internal static readonly string[] DataOrder={Power,Temperature,Resources,Duplicants,
            Oxygen,Plumbing,Shipping,Signals,Farming,"生产",Springs,"畜牧",Space};
        internal static readonly string[] QualityOrder={General,Graphics,"生产",Seeds,Duplicants,"概览",Space};
    }

    // A building owns its tab, icon and DLC requirement. Sub-options only
    // need to reference the same building, even when registered much later.
    internal sealed class Building {
        internal readonly string Id, Title, Category, Icon;
        internal readonly bool ExpansionOnly;
        internal Building(string id,string title,string category,bool expansionOnly=false,string icon=null) {
            if(String.IsNullOrEmpty(id)) throw new ArgumentException("Missing building id");
            Id=id; Title=title; Category=category; ExpansionOnly=expansionOnly; Icon=icon??id;
        }
    }

    // A typed target lets multiple parameters share one startup hook per building.
    internal enum MachineField {
        None, Watts, TransformerHeat, CoolingDelta, OxygenPressure, OxygenRate, MinGasTemperature,
        DiffuserHeat, PumpRate, VentPressure, SaverWatts, LaunchCost, TubeCharge, ArmRange, SensorRange
    }
    internal sealed class Option {
        internal MachineField Field { get; private set; }
        Option For(MachineField field) { Field=field; return this; }
        internal const string QualityTitle="生活质量", DataTitle="规则调整";
        internal readonly string Key, Category, Icon, Parameter, Help, Unit, Alt;
        internal string ParameterIcon { get; private set; }
        internal Option WithIcon(string icon) { ParameterIcon=icon; return this; }
        internal string FoodTag, FoodOutput, BirthTag;
        internal bool IsConversion;
        internal float BirthWeight;
        internal Option[] BirthGroup;
        internal readonly string BuildingId, BuildingTitle;
        // Every data item has a titled card, even when it has only one parameter.
        internal string GroupId { get { return BuildingTitle==null?null:BuildingId??Key; } }
        internal Option Parent { get; private set; }
        internal Option[] Children { get; private set; }
        internal string Name { get { return Parameter; } }
        internal readonly bool IsToggle, ExpansionOnly, IsQuality;
        internal string SectionTitle { get { return IsQuality ? QualityTitle : DataTitle; } }
        internal readonly int Min, Max, Stock, Example, Step, Off, Scale, AltScale, JsonScale;
        // Vent sliders have one extra, non-numeric stop after ten times stock.
        // Never interpret a mistyped mass as a request to disable the limit.
        internal const string UnlimitedLabel="永不超压";
        internal int NumericMax { get { return Field==MachineField.VentPressure?Max-1:Max; } }
        internal bool Unlimited(int n) { return Field==MachineField.VentPressure && n==Max; }
        const float VentLimitPosition=.90f;
        readonly int[] stops;
        readonly Func<int,int> dragStep;
        readonly int stockSnap;
        internal Option(string key,Building building,string name,string help,
               int min,int max,int stock,int example,int step,string unit,
               int scale=1,string alt=null,int altScale=1,int[] stops=null,
               bool isToggle=false,int jsonScale=1,Func<int,int> dragStep=null,int stockSnap=0)
            :this(key,building.Category,building.Icon,building.Title,help,min,max,stock,example,step,unit,
                  scale,alt,altScale,stops,isToggle,building.ExpansionOnly,jsonScale,dragStep,stockSnap,parameter:name) {
            BuildingId=building.Id;
        }
        Option(string key,string category,string icon,string name,string help,
               int min,int max,int stock,int example,int step,string unit,
               int scale=1,string alt=null,int altScale=1,int[] stops=null,
               bool isToggle=false,bool expansionOnly=false,int jsonScale=1,
               Func<int,int> dragStep=null,int stockSnap=0,bool isQuality=false,string parameter=null) {
            Category=category; Icon=icon; IsToggle=isToggle; ExpansionOnly=expansionOnly; IsQuality=isQuality;
            Key=key; Parameter=parameter??name; BuildingTitle=isQuality && isToggle?null:name;
            Help=help; Min=min; Max=max; Stock=stock; Example=example; Step=step;
            Unit=unit; Scale=scale; Alt=alt; AltScale=altScale; this.stops=stops ?? new[]{min,max};
            this.dragStep=dragStep; this.stockSnap=stockSnap; JsonScale=jsonScale;
            // Zero can be a meaningful custom value, e.g. a battery with no leakage.
            Off=isToggle && stock==1 ? 1 : min>0 || stock==0 ? 0 : min-1;
        }

        // Repeated building IDs share a card. Independent keys must remain separate.
        internal static Option[] Catalog(params Option[] options) {
            var ids=new Dictionary<string,Option>(StringComparer.Ordinal);
            foreach(var o in options) {
                if(o.Key=="Version") throw new InvalidOperationException("Version is reserved");
                if(String.IsNullOrWhiteSpace(o.Category)) throw new InvalidOperationException("Missing category for "+o.Key);
                if(o.GroupId==null) continue;
                Option first;
                if(ids.TryGetValue(o.GroupId,out first)) {
                    if(first.BuildingId!=o.BuildingId)
                        throw new InvalidOperationException("Option and building share ID "+o.GroupId);
                    if(first.Category!=o.Category || first.IsQuality!=o.IsQuality)
                        throw new InvalidOperationException("Conflicting categories for "+o.GroupId);
                } else ids.Add(o.GroupId,o);
            }
            return options;
        }

        static readonly Building ManualGenerator=new Building("ManualGenerator","人力发电机",Categories.Power);
        static readonly Building Wire=new Building("WireRefinedHighWattage","高负荷导线",Categories.Power);
        static readonly Building HeatSink=new Building("MassiveHeatSink","反熵中和器",Categories.Temperature);
        static readonly Building Reservoir=new Building("LiquidReservoir","储液库",Categories.Resources);
        static readonly Building BrainTank=new Building("MegaBrainTank","梦境合成仪",Categories.Duplicants);
        static readonly Building BatteryModule=new Building("BatteryModule","火箭电池舱",Categories.Power,true);

        static readonly Building BasicWire=new Building("Wire","电线",Categories.Power);
        static readonly Building ConductiveWire=new Building("WireRefined","导线",Categories.Power);
        static readonly Building InsulatedWire=new Building("WireRubber","绝缘导线",Categories.Power);
        static readonly Building HeavyWire=new Building("HighWattageWire","高负荷电线",Categories.Power);
        static readonly Building SmallBattery=new Building("Battery","蓄电池",Categories.Power);
        static readonly Building JumboBattery=new Building("BatteryMedium","巨型蓄电池",Categories.Power);
        static readonly Building SmartBattery=new Building("BatterySmart","智能蓄电池",Categories.Power);
        static readonly Building CoalGenerator=new Building("Generator","煤炭发电机",Categories.Power);
        static readonly Building WoodBurner=new Building("WoodGasGenerator","木材燃烧器",Categories.Power);
        static readonly Building HydrogenGenerator=new Building("HydrogenGenerator","氢气发电机",Categories.Power);
        static readonly Building GasGenerator=new Building("MethaneGenerator","天然气发电机",Categories.Power);
        static readonly Building PetroleumGenerator=new Building("PetroleumGenerator","石油发电机",Categories.Power);

        static readonly Building GasReservoir=new Building("GasReservoir","储气库",Categories.Resources);
        static readonly Building StorageLocker=new Building("StorageLocker","存储箱",Categories.Resources);
        static readonly Building StorageLockerSmart=new Building("StorageLockerSmart","智能存储箱",Categories.Resources);
        static readonly Building Refrigerator=new Building("Refrigerator","冰箱",Categories.Resources);
        static readonly Building RationBox=new Building("RationBox","口粮箱",Categories.Resources);
        static readonly Building CreatureFeeder=new Building("CreatureFeeder","小动物喂食器",Categories.Resources);
        static readonly Building SolidConduitInbox=new Building("SolidConduitInbox","运输装载器",Categories.Shipping);
        static readonly Building SolidConduitOutbox=new Building("SolidConduitOutbox","运输存放器",Categories.Shipping);

        static readonly Building Transformer=new Building("PowerTransformerSmall","变压器",Categories.Power);
        static readonly Building LargeTransformer=new Building("PowerTransformer","大型变压器",Categories.Power);
        static readonly Building AirCooler=new Building("AirConditioner","气温调节器",Categories.Temperature);
        static readonly Building LiquidCooler=new Building("LiquidConditioner","液温调节器",Categories.Temperature);
        static readonly Building Diffuser=new Building("MineralDeoxidizer","氧气扩散器",Categories.Oxygen);
        static readonly Building Electrolyzer=new Building("Electrolyzer","电解器",Categories.Oxygen);
        static readonly Building RustMachine=new Building("RustDeoxidizer","铁锈脱氧机",Categories.Oxygen);
        static readonly Building GasPump=new Building("GasPump","气泵",Categories.Plumbing);
        static readonly Building GasMiniPump=new Building("GasMiniPump","小型气泵",Categories.Plumbing);
        static readonly Building LiquidPump=new Building("LiquidPump","液泵",Categories.Plumbing);
        static readonly Building LiquidMiniPump=new Building("LiquidMiniPump","小型液泵",Categories.Plumbing);
        static readonly Building GasVent=new Building("GasVent","排气口",Categories.Plumbing);
        static readonly Building HighVent=new Building("GasVentHighPressure","高压排气口",Categories.Plumbing);
        static readonly Building LiquidVent=new Building("LiquidVent","排液口",Categories.Plumbing);
        static readonly Building GasSensor=new Building("LogicPressureSensorGas","气压传感器",Categories.Signals);
        static readonly Building LiquidSensor=new Building("LogicPressureSensorLiquid","液压传感器",Categories.Signals);
        static readonly Building GasFilter=new Building("GasFilter","气体筛选器",Categories.Plumbing);
        static readonly Building LiquidFilter=new Building("LiquidFilter","液体筛选器",Categories.Plumbing);
        static readonly Building Arm=new Building("SolidTransferArm","自动清扫器",Categories.Shipping);
        static readonly Building SolidFilter=new Building("SolidFilter","固体筛选器",Categories.Shipping);
        static readonly Building Tube=new Building("TravelTubeEntrance","运载管道入口",Categories.Duplicants);

        static readonly Building OilRefinery=new Building("OilRefinery","原油精炼器","生产");
        static readonly Building Polymerizer=new Building("Polymerizer","聚合物压塑器","生产");
        static readonly Building MetalRefinery=new Building("MetalRefinery","金属精炼器","生产");
        static readonly Building GlassForge=new Building("GlassForge","玻璃熔炉","生产");
        static readonly Building RockCrusher=new Building("RockCrusher","碎石机","生产");
        static readonly Building SuperRefinery=new Building("SupermaterialRefinery","分子熔炉","生产");
        static readonly Building Kiln=new Building("Kiln","窑炉","生产");
        static readonly Building CookingStation=new Building("CookingStation","电动烤炉","生产");
        static readonly Building GourmetStation=new Building("GourmetCookingStation","燃气灶","生产");
        static readonly Building MicrobeMusher=new Building("MicrobeMusher","食物压制器","生产");
        static readonly Building FarmStation=new Building("FarmStation","农业站",Categories.Farming);
        static readonly Building PowerStation=new Building("PowerControlStation","电控站",Categories.Power);
        static readonly Building FertilizerMaker=new Building("FertilizerMaker","肥料合成器",Categories.Farming);
        static readonly Building WaterPurifier=new Building("WaterPurifier","净水器",Categories.Plumbing);
        static readonly Building Desalinator=new Building("Desalinator","脱盐器",Categories.Plumbing);
        static readonly Building OxyliteRefinery=new Building("OxyliteRefinery","氧石精炼炉",Categories.Oxygen);

        // Saved values are one-based and append-only. Filtering for the current
        // game happens in the picker, never when reading an existing profile.
        static readonly string[,] gases={
            {"Oxygen","氧气"}, {"ContaminatedOxygen","污染氧"}, {"CarbonDioxide","二氧化碳"},
            {"Hydrogen","氢气"}, {"Methane","天然气"}, {"ChlorineGas","氯气"}, {"Steam","蒸汽"},
            {"SourGas","高硫天然气"}, {"EthanolGas","气态乙醇"}, {"MercuryGas","汞蒸气"},
            {"SulfurGas","硫蒸气"}, {"PhosphorusGas","气态磷"}, {"SaltGas","气态盐"},
            {"RockGas","气态岩"}, {"CarbonGas","气态碳"}, {"SuperCoolantGas","气态超冷"},
            {"AluminumGas","气态铝"}, {"CobaltGas","气态钴"}, {"CopperGas","气态铜"},
            {"GoldGas","气态金"}, {"IridiumGas","气态铱"}, {"IronGas","气态铁"},
            {"LeadGas","气态铅"}, {"NickelGas","气态镍"}, {"NiobiumGas","气态铌"},
            {"SteelGas","气态钢"}, {"TungstenGas","气态钨"}, {"ZincGas","气态锌"},
            {"Fallout","核尘埃"}
        };
        internal static string GasId(int n) { return n>0 && n<=gases.GetLength(0)?gases[n-1,0]:""; }
        internal static string GasName(int n) { return n>0 && n<=gases.GetLength(0)?gases[n-1,1]:""; }
        static Option HeatRate(Building b,int stock) {
            return new Option(b.Id+"HeatRateW",b,"运行产热","按原比例分配设备与环境产热，不改变产物温度",
                0,stock*2,stock,stock/2,stock<2000?25:100,"kDTU/s",1000,"DTU/s",1);
        }
        static Option FuelRate(Building b,string fuel,int stock) {
            return new Option(b.Id+"FuelRateG",b,fuel+"消耗","单独调整燃料用量，发电功率和副产物分别计算",
                1,stock*2,stock,stock/2,stock>=1000?50:5,"g/s",1,"kg/s",1000);
        }
        static Option InputRate(Building b,string element,string label,int stock,int max) {
            return new Option(b.Id+"In"+element+"G",b,label+"消耗","仅调整这种原料的消耗量，其他原料和产物分别设置",
                1,max,stock,Math.Max(1,stock/2),stock<100?1:stock<1000?5:50,"g/s",1,"kg/s",1000);
        }
        static Option OutputRate(Building b,string element,string label,int stock,int max) {
            return new Option(b.Id+"Out"+element+"G",b,label+"产量","独立调整这项产量，原料消耗与其他产物不联动",
                1,max,stock,Math.Min(stock*2,max),stock<100?1:stock<1000?5:50,"g/s",1,"kg/s",1000);
        }

        static Option PowerDraw(Building b,int watts,int min=5) {
            return new Option(b.Id+"PowerW",b,b==Refrigerator?"制冷功耗":"运行功耗",
                b==Refrigerator?"主动制冷时的用电功率，省电模式另设":"设备工作时的用电功率，仍需连接电网",
                min,watts,watts,watts/2,watts>=240?20:5,"W").For(MachineField.Watts);
        }
        static Option TransformerHeat(Building b) {
            return new Option(b.Id+"HeatW",b,"自身产热","填 0 可关闭自身产热，变压器输出功率不变",
                0,1000,1000,0,50,"DTU/s",1,"kDTU/s",1000).For(MachineField.TransformerHeat);
        }
        static Option TemperatureDrop(Building b) {
            return new Option(b.Id+"DeltaC",b,"单次降温","每次通过时降低的温度，热量仍转移给设备，注意防冻",
                1,42,14,28,1,"°C").For(MachineField.CoolingDelta);
        }
        static Option Shutoff(Building b) {
            return new Option(b.Id+"PressureG",b,"超压阈值","周围气压达到此值时暂停制氧，过高可能导致耳膜破裂",
                500,20000,1800,3000,100,"kg",1000,"g",1,new[]{500,1800,3000,5000,10000,20000})
                .For(MachineField.OxygenPressure);
        }
        static Option GasTemperature(Building b,int stock) {
            return new Option(b.Id+"MinTempC",b,"最低排气温度",
                b==Diffuser?"藻类温度较高时，氧气可能高于此值":"同时调整氧气和氢气的下限，进水较热时排气会更热",
                0,95,stock,20,1,"°C").For(MachineField.MinGasTemperature);
        }
        static Option Pump(Building b,int stock,int min,int max,int example,int step) {
            return new Option(b.Id+"RateG",b,"抽取速率","同步调整泵内缓冲量，实际流量受管道和供给限制",
                min,max,stock,example,step,"kg/s",1000,"g/s",1).For(MachineField.PumpRate);
        }
        static Option VentLimit(string key,Building b,int min,int stock,int example,int step) {
            int limit=stock*10;
            string action=b==LiquidVent?"排液":"排气";
            return new Option(key,b,"超压阈值","出口格达到阈值时停止"+action+"。最高 "+limit+" kg，再右拉为"+UnlimitedLabel,
                min,limit+1,stock,example,step,"kg",stops:new[]{min,stock,stock*2,stock*5,limit})
                .For(MachineField.VentPressure);
        }
        static readonly Building SpringGas=new Building("SpringGas","气体喷孔 · 停喷气压",Categories.Springs,icon:"GeyserGeneric_methane");
        static readonly Building SpringLiquid=new Building("SpringLiquid","液体泉与裂缝 · 停喷压力",Categories.Springs,icon:"GeyserGeneric_salt_water");
        static readonly Building SpringVolcano=new Building("SpringVolcano","火山与金属火山 · 停喷压力",Categories.Springs,icon:"GeyserGeneric_molten_gold");
        internal const string SpringTip="设置喷发口附近的基础停喷阈值（千克/格）。仅调整过的类型在分析后显示实际阈值，已计入实例修正。喷发速率和周期不变。";
        internal const string SpringPrefix="GeyserKg_";
        static Option Spring(Building group,string type,string name,int stock) {
            // Store tenths for fine control of low-pressure vents. Defaults never override a save.
            int n=stock*10;
            string help=group==SpringGas?"调高可在更高气压下继续喷气，调低则更早停喷。":
                group==SpringLiquid?"调高可在更高压力下继续喷液，调低则更早停喷。":
                type.StartsWith("molten_",StringComparison.Ordinal)?"调高可在更高压力下继续喷出熔融金属，调低则更早停喷。":
                "调高可在更高压力下继续喷出岩浆，调低则更早停喷。";
            return new Option(SpringPrefix+type,group,name,help,
                n/10,n*10,n,n*2,Math.Max(1,n/50),"kg/格",scale:10,jsonScale:10,
                stops:new[]{n/10,n/2,n,n*2,n*5,n*10}) { ParameterIcon="GeyserGeneric_"+type };
        }
        static Option SensorLimit(string key,Building b,int stock) {
            int step=stock/20;
            return new Option(key,b,"量程上限","调低量程或停用前，请先把已有传感器的阈值调回新上限以内",
                stock,stock*50,stock,stock*50,step,"kg",
                stops:new[]{stock,stock*5/2,stock*5,stock*10,stock*25,stock*50},
                dragStep:n=>step*(n<stock*5?1:n<stock*25?5:10)).For(MachineField.SensorRange);
        }

        // Plant IDs select the icon and group the two independent controls.
        static readonly Building Mealwood=new Building("BasicSingleHarvestPlant","米虱木",Categories.Farming);
        static readonly Building Blossom=new Building("PrickleFlower","毛刺花",Categories.Farming);
        static readonly Building DuskCap=new Building("MushroomPlant","夜幕菇",Categories.Farming);
        static readonly Building Wheat=new Building("ColdWheat","冰霜小麦",Categories.Farming);
        static readonly Building Pepper=new Building("SpiceVine","火椒藤",Categories.Farming);
        static readonly Building Reed=new Building("BasicFabricPlant","顶针芦苇",Categories.Farming);
        static readonly Building Lily=new Building("SwampLily","香脂百合",Categories.Farming);
        static readonly Building Waterweed=new Building("SeaLettuce","水草",Categories.Farming);
        static readonly Building Bean=new Building("BeanPlant","小吃芽",Categories.Farming);
        static readonly Building Saltvine=new Building("SaltPlant","沙盐藤",Categories.Farming);
        static readonly Building BogBucket=new Building("SwampHarvestPlant","沼浆笼",Categories.Farming,true);

        static Option Growth(Building plant,int tenths) {
            return new Option(plant.Id+"Cycles",plant,"生长时间","栽培时的基础生长时间，野生植株仍按原倍率生长",
                5,tenths*2,tenths,(tenths+1)/2,1,"周期",scale:10,jsonScale:10,
                stops:new[]{5,tenths,tenths*2});
        }
        static Option Harvest(Building plant,string product,int count,string unit="份") {
            return new Option(plant.Id+"Yield",plant,"收获数量","每次收获的"+product+"基础产量",
                1,count*10,count,count*2,1,unit);
        }

        // Key is the stable JSON name. Scale and AltScale are for display only.
        // JsonScale converts persisted numbers to integral in-memory units.
        // Saved by index. Keep existing positions stable when adding new effects.
        static readonly string[] exuberantEffects={"原版","琥珀改色","蜜桃星芒","桃花瓣","轻烟","青桃星芒"};
        // Pair the two sparkle colours in the picker without renumbering saved choices.
        static readonly int[] exuberantOrder={0,1,2,5,3,4};
        internal static int StepExuberant(int value,int direction) {
            int index=Array.IndexOf(exuberantOrder,value);
            int count=exuberantOrder.Length;
            return exuberantOrder[(index+direction+count)%count];
        }
        internal static readonly Option[] All = CompleteCatalog(
            new Option("WheelW",ManualGenerator,"发电功率","跑轮运转时的发电功率",
                400,4000,400,800,50,"W",1,"kW",1000),
            new Option("CoolingKDTU",HeatSink,"总制冷量","额定总制冷量，数值越大降温越快",
                80,41024,80,160,10,"kDTU/s",stops:new[]{80,200,500,1000,2500,5000,10000,20000,41024},
                dragStep:n=>n<1000?10:n<5000?50:100),
            new Option("WireKW",Wire,"负载上限","精炼金属导线及同档接线板的负载上限",
                50,500,50,100,5,"kW"),

            new Option("ReservoirKg",Reservoir,"储液容量","同步调整储存空间和进液上限",
                5000,20000,5000,10000,500,"t",1000,"kg",1),
            new Option("BatteryKJ",BatteryModule,"储电容量","单个电池舱的储电量",
                100,10000,100,1000,50,"kJ",1,"MJ",1000,new[]{100,250,500,1000,2000,4000,7000,10000}),
            new Option("BatteryLossJPerCycle",BatteryModule,"自放电","每周期自然损耗的电量，填 0 可关闭损耗",
                0,240000,400,0,10,"J/周期",1,"J/s",600,new[]{0,100,200,300,400,600,1000,5000,24000,240000},
                dragStep:n=>n<=1000?10:n<=5000?100:1000),

            new Option("MiningPercent",Categories.Resources,"icon_action_dig","挖掘掉落",MiningHint(50),
                50,1000,50,100,5,"%",stops:new[]{50,75,100,150,200,300,500,750,1000},parameter:"掉落比例"),
            new Option("JoyPercent",Categories.Duplicants,"crew_state_happy","喜悦反应","士气溢出 20 点时，每周期的预计触发概率",
                1,10000,488,2000,100,"%",100,jsonScale:100,dragStep:n=>n<1000?10:50,stockSnap:30,parameter:"触发概率"),
            new Option("KeepJournals",BrainTank,"保留日志","启动仍需收集 25 本梦境日志，运行期间不再扣除",
                0,1,0,1,1,"",isToggle:true),

            new Option("TranslationFix",Categories.Text,"","翻译修正","修正游戏与模组文字。简体中文下补译已适配的模组，英文下只校正英文。",
                0,1,0,1,1,"",isToggle:true,isQuality:true),

            new Option("BasicWireKW",BasicWire,"负载上限","普通电线及同档电线桥的负载上限",
                1,10,1,2,1,"kW"),
            new Option("ConductiveWireKW",ConductiveWire,"负载上限","导线及同档导线桥的负载上限",
                2,20,2,4,1,"kW"),
            new Option("InsulatedWireKW",InsulatedWire,"负载上限","绝缘导线及同档导线桥的负载上限",
                4,40,4,8,1,"kW"),
            new Option("HeavyWireKW",HeavyWire,"负载上限","高负荷电线及同档接线板的负载上限",
                20,200,20,40,5,"kW"),
            new Option("SmallBatteryKJ",SmallBattery,"储电容量","单个蓄电池的最大储电量",
                10,500,10,20,5,"kJ",1,"MJ",1000,new[]{10,20,50,100,200,500}),
            new Option("SmallBatteryLossJPerCycle",SmallBattery,"自放电","每周期自然损耗的电量，填 0 可关闭损耗",
                0,10000,1000,0,10,"J/周期",1,"J/s",600,new[]{0,200,500,1000,2000,5000,10000}),
            new Option("JumboBatteryKJ",JumboBattery,"储电容量","单个巨型蓄电池的最大储电量",
                40,2000,40,80,10,"kJ",1,"MJ",1000,new[]{40,80,200,400,800,2000}),
            new Option("JumboBatteryLossJPerCycle",JumboBattery,"自放电","每周期自然损耗的电量，填 0 可关闭损耗",
                0,20000,2000,0,10,"J/周期",1,"J/s",600,new[]{0,400,1000,2000,4000,10000,20000}),
            new Option("SmartBatteryKJ",SmartBattery,"储电容量","增加储电量，自动化阈值仍按百分比计算",
                20,1000,20,40,5,"kJ",1,"MJ",1000,new[]{20,40,100,200,400,1000}),
            new Option("SmartBatteryLossJPerCycle",SmartBattery,"自放电","每周期自然损耗的电量，填 0 可关闭损耗",
                0,4000,400,0,10,"J/周期",1,"J/s",600,new[]{0,100,200,400,800,2000,4000}),
            new Option("CoalGeneratorW",CoalGenerator,"发电功率","每秒耗煤量和二氧化碳排放量保持不变",
                600,6000,600,1200,50,"W",1,"kW",1000),
            new Option("WoodBurnerW",WoodBurner,"发电功率","每秒木材消耗和二氧化碳排放量保持不变",
                300,3000,300,600,50,"W",1,"kW",1000),
            new Option("HydrogenGeneratorW",HydrogenGenerator,"发电功率","每秒氢气消耗量保持不变",
                800,8000,800,1600,50,"W",1,"kW",1000),
            new Option("GasGeneratorW",GasGenerator,"发电功率","每秒天然气消耗量和副产物产量保持不变",
                800,8000,800,1600,50,"W",1,"kW",1000),
            new Option("PetroleumGeneratorW",PetroleumGenerator,"发电功率","每秒燃料消耗量和副产物产量保持不变",
                2000,20000,2000,4000,100,"W",1,"kW",1000),

            new Option("GasReservoirKg",GasReservoir,"储气容量","同步调整储存空间和进气上限",
                1000,20000,1000,5000,100,"t",1000,"kg",1,new[]{1000,2000,3000,5000,10000,15000,20000}),
            new Option("StorageLockerKg",StorageLocker,"存储容量","提高容量上限，保留单个箱子的限额",
                20000,200000,20000,40000,1000,"t",1000,"kg",1),
            new Option("StorageLockerSmartKg",StorageLockerSmart,"存储容量","保留已设置的限额和自动化逻辑",
                20000,200000,20000,40000,1000,"t",1000,"kg",1),
            new Option("RefrigeratorKg",Refrigerator,"冷藏容量","提高可冷藏的食物总重，保留已设限额",
                100,2000,100,500,10,"kg",1,"t",1000),
            new Option("RationBoxKg",RationBox,"存储容量","提高可存放的食物总重，保留已设限额",
                150,3000,150,600,10,"kg",1,"t",1000),
            new Option("CreatureFeederKg",CreatureFeeder,"饲料容量","提高单个喂食器的储量，保留已设限额",
                2000,20000,2000,5000,100,"t",1000,"kg",1),
            new Option("SolidConduitInboxKg",SolidConduitInbox,"装载容量","等待装上运输轨道的物资总重上限",
                1000,20000,1000,5000,100,"t",1000,"kg",1),
            new Option("SolidConduitOutboxKg",SolidConduitOutbox,"接收容量","从运输轨道接收后可暂存的物资总重",
                100,10000,100,1000,20,"kg",1,"t",1000,new[]{100,200,500,1000,2000,5000,10000}),

            Growth(Mealwood,30), Harvest(Mealwood,"米虱",1),
            Growth(Blossom,60), Harvest(Blossom,"毛刺浆果",1),
            Growth(DuskCap,75), Harvest(DuskCap,"蘑菇",1),
            Growth(Wheat,180), Harvest(Wheat,"冰霜麦粒",18,"粒"),
            Growth(Pepper,80), Harvest(Pepper,"火椒粒",4,"粒"),
            Growth(Reed,20), Harvest(Reed,"芦苇纤维",1,"单位"),
            Growth(Lily,120), Harvest(Lily,"香脂百合花",2,"朵"),
            Growth(Waterweed,120), Harvest(Waterweed,"海生菜",12),
            Growth(Bean,210), Harvest(Bean,"小吃豆",12,"粒"),
            Growth(Saltvine,60), Harvest(Saltvine,"盐",65,"kg"),
            Growth(BogBucket,66), Harvest(BogBucket,"沼浆果冻",1),

            TransformerHeat(Transformer), TransformerHeat(LargeTransformer),
            TemperatureDrop(LiquidCooler), PowerDraw(LiquidCooler,1200,20),
            TemperatureDrop(AirCooler), PowerDraw(AirCooler,240),
            PowerDraw(Refrigerator,120,20),
            new Option("RefrigeratorSaverW",Refrigerator,"省电功耗","冷藏完成后维持低温时的用电功率",
                1,20,20,10,1,"W").For(MachineField.SaverWatts),

            new Option("CarryKg",Categories.Duplicants,"icon_action_sweep","复制人搬运","普通与仿生复制人的基础负重，力量和技能加成另算",
                200,2000,200,400,50,"kg",parameter:"基础搬运量"),
            new Option("TubeLaunchKJ",Tube,"单次耗电","每名复制人发射一次消耗的电量",
                1,10,10,5,1,"kJ").For(MachineField.LaunchCost),
            new Option("TubeChargeKJ",Tube,"蓄电上限","单个入口可预先储备的电量",
                40,400,40,80,10,"kJ").For(MachineField.TubeCharge),

            new Option("DiffuserOutputG",Diffuser,"产氧速率","只调整氧气产量，藻类消耗可单独设置",
                100,2000,500,1000,50,"g/s",1,"kg/s",1000).For(MachineField.OxygenRate),
            GasTemperature(Diffuser,30), Shutoff(Diffuser), PowerDraw(Diffuser,120),
            new Option("DiffuserHeatW",Diffuser,"总产热","自身与环境产热按原比例调整，填 0 可关闭产热",
                0,1500,1500,0,50,"DTU/s",1,"kDTU/s",1000).For(MachineField.DiffuserHeat),
            GasTemperature(Electrolyzer,70), Shutoff(Electrolyzer), PowerDraw(Electrolyzer,120),
            Shutoff(RustMachine), PowerDraw(RustMachine,60),

            Pump(GasPump,500,50,1000,1000,50), PowerDraw(GasPump,240),
            Pump(GasMiniPump,50,10,500,100,10), PowerDraw(GasMiniPump,60),
            Pump(LiquidPump,10000,500,10000,5000,500), PowerDraw(LiquidPump,240),
            Pump(LiquidMiniPump,1000,100,10000,2000,100), PowerDraw(LiquidMiniPump,60),
            VentLimit("GasVentKg",GasVent,1,2,4,1),
            VentLimit("HighVentKg",HighVent,2,20,40,1),
            VentLimit("LiquidVentKg",LiquidVent,100,1000,1500,50),
            SensorLimit("GasSensorMaxKg",GasSensor,20),
            SensorLimit("LiquidSensorMaxKg",LiquidSensor,2000),
            PowerDraw(GasFilter,120), PowerDraw(LiquidFilter,120),

            PowerDraw(SolidConduitInbox,120),
            new Option("SweeperRange",Arm,"拾取半径","同步调整实际范围和建造预览，仍受障碍物阻挡",
                4,8,4,6,1,"格").For(MachineField.ArmRange),
            PowerDraw(Arm,120), PowerDraw(SolidFilter,120),

            new Option("DreamGasType",BrainTank,"输入气体","向进气管输送所选气体，改变气体前先排空管道",
                1,gases.GetLength(0),1,3,1,""),
            new Option("DreamGasRateG",BrainTank,"气体供应","气体消耗按所选流量计算，切换气体前请先排空管道",
                1,1000,500,100,10,"g/s",1,"kg/s",1000),
            new Option("DreamJournalsPerCycle",BrainTank,"梦境日志","每个运行周期的日志消耗量，开启「保留日志」后暂停扣除",
                1,25,10,1,1,"本/周期"),
            new Option("FarmStationSeconds",FarmStation,"微肥制作时间","制作一份微肥的基础工时，农业属性加成另算",
                1,120,15,8,1,"秒"),
            new Option("PowerControlStationSeconds",PowerStation,"微芯片制作时间","制作一枚微芯片的基础工时，机械属性加成另算",
                1,600,160,80,5,"秒"),
            FuelRate(CoalGenerator,"煤炭",1000), HeatRate(CoalGenerator,9000),
            FuelRate(WoodBurner,"木材",1200), HeatRate(WoodBurner,9000),
            FuelRate(HydrogenGenerator,"氢气",100), HeatRate(HydrogenGenerator,4000),
            FuelRate(GasGenerator,"天然气",90), HeatRate(GasGenerator,10000),
            FuelRate(PetroleumGenerator,"燃料",2000), HeatRate(PetroleumGenerator,20000),

            InputRate(Diffuser,"Algae","藻类",550,1100),
            InputRate(Electrolyzer,"Water","水",1000,5000),
            OutputRate(Electrolyzer,"Oxygen","氧气",888,4000),
            OutputRate(Electrolyzer,"Hydrogen","氢气",112,1000), HeatRate(Electrolyzer,1250),
            InputRate(RustMachine,"Rust","铁锈",750,1500), InputRate(RustMachine,"Salt","盐",250,500),
            OutputRate(RustMachine,"Oxygen","氧气",570,2000), OutputRate(RustMachine,"ChlorineGas","氯气",30,300),
            OutputRate(RustMachine,"IronOre","铁矿",400,1500), HeatRate(RustMachine,1125),
            PowerDraw(OxyliteRefinery,1200,20), HeatRate(OxyliteRefinery,12000),
            InputRate(OxyliteRefinery,"Oxygen","氧气",600,1000), InputRate(OxyliteRefinery,"Gold","金",3,30),
            OutputRate(OxyliteRefinery,"OxyRock","氧石",600,1200),

            PowerDraw(WaterPurifier,120), HeatRate(WaterPurifier,4000),
            InputRate(WaterPurifier,"Filter","过滤介质",1000,2000), InputRate(WaterPurifier,"DirtyWater","污染水",5000,10000),
            OutputRate(WaterPurifier,"Water","水",5000,10000), OutputRate(WaterPurifier,"ToxicSand","污染土",200,500),
            PowerDraw(Desalinator,480), HeatRate(Desalinator,8000),
            PowerDraw(FertilizerMaker,120), HeatRate(FertilizerMaker,3000),
            InputRate(FertilizerMaker,"DirtyWater","污染水",39,100), InputRate(FertilizerMaker,"Dirt","泥土",65,130),
            InputRate(FertilizerMaker,"Phosphorite","磷矿",26,52), OutputRate(FertilizerMaker,"Fertilizer","肥料",120,360),

            PowerDraw(OilRefinery,480), HeatRate(OilRefinery,10000),
            InputRate(OilRefinery,"CrudeOil","原油",10000,10000), OutputRate(OilRefinery,"Petroleum","石油",5000,10000),
            OutputRate(OilRefinery,"Methane","天然气",90,500),
            PowerDraw(Polymerizer,240), HeatRate(Polymerizer,32500),
            OutputRate(Polymerizer,"Polypropylene","塑料",500,2000),
            PowerDraw(MetalRefinery,1200,20), HeatRate(MetalRefinery,16000),
            PowerDraw(GlassForge,1200,20), HeatRate(GlassForge,16000),
            PowerDraw(RockCrusher,240), HeatRate(RockCrusher,16000),
            PowerDraw(SuperRefinery,1600,20), HeatRate(SuperRefinery,16000), HeatRate(Kiln,20000),
            PowerDraw(MicrobeMusher,240), HeatRate(MicrobeMusher,2500),
            PowerDraw(CookingStation,60), HeatRate(CookingStation,4500),
            PowerDraw(GourmetStation,240), HeatRate(GourmetStation,9000),
            InputRate(GourmetStation,"Methane","天然气",100,500), OutputRate(GourmetStation,"CarbonDioxide","二氧化碳",25,250),

            Feature("StationOrders","生产","自定微肥和微芯片订单","在农业站和电控站指定份数或无限生产。启用后需手动下单。"),
            Feature("StationInventory","生产","核对微芯片库存","资源栏和制作配方按可达物品统计微芯片与微肥，区分预留数量。"),

            new Option("MutantSeedHarvest",Categories.Seeds,"","变异种子可收获","每次收获变异作物时，有机会额外获得 1 粒与母株变异相同的种子。",
                0,1,0,1,1,"",isToggle:true,expansionOnly:true,isQuality:true),
            new Option("MutantSeedChancePercent",Categories.Seeds,"","变异种子收获几率","开启「变异种子可收获」后生效，可提前设置。",
                0,10000,1000,2500,100,"%",scale:100,jsonScale:100,expansionOnly:true,isQuality:true,parameter:"基础几率"),
            new Option("MutantSeedAgriculture",Categories.Seeds,"","受农业属性影响","沿用普通种子的农业加成，原版每点增加 3.3 个百分点，最高 100%。",
                0,1,0,1,1,"",isToggle:true,expansionOnly:true,isQuality:true),
            new Option("ExuberantNaturalColor",Categories.Seeds,"","恢复旺盛作物原色","仅去除旺盛对果实等部位的染色，保留飘动特效和变异属性。",
                0,1,0,1,1,"",isToggle:true,expansionOnly:true,isQuality:true),
            new Option("ExuberantEffect",Categories.Seeds,"","旺盛变异","左右切换飘动特效，保存并重启游戏后生效。",
                0,exuberantEffects.Length-1,0,4,1,"",expansionOnly:true,isQuality:true,parameter:"旺盛变异特效"),
            new Option("ItemWeights",Categories.Text,"","按件物品显示重量","保留件数，补充总重和每件重量。合并卡片按实际物品合计。",
                0,1,0,1,1,"",isToggle:true,isQuality:true),
            Feature("FacadeDefaults",Categories.General,"记住建筑默认外观","建造预览可设置默认蓝图。复制建筑时优先沿用原外观。"),
            Feature("LockMaterials",Categories.General,"记住默认建材","按建筑保存选材偏好，下次从建造菜单打开时沿用。"),
            Feature("BuildPinyin",Categories.General,"建造模糊搜索","支持中文别名、英文、拼音和首字母。如 zndc 可查智能蓄电池。"),

            Feature("CopyRebuild",Categories.General,"复制安排重建","从已安排重建的建筑复制设置时，对框选的同类建筑安排重建。"),
            new Option("CopyFacade",Categories.General,"","复制设置同步外观","复制设置时，同时应用来源建筑的外观蓝图。默认开启。",0,1,1,0,1,"",isToggle:true,isQuality:true),
            Feature("NaturalSeeds",Categories.Seeds,"自然植株","在耕牧菜单按植株蓝图安排野生种植。种子送达后直接种下，无需施工。"),
            Feature("NaturalTile",Categories.General,"自然土块","在基地菜单选材铺设自然地形，完工后可挖掘。"),
            TerrainMass("NaturalTileKg","自然土块默认质量",2000,1250),
            Feature("NaturalWall",Categories.General,"自然背景墙","在基地菜单选材修补天然背景，保留前景空间。"),
            TerrainMass("NaturalWallKg","自然背景墙默认质量",250,50),
            Feature("FallingSand",Categories.General,"坠落物补挖","复制人挖掘引发沙、雪等坠落时，按原优先级在落点补挖。"),
            Feature("DigBothLayers",Categories.General,"一次挖掉地块和背景墙","挖掘时同时勾选“格子”和“天然背景墙”，一次框选即可依次挖掉两层。"),
            Feature("NeuralVacillator","复制人","神经振荡选择","振荡完成后暂停游戏，可指定或随机获得新特质，确认后恢复原状态。"),
            Feature("BulkHideIcons",Categories.General,"批量隐藏图标","配合「批量操作工具」和「隐藏提示」模组，框选多座建筑即可隐藏图标。"),
            Feature("FastHome",Categories.Graphics,"快速返回打印舱","按返回打印舱快捷键时，使用书签跳转的镜头速度。"),
            new Option("ReturnSeconds",Categories.Graphics,"icon_category_base","镜头返回按钮","原版自动定位后的返回按钮保留时长。不会添加手动书签返回。",1,60,10,30,1,"秒",isQuality:true,parameter:"保留时间"),
            Feature("CritterHunger","概览","去除小动物饥饿提醒","仅隐藏左侧通知，保留小动物的饥饿状态和复制人的饥饿警报。"),
            Feature("NearIdle","复制人","空闲时就近走动","优先在附近舒适的位置走动，紧急归还气压服和避险照常。"),
            new Option("SuitReturnSeconds","复制人","SuitLocker","空闲时归还气压服","开启「空闲时就近走动」后按游戏时间计时。设为 0 秒可取消等待。",
                0,60,6,15,1,"秒",isQuality:true,parameter:"空闲等待时间"),
            Feature("PillAnimation","复制人","修正服药动画","服用药丸时使用一次连续的服药动作。"),
            new Option("RadiationThreshold",Categories.Duplicants,"","减少辐射不适动画","调高后，复制人更少因辐射停下做动作。辐射剂量和辐射病照常计算。",
                133,1200,133,480,1,"Rad",expansionOnly:true,isQuality:true,parameter:"触发动画的吸收速率"),
            Feature("PodGoals",Categories.General,"打印舱目标列表","固定目标列表高度，滚动查看全部目标和进度。"),
            Feature("RenameWorld","航天","星球改名","为已发现的星球设置名称，随当前存档保存。"),
            Feature("DietScroll","复制人","饮食表保持滚动位置","刷新饮食表后尽量保持原来的食物列。"),
            Feature("StaffSize","复制人","状态和饮食面板自适应","按名单调整面板高度，名单过长时可上下滚动。"),
            Feature("RoomReasons","概览","房间类型变化原因","在房间概览查看房型条件与优先关系。"),
            Feature("AutoCompost",Categories.Seeds,"按种类持续堆肥","在堆肥堆选择自动收料种类，初始不选。"),
            Feature("EmptyBottles",Categories.General,"批量清空地面液瓶","按液体种类框选，确认瓶数和质量后再清空。"),

            Feature("RailDirection","概览","轨道实际运输方向","在运输概览中选择「管道流向」，用原版绿色箭头显示运输轨道上货物的行进方向。"),
            Feature("RailCargoVisibility","概览","修复轨道货物穿墙显示","读档后，堵在轨道上的货物不再透过墙壁或建筑显示。运输概览仍可查看。"),
            Feature("ParticleInjury","概览","高能粒子击伤提醒","复制人受伤时可点击定位，短时间内合并同一人的提醒。"),

            new Option("LiquidAppearance",Categories.Graphics,"","液体外观","只列出 U58 已有且材质发生变化的液体，无需旧版文件。",
                0,1,0,1,1,"",isToggle:true,isQuality:true),
            Feature("WallHidesUtilities",Categories.Graphics,"干板墙","遮住干板墙后的管道、线缆和运输轨道。对应概览仍可查看。"),
            Feature("PlateHidesUtilities",Categories.Graphics,"变温板","遮住变温板后的管道、线缆和运输轨道。对应概览仍可查看。"),
            Feature("GlassHidesUtilities",Categories.Graphics,"玻璃背景墙","遮住玻璃背景墙后的管道、线缆和运输轨道。对应概览仍可查看。"),
            new Option("NightLightPercent",Categories.Graphics,"icon_category_base","夜间画面亮度","减轻夜间色调，不改变实际照度。100% 时沿用白天色调。",
                0,100,0,50,5,"%",isQuality:true,parameter:"减弱变暗"),
            new Option("LampGlarePercent",Categories.Graphics,"icon_category_base","减轻灯具眩光","仅减弱建筑灯光的视觉光晕，不改变照明范围与勒克斯。",
                0,100,0,50,5,"%",isQuality:true,parameter:"减弱光晕"),
            Feature("EngineIcons","航天","星图显示火箭引擎","在星图上直接辨认火箭所用的引擎。"),
            Feature("LocateHijack",Categories.General,"从打印舱定位截能仪","故事激活时可从候选页查看截能仪位置。"),
            Feature("ReturnBed","航天","返航找回原床","仅在原床空闲且复制人未获新床时重新指派。"),
            Feature("BlockedLaunch","航天","定位发射阻挡","点击受阻提示查看本体火箭发射通道中的阻挡格。"),
            Feature("UnloadArtifacts","航天","返航集中卸工艺品","落地后确认并批量下达卸载工艺品的命令。"),
            new Option("NoDreamGas",BrainTank,"不消耗气体","无需连接进气管，也不再消耗气体",
                0,1,0,1,1,"",isToggle:true),

            new Option("DragKeepVisible",Categories.General,"","框选尺寸留在屏内","拖动选框时，宽、高和格数始终显示在屏幕内。",
                0,1,1,0,1,"",isToggle:true,isQuality:true),
            Feature("DragRoomArea",Categories.General,"显示可用房间面积","在鼠标旁的工具提示中显示框内可用格数。"),
            new Option("DragFontPercent",Categories.General,"","框选辅助","以原版字号为基准",
                75,200,100,125,5,"%",isQuality:true,parameter:"尺寸字号"),
            Feature("DragTextContrast",Categories.General,"锁定文字颜色","关闭时，尺寸和总格数跟随选框变色。开启后默认白色。"),
            // Reserve zero for each tool's original tint. Black is 1 and white is 0x1000000.
            new Option("DragTextRGB",Categories.General,"","框选辅助","点选色块或输入六位色码",
                1,0x1000000,0x1000000,0xFFCE54+1,1,"",isQuality:true,parameter:"文字颜色"),
            new Option("DragTintRGB",Categories.General,"","框选辅助","点选色块或输入六位色码",
                0,0x1000000,0,0x58D4FF+1,1,"",isQuality:true,parameter:"选框颜色"),
            Feature("DragEdgePan",Categories.General,"贴边自动移镜","拖动选框时，将鼠标移到屏幕边缘可继续向外框选。"),
            new Option("DragEdgeRange",Categories.General,"","框选辅助","按屏幕宽高分别计算边缘范围",
                1,10,3,5,1,"%",isQuality:true,parameter:"贴边触发范围"),
            new Option("DragEdgeSpeed",Categories.General,"","框选辅助","以键盘移镜速度为基准",
                25,200,100,150,5,"%",isQuality:true,parameter:"贴边移镜速度"),
            Feature("BuildFavorites",Categories.General,"常用建筑收藏","收藏栏固定在建造菜单底部，每页 5 个，最多 2 页，跨存档保留。"),
            Feature("RememberToolFilters",Categories.General,"记住工具筛选","分别记住挖掘和拆除筛选，重启后保留。"),
            Feature("WireLocator","概览","定位电路薄弱处","选中混接电路上的线或桥，逐处定位额定功率最低的部件。"),
            Feature("FilterOutlets","概览","筛选器出口标注","在通风或水管概览中选中筛选器，查看两个出口的物质。"),
            Feature("HighGasOverlay","概览","高压气体概览","在氧气概览勾选「高压气体」，绿色虚线圈出每格超过 4 千克的区域。"),
            Feature("CritterSpecies",Categories.Seeds,"小动物传感器物种筛选","在传感器侧栏分别勾选成体、幼体和蛋。默认全选。"),
            Feature("LoaderRedStop","生产","运输装载器红灯停止收货","红色信号时停止接收新物料，保留仓内物料。"),
            Feature("RefineryForecast","生产","精炼器出液预估","在金属精炼器配方中估算冷却液出液温度和相变风险。"),
            Feature("RailGunReturn",Categories.Space,"星际发射器退料","确认后取回发射器中尚未发射的物料。"),
            Feature("CargoReasons",Categories.Space,"火箭装卸诊断","查看端口和货舱的筛选、余量与装卸限制。"),
            Spring(SpringGas,"steam","低温蒸汽喷孔",5),
            Spring(SpringGas,"hot_steam","蒸汽喷孔",5),
            Spring(SpringGas,"hot_hydrogen","氢气喷孔",5),
            Spring(SpringGas,"methane","天然气喷孔",5),
            Spring(SpringGas,"hot_co2","二氧化碳喷孔",5),
            Spring(SpringGas,"chlorine_gas","氯气喷孔",5),
            Spring(SpringGas,"chlorine_gas_cool","低温氯气喷孔",5),
            Spring(SpringGas,"hot_po2","高温污氧喷孔",5),
            Spring(SpringGas,"slimy_po2","含菌污氧喷孔",5),
            Spring(SpringLiquid,"hot_water","清水泉",500),
            Spring(SpringLiquid,"salt_water","盐水泉",500),
            Spring(SpringLiquid,"filthy_water","污水泉",500),
            Spring(SpringLiquid,"slush_water","低温泥浆泉",500),
            Spring(SpringLiquid,"slush_salt_water","低温盐泥泉",500),
            Spring(SpringLiquid,"murky_brine","污染浓盐泉",500),
            Spring(SpringLiquid,"liquid_sulfur","液硫泉",500),
            Spring(SpringLiquid,"liquid_co2","二氧化碳泉",50),
            Spring(SpringLiquid,"oil_drip","渗油裂缝",50),
            Spring(SpringVolcano,"big_volcano","火山",150),
            Spring(SpringVolcano,"small_volcano","小型火山",150),
            Spring(SpringVolcano,"molten_gold","金火山",150),
            Spring(SpringVolcano,"molten_iron","铁火山",150),
            Spring(SpringVolcano,"molten_copper","铜火山",150),
            Spring(SpringVolcano,"molten_aluminum","铝火山",150),
            Spring(SpringVolcano,"molten_tungsten","钨火山",150),
            Spring(SpringVolcano,"molten_niobium","铌火山",150),
            Spring(SpringVolcano,"molten_cobalt","钴火山",150)
        );
        // Rates use hundredths of a gram so the gas generator can run at
        // half fuel with exact 33.75 g/s and 11.25 g/s outputs.
        static Option GeneratorByproduct(Building b,string element,string label,int stock) {
            return new Option(b.Id+element+"G",b,label+"排量","手动指定时优先用此值，原有排放位置和最低温度不变",
                1,stock*2,stock,stock/2,stock>=50000?500:25,"g/s",scale:100,jsonScale:100);
        }
        static Option LinkByproducts(Building b) {
            return new Option(b.Id+"LinkOutputs",b,"副产物随燃料","未单独修改的副产物按燃料用量等比变化，发电功率不变",
                0,1,0,1,1,"",isToggle:true);
        }
        internal static Option[] PowerOptions() {
            return new[] {
                new Option("PowerTransformerSmallOutputW",Transformer,"输出功率上限","同步调整内部蓄电和充电功率，原有电线仍可能过载",
                    500,10000,1000,2000,100,"W",1,"kW",1000),
                new Option("PowerTransformerOutputW",LargeTransformer,"输出功率上限","同步调整内部蓄电和充电功率，原有电线仍可能过载",
                    500,40000,4000,8000,500,"W",1,"kW",1000),
                LinkByproducts(CoalGenerator),
                GeneratorByproduct(CoalGenerator,"CarbonDioxide","二氧化碳",2000),
                LinkByproducts(WoodBurner),
                GeneratorByproduct(WoodBurner,"CarbonDioxide","二氧化碳",17000),
                LinkByproducts(GasGenerator),
                GeneratorByproduct(GasGenerator,"CarbonDioxide","二氧化碳",2250),
                GeneratorByproduct(GasGenerator,"DirtyWater","污染水",6750),
                LinkByproducts(PetroleumGenerator),
                GeneratorByproduct(PetroleumGenerator,"CarbonDioxide","二氧化碳",50000),
                GeneratorByproduct(PetroleumGenerator,"DirtyWater","污染水",75000),
                new Option("MassiveHeatSinkHydrogenG",HeatSink,"氢气消耗","保留断氢和过冷停机，耗氢与总制冷量分别设置",
                    1,50,10,5,1,"g/s"),
                new Option("LogicGateFilterMaxSeconds",new Building("LogicGateFILTER","过滤门",Categories.Signals),
                    "延时上限","绿信号持续后才开通。调低上限前先将已有门调回范围内",
                    200,1200,200,600,10,"秒"),
                new Option("LogicGateBufferMaxSeconds",new Building("LogicGateBUFFER","缓冲门",Categories.Signals),
                    "延时上限","绿信号结束后延迟关断。调低上限前先将已有门调回范围内",
                    200,1200,200,1200,10,"秒")
            };
        }
        static Option RecipeTime(Building b) {
            return new Option(b.Id+"RecipeTimePercent",b,"配方耗时倍率","单台设备专属配方的基础耗时，技能加成另算",
                25,400,100,50,5,"%",stops:new[]{25,50,75,100,150,200,300,400});
        }
        internal static Option[] FactoryOptions() {
            var purifier=new Building("AirFilter","空气净化器",Categories.Oxygen);
            return new Option[] {
                new Option("AirFilterThroughputPercent",purifier,"净化处理量","按比例调整污染氧、过滤介质、氧气和粘土，进气范围不变",
                    50,200,100,200,5,"%"),
                new Option("AirFilterMediumKg",purifier,"过滤介质基准消耗","处理量为 100% 时，每周期满负荷消耗的过滤介质",
                    10,1600,800,400,10,"kg/周期",scale:10,jsonScale:10),
                new Option("AirFilterOxygenKg",purifier,"氧气基准产量","处理量为 100% 时，每周期满负荷产生的氧气",
                    10,1080,540,810,10,"kg/周期",scale:10,jsonScale:10),
                new Option("AirFilterClayKg",purifier,"粘土基准产量","处理量为 100% 时，每周期满负荷产生的粘土",
                    10,1720,860,430,10,"kg/周期",scale:10,jsonScale:10),
                new Option("AirFilterPowerW",purifier,"运行功耗","净化污染氧时的用电功率，仍需连接电网",
                    1,10,5,2,1,"W").For(MachineField.Watts),
                HeatRate(purifier,625),
                new Option("DesalinatorSaltWaterPercent",Desalinator,"盐水处理量","按原比例调整盐水消耗、水和盐的产量",
                    50,200,100,200,5,"%"),
                new Option("DesalinatorBrinePercent",Desalinator,"浓盐水处理量","按原比例调整浓盐水消耗、水和盐的产量",
                    50,200,100,150,5,"%"),
                new Option("DesalinatorMurkyBrinePercent",Desalinator,"污染浓盐水处理量","按原比例调整污染浓盐水消耗、污染水和盐的产量",
                    50,200,100,50,5,"%"),
                RecipeTime(MetalRefinery), RecipeTime(GlassForge), RecipeTime(RockCrusher),
                RecipeTime(Kiln), RecipeTime(SuperRefinery),
                new Option("PolymerizerFeedKg",Polymerizer,"塑料单体消耗","每周期满负荷消耗的塑料单体，如石油。塑料和副产物另设",
                    25,1000,500,1000,5,"kg/周期"),
                new Option("PolymerizerSteamKg",Polymerizer,"蒸汽产量","每周期满负荷产生的蒸汽总量，随塑料落料排放",
                    1,200,50,100,5,"kg/周期",scale:10,jsonScale:10),
                new Option("PolymerizerCO2Kg",Polymerizer,"二氧化碳产量","每周期满负荷送入排气管的二氧化碳总量",
                    1,200,50,100,5,"kg/周期",scale:10,jsonScale:10)
            };
        }
        // Rates use tenths of a kg per cycle. A plant only exposes supplies that it consumes.
        static Option PlantSupply(Building plant,string material,string label,int kg) {
            return new Option(plant.Id+"Supply"+material,plant,label,
                "栽培时每周期的基础用量，保持每茬投入时按原版生长时间换算",
                1,kg*20,kg*10,kg*5,kg<5?1:kg<50?5:10,"kg/周期",scale:10,jsonScale:10,
                stops:new[]{1,kg*5,kg*10,kg*20});
        }
        static Option KeepPlantCost(Building plant) {
            return new Option(plant.Id+"KeepCropCost",plant,"保持每茬投入",
                "生长时间改变时，按原版周期数与上方基础用量维持每茬总量",
                0,1,0,1,1,"",isToggle:true);
        }
        internal static Option[] FarmingOptions() {
            var hatch=new Building("Hatch","好吃哈奇","畜牧");
            return new[] {
                PlantSupply(Mealwood,"Dirt","施肥 · 泥土",10), KeepPlantCost(Mealwood),
                PlantSupply(Blossom,"Water","灌溉 · 水",20), KeepPlantCost(Blossom),
                PlantSupply(DuskCap,"SlimeMold","施肥 · 菌泥",4), KeepPlantCost(DuskCap),
                PlantSupply(Wheat,"Water","灌溉 · 水",20), PlantSupply(Wheat,"Dirt","施肥 · 泥土",5), KeepPlantCost(Wheat),
                PlantSupply(Pepper,"DirtyWater","灌溉 · 污染水",35), PlantSupply(Pepper,"Phosphorite","施肥 · 磷矿",1), KeepPlantCost(Pepper),
                PlantSupply(Reed,"DirtyWater","灌溉 · 污染水",160), KeepPlantCost(Reed),
                PlantSupply(Waterweed,"SaltWater","灌溉 · 盐水",20), KeepPlantCost(Waterweed),
                PlantSupply(Bean,"Ethanol","灌溉 · 乙醇",20), PlantSupply(Bean,"Dirt","施肥 · 泥土",5), KeepPlantCost(Bean),
                PlantSupply(Saltvine,"Sand","施肥 · 沙子",7), KeepPlantCost(Saltvine),
                PlantSupply(BogBucket,"DirtyWater","灌溉 · 污染水",40), KeepPlantCost(BogBucket),
                new Option("HatchMineralKg",hatch,"矿物食量","普通成年好吃哈奇以矿物维持基础代谢的用量，进食频率仍受状态影响",
                    35,280,140,70,5,"kg/周期",stops:new[]{35,70,140,210,280}),
                new Option("HatchCoalPercent",hatch,"矿物转煤率","只调整普通成年好吃哈奇的矿物食谱，不影响食物和其他变种",
                    1,100,50,75,1,"%")
            };
        }
        static Option[] CompleteCatalog(params Option[] original) {
            var result=new List<Option>(original);
            result.AddRange(PowerOptions());
            result.AddRange(FactoryOptions());
            result.AddRange(FarmingOptions());
            RanchCatalog.AddTo(result);
            result.Add(new Option("OutboxLocalLimit",SolidConduitOutbox,"按台限量",
                "选中存放器可调接收上限。放不下整包时货物留在轨道上",
                0,1,0,1,1,"",isToggle:true));
            result.Add(new Option("OutboxLastPacket",SolidConduitOutbox,"允许末包超额",
                "需开启按台限量。剩余空间大于零时允许最后一包越过限额",
                0,1,0,1,1,"",isToggle:true));
            result.Add(new Option("AutoMinerUranium",new Building("AutoMiner","自动采矿机",Categories.Resources),
                "额外开采铀矿","包括天然和流星沉积的铀矿，不放宽其他矿物的硬度限制",
                0,1,0,1,1,"",isToggle:true));
            result.Add(Cargo("SolidCargoBaySmall","货舱",12000));
            result.Add(Cargo("CargoBayCluster","大型货舱",27000));
            result.Add(Cargo("LiquidCargoBaySmall","液缸货舱",9000));
            result.Add(Cargo("LiquidCargoBayCluster","大型液缸货舱",27000));
            result.Add(Cargo("GasCargoBaySmall","气罐货舱",3600));
            result.Add(Cargo("GasCargoBayCluster","大型气罐货舱",11000));
            return Catalog(result.ToArray());
        }
        static Option Cargo(string id,string title,int stock) {
            return new Option(id+"Kg",new Building(id,title,Categories.Space,true),"货舱容量",
                "调整物理容量。保留已有货物与单舱限额，请按需调高限额",
                stock/2,stock*10,stock,stock*2,100,"t",1000,"kg",1,
                new[]{stock/2,stock,stock*2,stock*5,stock*10});
        }
        // Apply a preset to the draft once. Individual flow fields stay independent.
        internal static readonly string[] ElectrolysisKeys={"ElectrolyzerInWaterG","ElectrolyzerOutOxygenG","ElectrolyzerOutHydrogenG"};
        internal static string[] CargoPair(string id) {
            switch(id) {
                case "SolidCargoBaySmall": case "CargoBayCluster":
                    return new[]{"SolidCargoBaySmallKg","CargoBayClusterKg"};
                case "LiquidCargoBaySmall": case "LiquidCargoBayCluster":
                    return new[]{"LiquidCargoBaySmallKg","LiquidCargoBayClusterKg"};
                case "GasCargoBaySmall": case "GasCargoBayCluster":
                    return new[]{"GasCargoBaySmallKg","GasCargoBayClusterKg"};
            }
            return null;
        }
        internal static bool SetElectrolysis(Settings draft,int percent) {
            return SetProportional(draft,ElectrolysisKeys,percent);
        }
        internal static bool SetProportional(Settings draft,string[] keys,int percent) {
            if(percent<1 || percent>1000) return false;
            foreach(string key in keys) {
                var o=ByKey(key);
                int numerator=o.Stock*percent;
                if(numerator%100!=0 || numerator/100<o.Min || numerator/100>o.Max) return false;
            }
            foreach(string key in keys) {
                var o=ByKey(key);
                draft.Set(o,o.Stock*percent/100);
            }
            return true;
        }
        static Option TerrainMass(string key,string title,int initial,int sample) {
            return new Option(key,Categories.General,"","自然建造","局内改值保留至退出游戏。",
                1,5000,initial,sample,1,"kg",isQuality:true,parameter:title,
                stops:new[]{1,50,250,500,1000,2000,3000,5000},
                dragStep:n=>n<=50?1:n<=500?5:n<=1000?10:25);
        }
        static Option Feature(string key,string category,string title,string help) {
            return new Option(key,category,"",title,help,0,1,0,1,1,"",isToggle:true,isQuality:true);
        }
        static readonly Dictionary<string,Option> byKey=new Dictionary<string,Option>(StringComparer.Ordinal);
        static Option() {
            foreach(Option o in All) byKey.Add(o.Key,o);
            // The numeric editor owns the row. Keep each setting independently
            // serializable so bypassing an input preserves its amount and type.
            ByKey("DreamJournalsPerCycle").GroupWith(ByKey("KeepJournals"));
            ByKey("DreamGasRateG").GroupWith(ByKey("NoDreamGas"),ByKey("DreamGasType"));
        }
        void GroupWith(params Option[] children) {
            Children=children;
            foreach(var child in children) child.Parent=this;
        }
        internal static Option ByKey(string key) { return byKey[key]; }
        internal static string SeedHint(int basisPoints,bool enabled,bool agriculture) {
            var chance=ByKey("MutantSeedChancePercent");
            if(!enabled) return chance.Help;
            string percent=chance.Format(basisPoints,false)+"%";
            if(!agriculture) return "每次收获有 "+percent+" 的几率额外获得 1 粒变异种子。";
            string example=chance.Format(chance.Clamp(basisPoints+3300),false);
            return "原版农业 10 点时约为 "+example+"%，无人收获时为 "+percent+"。";
        }
        internal static string MiningHint(int percent) {
            const string prefix="挖掘原版自然方块，";
            if(percent==50) return prefix+"默认掉落";
            if(percent==100) return prefix+"无损开采";
            string amount=percent<100 ? percent.ToString(CultureInfo.InvariantCulture)+"%"
                : (percent/100m).ToString("0.##",CultureInfo.InvariantCulture)+" 倍";
            return prefix+"将掉落原质量的 "+amount;
        }
        internal int At(float f) {
            if (f<=0) return Min;
            if (f>=1) return Max;
            if(Field==MachineField.VentPressure) {
                // Leave a landing area for the numeric maximum before the last stop.
                if(f>=(1f+VentLimitPosition)*.5f) return Max;
                if(f>=VentLimitPosition) return NumericMax;
                f/=VentLimitPosition;
            }
            double t = Math.Min(1,Math.Max(0,f)) * (stops.Length-1);
            int i = Math.Min(stops.Length-2,(int)t);
            int n = (int)Math.Round(stops[i]+(stops[i+1]-stops[i])*(t-i));
            // Snap ordinary drags to useful increments. Numerical entry remains precise.
            int snap = dragStep==null ? Step : dragStep(n);
            int result = Clamp((int)Math.Round(n/(double)snap)*snap);
            return Math.Abs(result-Stock)<=stockSnap ? Stock : result;
        }
        internal float Position(int n) {
            if(Unlimited(n)) return 1f;
            int i=0; while(i<stops.Length-2 && n>stops[i+1]) i++;
            float f=(i+(n-stops[i])/(float)(stops[i+1]-stops[i]))/(stops.Length-1);
            return Field==MachineField.VentPressure?f*VentLimitPosition:f;
        }
        internal int StepValue(int n,int direction) {
            if(Unlimited(n)) return direction<0?NumericMax:Max;
            if(n==NumericMax && direction>0) return Max;
            return Math.Min(NumericMax,Clamp(n+direction*Step));
        }
        internal int Clamp(int n) { return Math.Max(Min,Math.Min(Max,n)); }
        internal string Display(int n) {
            return Unlimited(n)?UnlimitedLabel:Format(n,false)+" "+Unit;
        }
        internal string Format(int n,bool alt) {
            if(Unlimited(n)) return UnlimitedLabel;
            if(Key=="ExuberantEffect") return exuberantEffects[Clamp(n)];
            if(Key=="DreamGasType") return GasName(n);
            if(Key=="DragTintRGB" || Key=="DragTextRGB") return n==0?"原版":"#"+(n-1).ToString("X6",CultureInfo.InvariantCulture);
            return (n/(decimal)(alt?AltScale:Scale)).ToString("0.####",CultureInfo.InvariantCulture);
        }
        internal bool Parse(string text,bool alt,out int n) {
            if(Field==MachineField.VentPressure && text==UnlimitedLabel) { n=Max; return true; }
            if(Key=="ExuberantEffect") { n=Array.IndexOf(exuberantEffects,text); return n>=0; }
            if(Key=="DreamGasType") for(int i=Min;i<=Max;i++) if(text==GasName(i)) { n=i; return true; }
            n=0; decimal d;
            if(Key=="DragTintRGB" || Key=="DragTextRGB") {
                if(Key=="DragTintRGB" && text=="原版") return true;
                if(text==null) return false;
                string hex=text.Trim();
                if(hex.StartsWith("#",StringComparison.Ordinal)) hex=hex.Substring(1);
                int rgb;
                if(hex.Length!=6 || !Int32.TryParse(hex,NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out rgb))
                    return false;
                n=rgb+1;
                return true;
            }
            if (text==null || !decimal.TryParse(text.Trim().Replace(',','.'),NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,out d) || d>NumericMax) return false;
            decimal units = Math.Round(d*(alt?AltScale:Scale),MidpointRounding.AwayFromZero);
            if (units<Min || units>NumericMax) return false;
            n=(int)units; return true;
        }
    }

    internal static class Store {
        // The old nine choices and the new five reuse numbers for different
        // effects. Migrate only the old key; removed styles return to vanilla.
        const string EffectV2="ExuberantEffectV2";
        static readonly int[] legacyEffects={0,0,0,2,0,3,0,1,4};
        internal static string FilePath;
        internal static Settings Saved = new Settings();
        internal static bool Invalid;
        internal static void Init(string dir) {
            Saved=new Settings(); Invalid=false;
            FilePath=Path.Combine(dir,"config","Hj341.OxygenOptional","settings.json");
            if (File.Exists(FilePath)) {
                Invalid=true;
                Saved=Read(FilePath);
                Invalid=false;
            }
        }
        static decimal Number(JToken t) {
            if (t.Type!=JTokenType.Float && t.Type!=JTokenType.Integer) throw new InvalidDataException("Expected number: "+t.Path);
            return (decimal)t;
        }
        static bool Flag(JToken t) {
            if(t.Type!=JTokenType.Boolean) throw new InvalidDataException("Expected boolean: "+t.Path);
            return (bool)t;
        }
        internal static Settings Read(string file) {
            if (new FileInfo(file).Length>65536) throw new InvalidDataException("Settings too large");
            JObject j=JObject.Parse(File.ReadAllText(file));
            if (j["Version"]==null || Number(j["Version"])!=1m) throw new InvalidDataException("Unknown settings version");
            Settings s=new Settings();
            if(j["LiquidStyles"]!=null) {
                var styles=j["LiquidStyles"] as JObject;
                if(styles==null) throw new InvalidDataException("Invalid liquid preferences");
                foreach(var p in styles.Properties()) {
                    if(String.IsNullOrWhiteSpace(p.Name) || p.Name.Length>256 || p.Value.Type!=JTokenType.Integer ||
                       (Number(p.Value)!=1m && Number(p.Value)!=2m))
                        throw new InvalidDataException("Invalid liquid preference: "+p.Name);
                    // Old profiles used 2 to explicitly request the current renderer.
                    if((int)p.Value==1) s.LiquidStyles.Add(p.Name,1);
                }
            }
            // Up to 1.5.2 this was a fixed 1,000 kg quality-of-life switch.
            if(j["GasSensorMaxKg"]==null && j["HighPressure"]!=null && Flag(j["HighPressure"]))
                s.Set("GasSensorMaxKg",1000);
            if(j[EffectV2]==null && j["ExuberantEffect"]!=null) {
                decimal old=Number(j["ExuberantEffect"]);
                if(old<0 || old>=legacyEffects.Length || decimal.Truncate(old)!=old)
                    throw new InvalidDataException("Invalid value: ExuberantEffect");
                s.Set("ExuberantEffect",legacyEffects[(int)old]);
            }
            foreach(Option o in Option.All) {
                JToken t=j[o.Key=="ExuberantEffect"?EffectV2:o.Key]; if(t==null) continue;
                if(o.Field==MachineField.VentPressure && t.Type==JTokenType.String && (string)t==Option.UnlimitedLabel) {
                    s.Set(o,o.Max);
                    continue;
                }
                decimal d=o.IsToggle?(Flag(t)?1:0):Number(t)*o.JsonScale;
                if (d<o.Min || d>o.NumericMax || decimal.Truncate(d)!=d) throw new InvalidDataException("Invalid value: "+o.Key);
                s.Set(o,(int)d);
            }
            RanchCatalog.Validate(s);
            return s;
        }
        internal static void Save(Settings s) {
            RanchCatalog.Validate(s);
            JObject j=new JObject(); j["Version"]=1;
            if(s.LiquidStyles.Count!=0) {
                var styles=new JObject();
                foreach(var pair in s.LiquidStyles) styles[pair.Key]=pair.Value;
                j["LiquidStyles"]=styles;
            }
            foreach(Option o in Option.All) {
                int n=s.Get(o); if(n==o.Off) continue;
                if(o.Key=="ExuberantEffect") j[EffectV2]=n;
                else if(o.IsToggle) j[o.Key]=n!=0;
                else if(o.Unlimited(n)) j[o.Key]=Option.UnlimitedLabel;
                else if(o.JsonScale==1) j[o.Key]=n;
                else j[o.Key]=n/(decimal)o.JsonScale;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            string tmp=FilePath+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                File.WriteAllText(tmp,j.ToString(Formatting.Indented));
                if(!Read(tmp).Same(s)) throw new IOException("Settings verification failed");
                if(File.Exists(FilePath)) File.Replace(tmp,FilePath,FilePath+".bak");
                else File.Move(tmp,FilePath);
                Saved=s.Copy(); Invalid=false;
            } finally { if(File.Exists(tmp)) File.Delete(tmp); }
        }
    }
}

