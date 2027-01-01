using System;
using System.Collections.Generic;
using System.IO;

namespace OxygenOptional {
    // Data extracted from adult prefabs, including the two beckoning states.
    // No dependency on Assets here: the profile is read before prefab loading.
    internal sealed class RanchCatalog {
        readonly List<Option> options;
        static readonly Dictionary<string,string> english=new Dictionary<string,string>();
        static readonly HashSet<string> registered=new HashSet<string>(StringComparer.Ordinal);
        internal static bool Contains(string id) { return id!=null && registered.Contains(id); }
        readonly Dictionary<string,Building> adults=new Dictionary<string,Building>();
        Building current;
        internal static void AddTo(List<Option> result) { new RanchCatalog(result).Register(); }
        // Only list critters reachable in normal play. The prefab registry
        // also contains unused prototypes with localized names.
        internal static readonly string[] OtherIds={"Glom","Bee","Butterfly","Mosquito","SeaFairy"};
        internal static string OtherName(string id,bool en) {
            switch(id) {
                case "Glom":return en?"Morb":"疫病章鱼";
                case "Bee":return en?"Beeta":"辐射蜂";
                case "Butterfly":return en?"Mimika":"拟蛾";
                case "Mosquito":return en?"Gnit":"蚋虱";
                case "SeaFairy":return en?"Kelpole":"藻蝌蚪";
                default:return id;
            }
        }
        RanchCatalog(List<Option> result) { options=result; }
        static string Label(string zh,string en) { english[zh]=en; return zh; }
        internal static void Translate(Dictionary<string,string> labels) {
            // Force the catalog to finish registering its strings first.
            if(Option.All.Length>0) foreach(var p in english) labels[p.Key]=p.Value;
        }
        void Adult(string id,string zh,string en) {
            current=new Building(id,Label(zh,en),"畜牧");
            registered.Add(id);
            adults.Add(id,current);
        }
        void Intake(string zh,string en,int stock=0,string tag="*",bool grams=false) {
            bool relative=stock==0;
            if(relative) stock=1000;
            string help=relative?
                Label("按原版食量的百分比调整，各种食物按各自用量计算。","Scales each food separately. 100% keeps normal intake."):
                Label("按基础代谢计算，实际进食量还受饥饿和驯养状态影响。","Full-rate intake. Hunger and tameness affect actual consumption.");
            int scale=grams?1:10;
            AddDiet(false,tag,Label(zh,en),help,stock,scale,relative?"%":grams?Label("克/周期","g/cycle"):"kg/周期");
        }
        void Yield(string zh,string en,int stock=0,string tag="*") {
            bool relative=stock==0;
            string help=relative?
                Label("吃下同样多的食物时，产量为原版的这个百分比。","Output for the same amount eaten, relative to normal."):
                Label("吃下的质量中，有多少转为产物。","Share of the mass eaten that becomes output.");
            AddDiet(true,tag,Label(zh,en),help,relative?1000:stock,10,"%",!relative);
        }
        void AddDiet(bool conversion,string tag,string title,string help,int stock,int scale,string unit,bool fraction=false) {
            string suffix=tag=="*"?"":"_"+(tag=="!Basalt"?"Ore":tag=="!Sand"?"Food":tag);
            string key=(conversion?"RanchYield_":"RanchFood_")+current.Id+suffix;
            int min=fraction?1:Math.Max(1,stock/4),max=fraction?1000:stock*2;
            int step=fraction?1:stock>=10000?100:stock>=1000?10:1;
            int[] stops=fraction?null:new[]{min,stock/2,stock,stock*3/2,max};
            options.Add(new Option(key,current,title,help,min,max,stock,stock/2,step,unit,scale,
                stops:stops,jsonScale:scale) {FoodTag=tag,FoodOutput=null,IsConversion=conversion});
        }

        void Eggs(string parent,string[] children,params int[] weights) {
            bool moo=parent=="Moo" || parent=="DieselMoo";
            var group=new Option[weights.Length];
            int[] stock=Shares(weights,1000);
            // Each example group is valid on its own, including the zero-stock variants.
            int[] examples=weights.Length==2?new[]{500,500}:weights.Length==3?new[]{500,300,200}:new[]{400,250,200,150};
            for(int i=0;i<group.Length;i++) {
                var child=adults[children[i]];
                string tag=moo?(child.Id=="Moo"?"GassyMoo":"DieselMooComet"):child.Id+"Egg";
                string title=moo?Label("召唤"+child.Title,"Call "+english[child.Title]):
                    Label(child.Title+"蛋",english[child.Title]+" Egg");
                string help=moo?
                    Label("初始召唤几率。其余几率自动调整，合计 100%。","Initial call chance. The other chances adjust to total 100%."):
                    i==0?Label("初始产蛋几率。其余几率自动调整，合计 100%。","Initial egg chance. The other chances adjust to total 100%."):
                    Label("初始产蛋几率。食物、环境等仍会影响后续几率。","Initial egg chance. Diet and environment still affect it.");
                var option=new Option("RanchBirth_"+parent+"_"+tag,adults[parent],title,help,
                    0,1000,stock[i],examples[i],1,"%",10,jsonScale:10){
                    BirthGroup=group,BirthTag=tag,BirthWeight=weights[i]/100f
                }.WithIcon(moo?child.Id:tag);
                group[i]=option;
                options.Add(option);
            }
        }
        // Largest remainder, in tenths of a percent. Original weights (e.g.
        // 98 + 2 + 2) are not necessarily percentages. Break ties in game order.
        static int[] Shares(int[] weights,int total) {
            var result=new int[weights.Length];
            var remainders=new int[weights.Length];
            int sum=0,left=total;
            foreach(int w in weights) sum+=w;
            if(sum==0) return result;
            for(int i=0;i<weights.Length;i++) {
                result[i]=weights[i]*total/sum;
                remainders[i]=weights[i]*total%sum;
                left-=result[i];
            }
            while(left-->0) {
                int best=0;
                for(int i=1;i<weights.Length;i++)
                    if(remainders[i]>remainders[best]) best=i;
                result[best]++;
                remainders[best]=-1;
            }
            return result;
        }
        // If a DLC was disabled after saving, match the game's remaining
        // distribution without overwriting the saved choices on window open.
        internal static int VisibleChance(Settings s,Option target,Predicate<Option> available) {
            var group=target.BirthGroup;
            if(group.Length==3 && group[2].BirthTag=="SquirrelAquaticEgg" &&
                s.GetOrStock(group[2])>0 && !available(group[2])) {
                var weights=new[]{s.GetOrStock(group[0]),s.GetOrStock(group[1])};
                if(weights[0]+weights[1]==0) return target.Stock;
                return Shares(weights,1000)[target==group[0]?0:1];
            }
            return s.GetOrStock(target);
        }
        // Capture once per gesture. Rounding a previous frame again would
        // progressively lose rare variants, especially after crossing 100%.
        internal static int[] Others(Settings s,Option target,Predicate<Option> available) {
            var group=target.BirthGroup;
            var weights=new int[group.Length];
            for(int pass=0;pass<3;pass++) {
                int sum=0;
                for(int i=0;i<weights.Length;i++) {
                    Option o=group[i];
                    if(o==target || (available!=null && !available(o))) continue;
                    weights[i]=pass==0?s.GetOrStock(o):pass==1?o.Stock:1;
                    sum+=weights[i];
                }
                if(sum>0) return weights;
            }
            throw new InvalidOperationException("No alternative to "+target.Key);
        }
        internal static void SetChance(Settings s,Option target,int value,int[] weights) {
            var group=target.BirthGroup;
            int n=target.Clamp(value);
            var values=Shares(weights,1000-n);
            for(int i=0;i<group.Length;i++)
                s.Set(group[i],group[i]==target?n:values[i]);
        }
        internal static void Validate(Settings s) {
            foreach(Option first in Option.All) {
                if(first.BirthGroup==null || first.BirthGroup[0]!=first) continue;
                int sum=0;
                foreach(Option o in first.BirthGroup) sum+=s.GetOrStock(o);
                if(sum!=1000) throw new InvalidDataException("Invalid offspring total: "+first.BuildingId);
            }
        }

        // Intake is in tenths of a kg/cycle or whole g/cycle, yield in tenths
        // of a percent. Mixed diets and grazing scale each native recipe.
        void Register() {
            Adult("Hatch","好吃哈奇","Hatch");
            Adult("HatchHard","石壳哈奇","Stone Hatch");
            Intake("矿物食量","Mineral intake",1400);
            Yield("岩石转煤率","Rock to coal",500,"Basalt");
            Yield("矿石转煤率","Ore to coal",250,"!Basalt");
            Adult("HatchVeggie","草质哈奇","Sage Hatch");
            Intake("食量倍率","Food intake");
            Yield("转煤率","Coal yield",1000);
            Adult("HatchMetal","光滑哈奇","Smooth Hatch");
            Intake("金属矿石食量","Ore intake",1000);
            Yield("矿石转金属率","Metal recovery",750);
            Adult("Drecko","毛鳞壁虎","Drecko");
            Intake("啃食量倍率","Grazing");
            Yield("磷矿产量倍率","Phosphorite yield");
            Adult("DreckoPlastic","滑鳞壁虎","Glossy Drecko");
            Intake("啃食量倍率","Grazing");
            Yield("磷矿产量倍率","Phosphorite yield");
            Adult("Pacu","帕库鱼","Pacu");
            Intake("食量倍率","Food intake");
            Yield("污染土产量倍率","Polluted Dirt yield");
            Adult("PacuTropical","热带帕库鱼","Tropical Pacu");
            Intake("食量倍率","Food intake");
            Yield("污染土产量倍率","Polluted Dirt yield");
            Adult("PacuCleaner","大嘴鱼","Gulp Fish");
            Intake("食量倍率","Food intake");
            Yield("污染土产量倍率","Polluted Dirt yield");
            Adult("Puft","喷浮飞鱼","Puft");
            Intake("污染氧消耗量","Polluted O₂ intake",500);
            Yield("菌泥转化率","Slime yield",950);
            Adult("PuftAlpha","贵族飞鱼","Puft Prince");
            Intake("气体消耗量","Gas intake",300);
            Yield("气体转化率","Gas conversion",100);
            Adult("PuftOxylite","厚壳飞鱼","Dense Puft");
            Intake("氧气消耗量","Oxygen intake",500);
            Yield("氧石转化率","Oxylite yield",950);
            Adult("PuftBleachstone","洁净飞鱼","Squeaky Puft");
            Intake("氯气消耗量","Chlorine intake",300);
            Yield("漂白石转化率","Bleach Stone yield",950);
            Adult("Oilfloater","浮油生物","Slickster");
            Intake("二氧化碳消耗量","CO₂ intake",200);
            Yield("原油转化率","Crude Oil yield",500);
            Adult("OilfloaterHighTemp","熔岩浮油生物","Molten Slickster");
            Intake("二氧化碳消耗量","CO₂ intake",200);
            Yield("石油转化率","Petroleum yield",500);
            Adult("OilfloaterDecor","长毛浮油生物","Longhair Slickster");
            Intake("氧气消耗量","Oxygen intake",300);
            Adult("Crab","抛壳蟹","Pokeshell");
            Intake("食量","Food intake",700);
            Yield("沙子转化率","Sand yield",500);
            Adult("CrabWood","木壳蟹","Oakshell");
            Intake("食量","Food intake",700);
            Yield("沙子转化率","Sand yield",250);
            Adult("CrabFreshWater","沙泥蟹","Sanishell");
            Intake("食量","Food intake",150);
            Yield("沙子转化率","Sand yield",667);
            Adult("Squirrel","树鼠","Pip");
            Intake("食量倍率","Food intake");
            Yield("泥土产量倍率","Dirt yield");
            Adult("SquirrelHug","毛绒树鼠","Cuddle Pip");
            Intake("食量倍率","Food intake");
            Yield("泥土产量倍率","Dirt yield");
            Adult("SquirrelAquatic","树鼠鱼","Merpip");
            Intake("食量倍率","Food intake");
            Yield("壳灰岩产量倍率","Coquina yield");
            Adult("Mole","锹环田鼠","Shove Vole");
            Intake("食量","Food intake",48000);
            Yield("方块转化率","Tile yield",500);
            Adult("MoleDelicacy","珍馐田鼠","Delecta Vole");
            Intake("食量","Food intake",48000);
            Yield("方块转化率","Tile yield",500);
            Adult("LightBug","发光虫","Shine Bug");
            Intake("食量","Food intake",166,"*",true);
            Adult("LightBugOrange","阳光虫","Sun Bug");
            Intake("食量","Food intake",250,"*",true);
            Adult("LightBugPurple","皇家虫","Royal Bug");
            Intake("食量","Food intake",10);
            Adult("LightBugPink","珊瑚虫","Coral Bug");
            Intake("食量","Food intake",10);
            Adult("LightBugBlue","天蓝虫","Azure Bug");
            Intake("食量","Food intake",10);
            Adult("LightBugBlack","深渊虫","Abyss Bug");
            Intake("食量","Food intake",10);
            Adult("LightBugCrystal","光耀虫","Radiant Bug");
            Intake("食量","Food intake",10);
            Adult("Moo","释气海牛","Gassy Moo");
            Intake("食量倍率","Food intake");
            Yield("天然气产量倍率","Natural Gas yield");
            Adult("DieselMoo","魁梧海牛","Husky Moo");
            Intake("食量倍率","Food intake");
            Yield("二氧化碳产量倍率","CO₂ yield");
            Adult("DivergentBeetle","甜素甲虫","Sweetle");
            Intake("硫食量","Sulfur intake",200);
            Yield("蔗糖转化率","Sucrose yield",500);
            Adult("DivergentWorm","虫果果虫","Grubgrub");
            Intake("硫食量","Sulfur intake",500,"Sulfur");
            Yield("硫转泥巴率","Sulfur to Mud",100,"Sulfur");
            Intake("蔗糖食量","Sucrose intake",300,"Sucrose");
            Yield("蔗糖转泥巴率","Sucrose to Mud",1000,"Sucrose");
            Adult("Staterpillar","电弧蛞蝓","Plug Slug");
            Intake("矿石食量","Ore intake",600);
            Yield("氢气转化率","Hydrogen yield",50);
            Adult("StaterpillarGas","烟雾蛞蝓","Smog Slug");
            Intake("矿石食量","Ore intake",300);
            Yield("氢气转化率","Hydrogen yield",50);
            Adult("StaterpillarLiquid","海绵蛞蝓","Sponge Slug");
            Intake("矿石食量","Ore intake",300);
            Yield("氢气转化率","Hydrogen yield",50);
            Adult("BeeHive","辐射蜂巢","Beeta Hive");
            Intake("铀矿消耗量","Uranium Ore intake",100);
            Yield("浓缩铀转化率","Enriched Uranium yield",900);
            Adult("WoodDeer","狐鹿","Flox");
            Intake("食量倍率","Food intake");
            Yield("泥土产量倍率","Dirt yield");
            Adult("GlassDeer","碎晶狐鹿","Shatter Flox");
            Intake("食量倍率","Food intake");
            Yield("泥土产量倍率","Dirt yield");
            Adult("IceBelly","绒犸兔","Bammoth");
            Intake("食量倍率","Food intake");
            Yield("碎糜产量倍率","Bammoth Patty yield");
            Adult("GoldBelly","皇犸兔","Regal Bammoth");
            Intake("食量倍率","Food intake");
            Yield("碎糜产量倍率","Bammoth Patty yield");
            Adult("Seal","栓角海豹","Spigot Seal");
            Intake("食量倍率","Food intake");
            Yield("乙醇产量倍率","Ethanol yield");
            Adult("Stego","尖块兽","Lumb");
            Intake("食量倍率","Food intake");
            Yield("泥炭产量倍率","Peat yield");
            Adult("AlgaeStego","叶块兽","Blum Lumb");
            Intake("食量倍率","Food intake");
            Yield("藻类产量倍率","Algae yield");
            Adult("Chameleon","逸蜥","Dartle");
            Intake("食量倍率","Food intake");
            Yield("漂白石产量倍率","Bleach Stone yield");
            Adult("Raptor","霸王鹦","Rhex");
            Intake("食量倍率","Food intake");
            Yield("浓盐冰产量倍率","Brine Ice yield");
            Adult("PrehistoricPacu","颚鱼","Jawbo");
            Intake("食量倍率","Food intake");
            Yield("铁锈产量倍率","Rust yield");
            Adult("Snail","缓螺","Slogo");
            Intake("盐食量","Salt intake",1000);
            Yield("泥土转化率","Dirt yield",500);
            Adult("SnailIron","金螺","Gildgo");
            Intake("硫食量","Sulfur intake",1000);
            Yield("黑曜石转化率","Obsidian yield",500);
            Adult("ParrotFish","灯喙鱼","Beakon");
            Intake("食量倍率","Food intake");
            Yield("石灰产量倍率","Lime yield");
            Adult("PufferFish","鼓气鱼","Blowter");
            Intake("食量倍率","Food intake");
            Yield("氧气产量倍率","Oxygen yield");
            Adult("SeaHorse","海马","Seaquine");
            Intake("珍珠食量","Pearl intake",3125,"*",true);
            Yield("菌泥产量倍率","Slime yield");
            Adult("SeaTurtle","矿甲龟","Orehull");
            Intake("食量倍率","Food intake");
            Yield("污染泥产量倍率","Polluted Mud yield");
            Adult("Squid","彩斑鱿","Glo Squid");
            Intake("啃食量倍率","Grazing");
            Yield("深渊晶石产量倍率","Abyssalite yield");

            Eggs("Hatch",new[]{"Hatch","HatchHard","HatchVeggie"},98,2,2);
            // The original two keys still control the mineral recipe alone.
            // Keep the three egg sliders together with those familiar rows.
            current=adults["Hatch"];
            Intake("非矿物食量倍率","Edible food intake",0,"!Sand");
            Yield("食物转煤率","Food to coal",750,"!Sand");
            Eggs("HatchHard",new[]{"Hatch","HatchHard","HatchMetal"},32,65,2);
            Eggs("HatchVeggie",new[]{"Hatch","HatchVeggie"},33,67);
            Eggs("HatchMetal",new[]{"Hatch","HatchHard","HatchMetal"},11,22,67);
            Eggs("Drecko",new[]{"Drecko","DreckoPlastic"},98,2);
            Eggs("DreckoPlastic",new[]{"Drecko","DreckoPlastic"},35,65);
            Eggs("Pacu",new[]{"Pacu","PacuTropical","PacuCleaner"},98,2,2);
            Eggs("PacuTropical",new[]{"Pacu","PacuTropical","PacuCleaner"},32,65,2);
            Eggs("PacuCleaner",new[]{"Pacu","PacuCleaner","PacuTropical"},32,65,2);
            Eggs("Puft",new[]{"Puft","PuftAlpha","PuftOxylite","PuftBleachstone"},98,2,2,2);
            Eggs("PuftAlpha",new[]{"Puft","PuftAlpha"},98,2);
            Eggs("PuftOxylite",new[]{"Puft","PuftAlpha","PuftOxylite"},31,2,67);
            Eggs("PuftBleachstone",new[]{"Puft","PuftAlpha","PuftBleachstone"},31,2,67);
            Eggs("Oilfloater",new[]{"Oilfloater","OilfloaterHighTemp","OilfloaterDecor"},98,2,2);
            Eggs("OilfloaterHighTemp",new[]{"Oilfloater","OilfloaterHighTemp","OilfloaterDecor"},33,66,2);
            Eggs("OilfloaterDecor",new[]{"Oilfloater","OilfloaterHighTemp","OilfloaterDecor"},33,2,66);
            Eggs("Crab",new[]{"Crab","CrabWood","CrabFreshWater"},97,2,1);
            Eggs("CrabWood",new[]{"Crab","CrabWood","CrabFreshWater"},32,65,2);
            Eggs("CrabFreshWater",new[]{"Crab","CrabWood","CrabFreshWater"},32,2,65);
            Eggs("Squirrel",new[]{"Squirrel","SquirrelHug","SquirrelAquatic"},98,2,0);
            Eggs("SquirrelHug",new[]{"Squirrel","SquirrelHug","SquirrelAquatic"},35,65,0);
            Eggs("Mole",new[]{"Mole","MoleDelicacy"},98,2);
            Eggs("MoleDelicacy",new[]{"Mole","MoleDelicacy"},32,65);
            Eggs("LightBug",new[]{"LightBug","LightBugOrange"},98,2);
            Eggs("LightBugOrange",new[]{"LightBug","LightBugOrange","LightBugPurple"},33,66,2);
            Eggs("LightBugPurple",new[]{"LightBugOrange","LightBugPurple","LightBugPink"},33,66,2);
            Eggs("LightBugPink",new[]{"LightBugPurple","LightBugPink","LightBugBlue"},33,66,2);
            Eggs("LightBugBlue",new[]{"LightBugPink","LightBugBlue","LightBugBlack"},33,66,2);
            Eggs("LightBugBlack",new[]{"LightBugBlue","LightBugBlack","LightBugCrystal"},33,66,2);
            Eggs("LightBugCrystal",new[]{"LightBugCrystal","LightBug"},98,2);
            Eggs("Moo",new[]{"Moo","DieselMoo"},98,2);
            Eggs("DieselMoo",new[]{"Moo","DieselMoo"},30,60);
            Eggs("DivergentBeetle",new[]{"DivergentBeetle","DivergentWorm"},98,2);
            Eggs("DivergentWorm",new[]{"DivergentBeetle","DivergentWorm"},33,67);
            Eggs("Staterpillar",new[]{"Staterpillar","StaterpillarGas","StaterpillarLiquid"},98,2,2);
            Eggs("StaterpillarGas",new[]{"Staterpillar","StaterpillarGas","StaterpillarLiquid"},32,66,2);
            Eggs("StaterpillarLiquid",new[]{"Staterpillar","StaterpillarGas","StaterpillarLiquid"},32,2,66);
            Eggs("WoodDeer",new[]{"WoodDeer","GlassDeer"},98,2);
            Eggs("GlassDeer",new[]{"WoodDeer","GlassDeer"},35,65);
            Eggs("IceBelly",new[]{"IceBelly","GoldBelly"},100,0);
            Eggs("GoldBelly",new[]{"IceBelly","GoldBelly"},2,98);
            Eggs("Stego",new[]{"Stego","AlgaeStego"},98,2);
            Eggs("AlgaeStego",new[]{"Stego","AlgaeStego"},35,65);
            Eggs("Snail",new[]{"Snail","SnailIron"},99,1);
            Eggs("SnailIron",new[]{"Snail","SnailIron"},35,65);
        }
    }
}
