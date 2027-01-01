using System;
using System.Collections.Generic;

namespace OxygenOptional {
    internal static class OptionSearch {
        // Shared with the build menu. The settings window can open before any
        // game strings have loaded, so keep the canonical English titles here.
        // tests/search/Check-Names.ps1 checks them against the installed PO.
        static readonly Dictionary<string,string> buildingAliases = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase) {
            { "GeyserGeneric_big_volcano", "Volcano" },
            { "GeyserGeneric_chlorine_gas", "Chlorine Gas Vent" },
            { "GeyserGeneric_chlorine_gas_cool", "Cool Chlorine Gas Vent" },
            { "GeyserGeneric_filthy_water", "Polluted Water Vent" },
            { "GeyserGeneric_hot_co2", "Carbon Dioxide Vent" },
            { "GeyserGeneric_hot_hydrogen", "Hydrogen Vent" },
            { "GeyserGeneric_hot_po2", "Hot Polluted Oxygen Vent" },
            { "GeyserGeneric_hot_steam", "Steam Vent" },
            { "GeyserGeneric_hot_water", "Water Geyser" },
            { "GeyserGeneric_liquid_co2", "Carbon Dioxide Geyser" },
            { "GeyserGeneric_liquid_sulfur", "Liquid Sulfur Geyser" },
            { "GeyserGeneric_methane", "Natural Gas Geyser" },
            { "GeyserGeneric_molten_aluminum", "Aluminum Volcano" },
            { "GeyserGeneric_molten_cobalt", "Cobalt Volcano" },
            { "GeyserGeneric_molten_copper", "Copper Volcano" },
            { "GeyserGeneric_molten_gold", "Gold Volcano" },
            { "GeyserGeneric_molten_iron", "Iron Volcano" },
            { "GeyserGeneric_molten_niobium", "Niobium Volcano" },
            { "GeyserGeneric_molten_tungsten", "Tungsten Volcano" },
            { "GeyserGeneric_murky_brine", "Polluted Brine Vent" },
            { "GeyserGeneric_oil_drip", "Leaky Oil Fissure" },
            { "GeyserGeneric_salt_water", "Salt Water Geyser" },
            { "GeyserGeneric_slimy_po2", "Infectious Polluted Oxygen Vent" },
            { "GeyserGeneric_slush_salt_water", "Cool Salt Slush Geyser" },
            { "GeyserGeneric_slush_water", "Cool Slush Geyser" },
            { "GeyserGeneric_small_volcano", "Minor Volcano" },
            { "GeyserGeneric_steam", "Cool Steam Vent" },
            { "AirConditioner", "Thermo Regulator 气冷机 气温调节器" },
            { "BasicFabricPlant", "Thimble Reed" },
            { "BasicSingleHarvestPlant", "Mealwood" },
            { "Battery", "Battery 小电池 小蓄电池" },
            { "BatteryMedium", "Jumbo Battery 大电池 大蓄电池" },
            { "BatteryModule", "Battery Module" },
            { "BatterySmart", "Smart Battery 智能电池" },
            { "BeanPlant", "Nosh Sprout" },
            { "ColdWheat", "Sleet Wheat" },
            { "CookingStation", "Electric Grill" },
            { "CreatureFeeder", "Critter Feeder 饲料箱 动物喂食器" },
            { "Desalinator", "Desalinator" },
            { "Electrolyzer", "Electrolyzer 电解制氧 SPOM 电解器" },
            { "ExteriorWall", "Drywall 干板墙 背景墙 干墙 背板" },
            { "FarmStation", "Farm Station 微肥 Micronutrient Fertilizer" },
            { "FertilizerMaker", "Fertilizer Synthesizer" },
            { "GasFilter", "Gas Filter" },
            { "GasMiniPump", "Mini Gas Pump" },
            { "GasPump", "Gas Pump" },
            { "GasReservoir", "Gas Reservoir" },
            { "GasVent", "Gas Vent" },
            { "GasVentHighPressure", "High Pressure Gas Vent" },
            { "Generator", "Coal Generator 煤电机 煤电 煤炭发电机" },
            { "GlassForge", "Glass Forge" },
            { "GlassTile", "Window Tile 玻璃砖 透明砖 窗户砖" },
            { "GourmetCookingStation", "Gas Range" },
            { "HaulingPoint", "小纸箱 搬运点 Move This Here Hauling Point" },
            { "HighWattageWire", "Heavi-Watt Wire 粗线 粗电线 大电线 高压线" },
            { "HydrogenGenerator", "Hydrogen Generator" },
            { "Kiln", "Kiln" },
            { "LiquidConditioner", "Thermo Aquatuner 液冷机 液温调节器 液冷" },
            { "LiquidFilter", "Liquid Filter" },
            { "LiquidMiniPump", "Mini Liquid Pump 小型水泵" },
            { "LiquidPump", "Liquid Pump 水泵" },
            { "LiquidReservoir", "Liquid Reservoir" },
            { "LiquidVent", "Liquid Vent 排水口" },
            { "LogicPressureSensorGas", "Atmo Sensor Gas Pressure Sensor" },
            { "LogicPressureSensorLiquid", "Hydro Sensor Liquid Pressure Sensor" },
            { "ManualGenerator", "Manual Generator 人力 跑轮 仓鼠轮" },
            { "MassiveHeatSink", "Anti Entropy Thermo-Nullifier 冰萝卜 反熵机 AETN" },
            { "MegaBrainTank", "Somnium Synthesizer 脑缸 梦境合成仪 梦境日志 Dream Journals" },
            { "MetalRefinery", "Metal Refinery" },
            { "MethaneGenerator", "Natural Gas Generator" },
            { "MicrobeMusher", "Microbe Musher" },
            { "MineralDeoxidizer", "Oxygen Diffuser 藻类制氧机" },
            { "MushroomPlant", "Dusk Cap 蘑菇" },
            { "OilRefinery", "Oil Refinery" },
            { "OxyliteRefinery", "Oxylite Refinery" },
            { "PetroleumGenerator", "Petroleum Generator" },
            { "Polymerizer", "Polymer Press" },
            { "PowerControlStation", "Power Control Station 微芯片 Microchips" },
            { "PowerTransformer", "Large Power Transformer" },
            { "PowerTransformerSmall", "Power Transformer 小型变压器" },
            { "PrickleFlower", "Bristle Blossom" },
            { "RationBox", "Ration Box" },
            { "Refrigerator", "Refrigerator" },
            { "RockCrusher", "Rock Crusher" },
            { "RustDeoxidizer", "Rust Deoxidizer" },
            { "SaltPlant", "Dasha Saltvine" },
            { "SeaLettuce", "Waterweed 海生菜" },
            { "SolidConduitInbox", "Conveyor Loader 装载机 运输装载机" },
            { "SolidConduitOutbox", "Conveyor Receptacle 卸货器 运输接收器" },
            { "SolidFilter", "Solid Filter" },
            { "SolidTransferArm", "Auto-Sweeper 扫地机 自动清扫机 机械臂" },
            { "SpiceVine", "Pincha Pepperplant" },
            { "SteamTurbine2", "汽轮机 蒸汽机 蒸汽涡轮机 Steam turbine" },
            { "StorageLocker", "Storage Bin" },
            { "StorageLockerSmart", "Smart Storage Bin" },
            { "SupermaterialRefinery", "Molecular Forge" },
            { "SwampHarvestPlant", "Bog Bucket" },
            { "SwampLily", "Balm Lily" },
            { "TravelTubeEntrance", "Transit Tube Access 塑料管 运输管道入口" },
            { "WaterPurifier", "Water Sieve" },
            { "Wire", "Wire 细线 普通线 铜线 电线" },
            { "WireRefined", "Conductive Wire 细线 精炼线 导线" },
            { "WireRefinedHighWattage", "Heavi-Watt Conductive Wire 粗线 粗导线 高压线" },
            { "WireRubber", "Insulated Conductive Wire 细线 绝缘导线 绝缘线 橡胶线 insulated wire" },
            { "WoodGasGenerator", "Wood Burner" },
            { "LogicGateFILTER", "FILTER Gate 滤波门 过滤门" },
            { "LogicGateBUFFER", "BUFFER Gate 缓冲门" },
            { "AirFilter", "Deodorizer Air Filter 净化 污染氧 除臭器" },
            { "Hatch", "Hatch 哈奇 哈齐 养殖 饲养 畜牧" },
            { "AutoMiner", "Robo-Miner 自动挖掘 铀矿 铀流星" },
            { "SolidCargoBaySmall", "Cargo Bay 火箭 固体货舱" },
            { "CargoBayCluster", "Large Cargo Bay 火箭 固体货舱" },
            { "LiquidCargoBaySmall", "Liquid Cargo Tank 火箭 液体货舱" },
            { "LiquidCargoBayCluster", "Large Liquid Cargo Tank 火箭 液体货舱" },
            { "GasCargoBaySmall", "Gas Cargo Canister 火箭 气体货舱" },
            { "GasCargoBayCluster", "Large Gas Cargo Canister 火箭 气体货舱" },
        };
        // Old category words belong to the moved settings, not every future General item.
        const string BuildAliases="建造 建筑 ";
        const string DragAliases="框选辅助 框选尺寸 智能拖动 拖拽 Smart Drag Tool ";
        const string WallAliases="墙板遮挡管线 隐藏管线 遮挡管道 水管 气管 电线 自动化线 信号线 电弧蛞蝓 贴纸 "+
            "Walls Hide Utilities Pipes Wires Conveyor Rails Overlay Plug Slug Sticker ";
        static readonly Dictionary<string,string> aliases = new Dictionary<string,string>(StringComparer.Ordinal) {
            { "NaturalSeeds", "自然种子 自然种植 野生植物 野生种植 Wild Planting" },
            { "FallingSand", BuildAliases+"落沙 沙子 浮土 自动补挖 塌方 Falling Sand" },
            { "DigBothLayers", "双层挖掘 同时挖掘 一次挖两层 自然方块 挖背景墙 Dig Both Layers Tiles Natural Backwall" },
            { "NeuralVacillator", "神经振荡器 神经震荡器 神经振荡结果 自动暂停 ChooseNeuralVacillator Neural Vacillator" },
            { "MutantSeedHarvest", "突变种子 变异植物 留种 种子掉落" },
            { "MutantSeedChancePercent", "突变种子 基础收获几率 收获概率 掉落概率 基础概率 出种率" },
            { "MutantSeedAgriculture", "变异种子 突变种子 农民 农业技能 农业能力 农业等级 种子加成" },
            { "ExuberantNaturalColor", "旺盛变异 植物滤镜 作物颜色 果实染色 Exuberant Crop Tint Restore Natural Colors" },
            { "ExuberantEffect", "旺盛特效 变异动画 臭气 烟雾 原版 琥珀改色 蜜桃星芒 青桃星芒 青绿色 桃花瓣 轻烟 Exuberant Plant Effect Original Amber Tint Peach Sparkles Jade Sparkles Peach Petals Wisps" },
            { "NightLightPercent", "光线修改 夜间灯光 台灯" },
            { "LampGlarePercent", "光线修改 物品光 物品光晕 台灯 流明石英" },
            { "FastHome", "镜头返回" },
            { "ReturnSeconds","书签 定位 返回 时间 镜头返回 返回按钮时长" },
            { "DragKeepVisible", DragAliases+"跨屏 测量 读数 宽高 格数" },
            { "DragRoomArea", DragAliases+"房间可用面积 房间面积 房间大小 净面积 可用格数 畜舍 农场 Room Area" },
            { "DragFontPercent", DragAliases+"字体大小 文字缩放" },
            { "DragTextContrast", DragAliases+"白字 对比度 跟随选框 锁色" },
            { "DragTextRGB", DragAliases+"字色 字体颜色 色卡 RGB 十六进制" },
            { "DragTintRGB", DragAliases+"选区颜色 色卡 RGB 十六进制" },
            { "DragEdgePan", DragAliases+"贴边移镜 边缘滚屏 移动镜头" },
            { "DragEdgeRange", DragAliases+"屏幕边缘 触发距离" },
            { "DragEdgeSpeed", DragAliases+"镜头移动速度 滚屏速度" },
            { "FacadeDefaults", BuildAliases+"建造偏好" },
            { "LockMaterials", BuildAliases+"建造偏好" },
            { "BuildFavorites", BuildAliases+"建造偏好 收藏栏 固定 常用建筑 Favorites" },
            { "RememberToolFilters", "挖掘 拆除 拆解 筛选偏好 背景墙 植物" },
            { "RailCargoVisibility", "运输轨道 固体运输 轨道堵塞 静止 停滞 卡住 货物透墙 露出 隐藏 重载存档 普通视图 Fix Conveyor Cargo Visibility Rail Shipping Overlay Stalled Blocked Reload Walls Buildings" },
            { "WireLocator", "电力 电线 导线 电线桥 接合板 额定功率 过载 定位" },
            { "HighGasOverlay", "氧气概览 气体概览 气压 绿色虚线 绿框 淡红虚线 淡红色虚线 范围框 金色斜纹 白框 耳膜破裂" },
            { "FilterOutlets", "气体筛选器 液体筛选器 排出口 管道 筛选输出" },
            { "CritterSpecies", "计数 混养 蛋 动物 自动化 信号 成体 幼体 成年 幼年 全选" },
            { "LoaderRedStop", "自动化 固体运输 信号 红色 停收 机械臂" },
            { "RefineryForecast", "金属精炼器 冷却液 出口 温度 炼钢 相变 炸管" },
            { "RailGunReturn", "航天物流 星际发射器 清空 尾料 退货" },
            { "CargoReasons", "航天物流 火箭端口 货舱 装载 卸载 卡料" },
            { "CopyRebuild", BuildAliases+"复制设置 重建 Reconstruct Rebuild Copy Settings" },
            { "CopyFacade", BuildAliases+"复制设置 Copy Settings Building Skin" },
            { "StationOrders", "微芯片与微肥 可用库存 已预留 Microchips Micronutrient Fertilizer Power Control Station Farm Station" },
            { "StationInventory", "微芯片与微肥 可用库存 已预留 Microchips Micronutrient Fertilizer Power Control Station Farm Station" },
            { "RoomReasons", "自然保护区" },
            { "NearIdle", "空闲走动 归还气压服 寻找安全点" },
            { "SuitReturnSeconds", "空闲走动 归还气压服 空闲时间 还服延时 气压服柜 气压服存放柜 Atmo Suit Dock" },
            { "StaffSize", "人员面板 放大人员管理面板" },
            { "DietScroll", "人员面板" },
            { "PodGoals", "复制人" },
            { "LocateHijack", "复制人 打印舱" },
            { "EmptyBottles", "生产 清瓶" },
            { "GasSensorMaxKg", "自动化 逻辑 气压传感器高压量程 高压量程 HighPressure" },
            { "LiquidSensorMaxKg", "自动化 逻辑 水压传感器 液压传感器高压量程" },
            { "BuildPinyin", BuildAliases+"建造工具 乳化器 超冷 黏胶 "+Alias("GlassTile")+" "+Alias("ExteriorWall") },
            { "BulkHideIcons", BuildAliases+"建造工具 隐藏提示 屏蔽通知 Suppress Notifications" },
            { "CritterHunger", "通知与警报 关闭小动物饥饿提醒 仅留状态" },
            { "ParticleInjury", "通知与警报" },
            { "RenameWorld", "星图显示" },
            { "EngineIcons", "星图显示" },
            { "ReturnBed", "返航安排" },
            { "UnloadArtifacts", "返航安排" },
            { "ItemWeights", "显示与文字 文字与重量 按件显示重量 单重 每个 每件 千克 密封圈 动物油脂齿轮膏 动物油脂齿轮油 基础辐射药丸 Better Info Cards" },
            { "LiquidAppearance", "熔融铌 原油 岩浆 水 液体 旧版 跟随最新 U58 纹理 液面 颜色 旧液体 MoltenNiobium CrudeOil" },
            { "WallHidesUtilities", WallAliases+"干板墙遮管线 干墙 Drywall" },
            { "PlateHidesUtilities", WallAliases+"变温板遮管线 Tempshift Plate" },
            { "GlassHidesUtilities", WallAliases+"玻璃墙 玻璃背景墙遮管线 Glass Backwall" },
            { "WireKW", "电线" },
            { "ConductiveWireKW", "电线 精炼导线" },
            { "InsulatedWireKW", "电线 橡胶线" },
            { "ReservoirKg", "水库 储水 容量" },
            { "StorageLockerKg", "储存箱 普通箱子" },
            { "StorageLockerSmartKg", "智能储存箱 智能箱子" },
            { "CarryKg", "负重 搬运上限 大力士" },
            { "BatteryKJ", "储能 容量" },
            { "SmallBatteryKJ", "储能 储电量" },
            { "JumboBatteryKJ", "储能 储电量" },
            { "SmartBatteryKJ", "储能 储电量" },
            { "MiningPercent", "采矿 挖矿 资源 按原方块质量计算 100% 即无损开采 原质量" },
            { "JoyPercent", "士气" },
            { "NaturalTile", "自然建造 天然方块 自然砖 Natural Construction Tile" },
            { "NaturalWall", "自然建造 天然背景墙 Natural Construction Backwall" },
            { "NaturalTileKg", "自然建造 土块质量 土块重量 建造质量 Natural Tile Mass" },
            { "NaturalWallKg", "自然建造 背景墙质量 背景墙重量 建造质量 Natural Backwall Mass" },
            { "RadiationThreshold", "辐射接触反应 辐射表情 辐射动作 辐射动画 不适动作触发阈值 拉德 Radiation Reaction Exposure Rads flinch animation" },
            { "TranslationFix", "显示与文字 翻译修正 汉化 简体中文修正 译文 小纸箱 Move This Here 地质调谐仪 食盐 公用餐桌" }
        };

        internal static string Alias(string id) {
            string text;
            return id!=null && buildingAliases.TryGetValue(id,out text)?text:"";
        }
        internal static SearchWords BuildingWords(string id,string name,string english) {
            // Keep the live PO name for other buildings and future localizations.
            // The shared aliases still work when a .po file is unavailable.
            return new SearchWords(name,english,Alias(id),id);
        }
        static readonly Dictionary<Option,SearchWords> memo=new Dictionary<Option,SearchWords>();
        internal static Dictionary<Option,string> EnglishLabels { get; set; }
        internal static List<int> Find(string query) {
            return FindIn(Option.All,query);
        }
        internal static List<int> FindIn(Option[] catalog,string query) {
            // A null separator set includes Unicode whitespace such as the full-width space.
            string[] terms=(query ?? "").Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
            var results=new List<int>();
            for(int i=0;i<catalog.Length;i++) {
                Option o=catalog[i];
                string extra,building=Alias(o.BuildingId);
                aliases.TryGetValue(o.Key,out extra);
                if(o.BirthTag!=null) extra="变种 初始几率 变种几率 出生几率 初始概率 概率 繁殖 offspring morph chance";
                if(o.IsConversion) extra="转化率 转换率 产量 conversion yield";
                if(Array.IndexOf(Option.ElectrolysisKeys,o.Key)>=0) extra="按原配比 联动 倍率";
                if(o.Key.EndsWith("RecipeTimePercent",StringComparison.Ordinal)) extra="制作时间 工时 倍率";
                if(o.Category==Categories.Springs) {
                    extra="超压阈值 停喷 喷发压力 停喷压力 基础停喷阈值，实际值含实例修正。分析后可在详情中查看。 Shutoff Pressure Overpressure "+
                        (o.BuildingId=="SpringGas"?"喷口 Gas Vents":o.BuildingId=="SpringLiquid"?"Geysers and Fissures":"Volcanoes");
                    building=Alias(o.ParameterIcon);
                }
                bool matches=true;
                foreach(string term in terms) {
                    string english;
                    if(!o.IsQuality && term=="数值更改") continue;
                    if(EnglishLabels!=null && term.Length>=2 && !Units.Contains(term) &&
                       EnglishLabels.TryGetValue(o,out english) && Has(english,term)) continue;
                    if(term=="文字与重量" && o.Key=="TranslationFix") continue;
                    // Preserve exact matches against the former adjacent group and row names.
                    if(o.Category==Categories.Springs && Has((o.BuildingId=="SpringGas"?"气体喷孔":
                        o.BuildingId=="SpringLiquid"?"液体泉与裂缝":"火山与金属火山")+o.Parameter,term)) continue;
                    if(Has(o.Parameter,term) || (o.BuildingTitle!=null && Has(o.BuildingTitle+o.Parameter,term)) ||
                       Has(o.Category,term) || Has(o.SectionTitle,term) || Has(o.Help,term) ||
                       Has(o.Unit,term) || Has(o.Alt,term) || (term.Length>=3 && Has(o.Key,term)) || Has(extra,term) ||
                       (term.Length>=3 && Has(o.BuildingId,term)) || Has(building,term)) continue;
                    // Keep units such as MJ specific to the existing unit fields.
                    if(term.Length<2 || (term.Length==2 && Units.Contains(term))) { matches=false; break; }
                    SearchWords words;
                    if(!memo.TryGetValue(o,out words)) {
                        words=new SearchWords(o.BuildingTitle,o.Parameter,o.Category,building,extra,o.BuildingId,
                            o.BuildingTitle==null?null:o.BuildingTitle+o.Parameter);
                        if(Array.IndexOf(Option.All,o)>=0) memo[o]=words;
                    }
                    if(words.Matches(term,true)) continue;
                    matches=false;
                    break;
                }
                if(matches) results.Add(i);
            }
            return results;
        }
        static readonly HashSet<string> Units=new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "MJ","kJ","kW","kg"
        };

        static bool Has(string field,string term) {
            return field!=null && field.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0;
        }
    }
}

namespace OxygenOptional {
    internal sealed class SearchWords {
        static readonly Dictionary<char,string> Pinyin=new Dictionary<char,string>();
        static SearchWords() {
            foreach(string group in Syllables) {
                var word=group.Substring(0,group.IndexOf(' ')).ToUpperInvariant();
                for(int j=word.Length+1;j<group.Length;j++) Pinyin[group[j]]=word;
            }
        }
        internal readonly List<string> Tokens=new List<string>();
        readonly List<string[]> readings=new List<string[]>();
        // Resolve common polyphonic characters in context without teaching the
        // search engine that every occurrence of 重 can mean both readings.
        static string Reading(string name,int i,string fallback) {
            char before=i==0?'\0':name[i-1], after=i+1==name.Length?'\0':name[i+1];
            switch(name[i]) {
                case '重': if("建置新复启做试".IndexOf(after)>=0) return "CHONG"; break;
                case '长': if(before=='生' || before=='成' || before=='增') return "ZHANG"; break;
                case '还': if(after=='原' || before=='归' || before=='返' || before=='可') return "HUAN"; break;
                case '弹': if(after=='药' || before=='补' || before=='炮' || before=='子') return "DAN"; break;
                case '行': if(before=='单' || before=='换' || before=='顶') return "HANG"; break;
                case '调': if(after=='度' || after=='用') return "DIAO"; break;
            }
            return fallback;
        }
        void Add(string term) {
            if(term.Length>0 && !Tokens.Contains(term)) Tokens.Add(term);
        }
        internal SearchWords(params string[] names) {
            foreach(var text in names) {
                if(String.IsNullOrEmpty(text)) continue;
                Add(Normalize(text));
                foreach(string name in text.Split(new[]{' ','　'},StringSplitOptions.RemoveEmptyEntries)) {
                    string full="",initials="";
                    var syllables=new List<string>();
                    for(int i=0;i<name.Length;i++) {
                        char c=name[i];
                        string py;
                        if(Pinyin.TryGetValue(c,out py)) {
                            py=Reading(name,i,py);
                            full+=py; initials+=py[0]; syllables.Add(py);
                        }
                        else if(c<128 && Char.IsLetterOrDigit(c)) { full+=c; initials+=c; }
                    }
                    if(syllables.Count!=0) readings.Add(syllables.ToArray());
                    Add(Normalize(name)); Add(Normalize(full)); Add(Normalize(initials));
                }
            }
        }
        internal static string Normalize(string name) {
            return name.ToUpperInvariant().Replace(" ","").Replace("-","").Replace("_","").Replace("Ü","V");
        }
        internal bool Matches(string query,bool settings=false) {
            string q=Normalize(query);
            if(q.Length<2) return false;
            if(q[0]>='A' && q[0]<='Z')
                foreach(var syllables in readings) if(Mixed(syllables,q)) return true;
            if(settings && q.Length==2 && q[0]>='A' && q[0]<='Z') return false;
            foreach(string token in Tokens) {
                if(token.Contains(q)) return true;
                if(q.Length>=5 && q[0]==token[0] && Math.Abs(q.Length-token.Length)<=1 && Near(q,token)) return true;
            }
            return false;
        }
        // Each syllable may be complete or abbreviated to its initial. Do not
        // match unrelated letters scattered across a long description or ID.
        static bool Mixed(string[] words,string query) {
            for(int start=0;start<words.Length;start++) {
                int pos=0;
                for(int i=start;i<words.Length && words[i][0]==query[pos];i++) {
                    string word=words[i];
                    if(query.Length-pos>=word.Length &&
                       String.CompareOrdinal(query,pos,word,0,word.Length)==0) pos+=word.Length;
                    else pos++;
                    if(pos==query.Length) return true;
                }
            }
            return false;
        }
        static bool Near(string a,string b) {
            int i=0,j=0;
            while(i<a.Length && j<b.Length && a[i]==b[j]) { i++; j++; }
            if(a.Length>=b.Length) i++;
            if(b.Length>=a.Length) j++;
            while(i<a.Length && j<b.Length && a[i]==b[j]) { i++; j++; }
            return i>=a.Length && j>=b.Length;
        }
        

// syllables: generated by work/integration/lexicon.cjs
        static readonly string[] Syllables={
            "dai 代","tu 兔","yang 养","shou 兽","hou 厚","zhao 召","ye 叶","ha 哈","huan 唤",
            "ken 啃","hui 喙","zui 嘴","duo 多","qi 奇","shao 少","jian 尖","pa 帕","dai 带",
            "cai 彩","pao 抛","ban 斑","zu 族","shuan 栓","wu 梧雾","jie 洁","yan 烟","niu 牛",
            "ma 犸","hu 狐虎","wang 王","tian 甜田","chu 畜","yi 疫逸","huang 皇","zhang 章",
            "mi 糜","rong 绒","mian 绵","yao 耀","chong 虫","rui 蚋","dou 蚪","e 蛾颚",
            "xi 蜥","ke 蝌","luo 螺","xie 蟹谢","bao 豹","gui 贵龟","qiao 锹","shan 闪",
            "ba 霸","xiu 馐","xun 驯","kui 魁","lin 鳞","ying 鹦","lu 鹿","gu 鼓",
            "ai 碍埃",
            "an 按安暗案",
            "ba 巴",
            "bai 百白",
            "ban 板搬半版办",
            "bao 保报爆堡包",
            "bei 备倍背碑",
            "ben 本",
            "beng 泵蹦",
            "bi 比闭避必臂壁笔",
            "bian 变编辨边",
            "biao 标表",
            "bie 别",
            "bing 冰并病丙饼",
            "bo 玻播博",
            "bu 不步补捕卜布部",
            "cai 材菜采",
            "can 餐",
            "cang 舱藏仓",
            "cao 草操槽",
            "ce 厕测",
            "ceng 层",
            "cha 查插察",
            "chai 拆柴",
            "chan 产",
            "chang 长尝场唱常",
            "chao 超朝巢潮",
            "che 车",
            "chen 陈尘沉",
            "cheng 成称撑程",
            "chi 池吃持齿尺",
            "chong 冲充",
            "chou 抽",
            "chu 储出础触除初橱",
            "chuan 传",
            "chuang 床窗",
            "chui 垂槌",
            "chun 醇",
            "ci 次此刺瓷",
            "cong 从",
            "cu 粗",
            "cun 存寸",
            "da 大达打",
            "dai 待",
            "dan 单蛋",
            "dang 档挡当荡",
            "dao 导道到倒",
            "de 的得",
            "deng 等灯",
            "di 低地底涤",
            "dian 电点",
            "diao 掉雕吊",
            "die 叠",
            "ding 顶定订",
            "dong 动冻洞",
            "dou 豆斗",
            "du 度独渡毒读",
            "duan 短锻断端段",
            "dui 对堆",
            "duo 朵",
            "e 额饿",
            "er 二耳饵",
            "fa 发阀",
            "fan 反翻范返贩",
            "fang 放防仿方房纺坊",
            "fei 肥飞啡非废",
            "fen 分份粉",
            "feng 风封蜂丰锋",
            "fu 复负副服辐孵富浮辅",
            "gai 改概盖",
            "gan 感干杆",
            "gang 缸岗钢",
            "gao 高膏糕",
            "ge 个格隔骼各",
            "gei 给",
            "gen 跟",
            "geng 耕更",
            "gong 功工供公汞共",
            "gou 构",
            "gu 固菇故古骨钴",
            "gua 挂",
            "guan 管关观罐",
            "guang 光",
            "gui 轨归柜",
            "gun 滚",
            "guo 过果锅",
            "hai 海还氦",
            "han 汉焊",
            "hang 航",
            "hao 耗好号",
            "he 荷和合核盒",
            "hei 黑",
            "heng 横",
            "hong 红",
            "hou 后候",
            "hu 糊户壶弧呼琥瑚",
            "hua 画化花滑华话",
            "huai 坏",
            "huan 环缓换",
            "huang 荒黄",
            "hui 会回挥毁灰",
            "hun 混",
            "huo 活火获或货惑",
            "ji 机计际基及辑技几记饥即级击激集纪挤剂急圾积",
            "jia 加家伽架驾甲",
            "jian 箭间建鉴件简键检减剪",
            "jiang 降浆将讲",
            "jiao 较椒胶角",
            "jie 节解接介捷截结",
            "jin 金仅进近尽巾紧",
            "jing 境精净径镜警景阱经井晶",
            "jiu 就旧究救",
            "ju 巨聚具据",
            "jue 绝掘决觉",
            "jun 菌均",
            "ka 卡咖",
            "kai 开",
            "kan 看",
            "kao 烤",
            "ke 可克颗科壳",
            "keng 坑",
            "kong 控空孔",
            "kou 口扣",
            "ku 库",
            "kuai 快块",
            "kuan 宽",
            "kuang 矿框",
            "kuo 扩蛞",
            "la 垃蜡",
            "lai 来",
            "lan 览栏蓝",
            "lang 浪",
            "le 勒",
            "lei 类镭",
            "leng 冷",
            "li 力璃例立粒里利理离沥",
            "lian 炼联连",
            "liang 量粮亮两",
            "liao 料",
            "lie 裂列",
            "lin 磷淋",
            "ling 另令",
            "liu 流留馏硫柳",
            "long 笼",
            "lu 炉芦陆录",
            "luan 卵",
            "lun 轮",
            "luo 落逻萝",
            "lv 氯率滤绿旅铝",
            "ma 马",
            "mai 麦卖",
            "mao 毛",
            "mei 煤每枚镁",
            "men 门",
            "meng 梦",
            "mi 米密迷蜜",
            "mian 面眠",
            "miao 秒描",
            "mie 灭",
            "min 民",
            "ming 名明命",
            "mo 模膜蘑默摩磨墨末",
            "mu 牧木幕母目",
            "na 拿",
            "nai 奶",
            "nao 脑",
            "nei 内",
            "neng 能",
            "ni 泥铌拟你",
            "nian 念粘",
            "nie 镍",
            "ning 凝",
            "niu 钮纽",
            "nong 农浓",
            "pai 排派",
            "pao 跑炮",
            "pei 配培",
            "pen 盆喷",
            "peng 烹",
            "pi 批",
            "pian 片偏篇",
            "piao 漂",
            "pin 品拼贫",
            "ping 屏瓶平",
            "po 破珀",
            "pou 剖",
            "pu 普谱铺",
            "qi 气器汽其期启起弃齐",
            "qian 前签千铅",
            "qiang 墙",
            "qiao 桥敲巧",
            "qie 切且",
            "qing 氢清请轻擎青",
            "qiu 求球",
            "qu 取区渠",
            "quan 全圈",
            "que 确却",
            "ran 燃然染",
            "re 热",
            "ren 人认饪",
            "reng 仍",
            "ri 日",
            "rong 熔容融",
            "ru 入如乳",
            "ruan 软",
            "run 润",
            "ruo 弱",
            "san 散三",
            "sang 桑",
            "sao 扫",
            "se 色",
            "sha 沙砂",
            "shai 筛",
            "shan 山扇珊",
            "shang 熵上伤",
            "shao 烧",
            "she 设射",
            "shen 身神伸深",
            "sheng 生省声升",
            "shi 石食时式实虱士示拾使试适始视事饰释识室失驶",
            "shou 受收手首寿",
            "shu 输数属书术鼠署舒枢梳树",
            "shua 刷",
            "shuang 霜",
            "shui 水睡",
            "shuo 说",
            "si 饲死斯司",
            "song 送",
            "sou 搜",
            "su 塑速素",
            "suan 算酸",
            "sui 碎随",
            "sun 损",
            "suo 所索缩锁",
            "ta 他塔",
            "tai 态台太",
            "tan 炭碳弹滩毯",
            "tang 搪糖",
            "tao 逃陶",
            "teng 藤",
            "ti 体提题梯",
            "tian 天填添",
            "tiao 调跳条",
            "tie 铁贴",
            "ting 停厅",
            "tong 通同统铜桶",
            "tou 头透",
            "tu 图土突",
            "tui 推",
            "tuo 脱拖拓",
            "wa 挖",
            "wai 外",
            "wan 完丸烷",
            "wang 网望亡",
            "wei 喂围苇维位微为未卫尾",
            "wen 温文纹",
            "wo 卧涡窝",
            "wu 物污无务坞武钨",
            "xi 喜息系细戏析吸洗汐烯硒",
            "xia 下",
            "xian 线限纤先显闲险现陷咸",
            "xiang 箱项香向相响像象橡镶",
            "xiao 小消效",
            "xie 械写卸谐",
            "xin 芯新信心锌",
            "xing 型行性星醒姓形",
            "xiu 锈修休袖",
            "xu 蓄需序续虚",
            "xuan 选眩玄",
            "xue 学雪",
            "xun 循熏寻",
            "ya 压芽雅",
            "yan 盐沿颜岩研衍严延验",
            "yang 氧样阳洋",
            "yao 窑要药曜",
            "ye 液业夜野页",
            "yi 仪移意溢译已一异艺衣以椅医乙遗铱",
            "yin 音隐印饮因引银",
            "ying 应影英",
            "yong 用",
            "you 油有优诱游邮铀鱿",
            "yu 与阈于预余寓浴鱼蝓",
            "yuan 缘原源员远元园渊",
            "yue 越悦约",
            "yun 运晕",
            "zai 载栽在再",
            "zan 暂",
            "zao 灶藻造",
            "ze 择",
            "zeng 增",
            "zha 炸渣榨闸",
            "zhan 站展",
            "zhang 障",
            "zhao 沼照找罩",
            "zhe 这者着折蔗",
            "zhen 针诊振侦珍真",
            "zheng 蒸整正证",
            "zhi 制植质值智置致脂志只止指支知至直纸织汁枝",
            "zhong 种中重终钟",
            "zhou 周",
            "zhu 主注株筑住逐烛朱珠助",
            "zhuai 拽",
            "zhuan 转砖",
            "zhuang 装状庄撞",
            "zhui 锥",
            "zhuo 桌",
            "zi 自子资字",
            "zong 总纵",
            "zou 走",
            "zu 组阻",
            "zuan 钻",
            "zui 最",
            "zun 遵",
            "zuo 作座做",
        };
    }
}
