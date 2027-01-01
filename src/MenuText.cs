using System;
using System.Collections.Generic;
using System.Text;

namespace OxygenOptional {
    internal static class MenuText {
        internal static bool English { get; private set; }
        static Dictionary<string,string> labels;
        static Dictionary<char,List<string>> parts;
        static Dictionary<string,string> chineseLiquids;
        internal static bool UseEnglish(string choice) {
            return choice=="en" || choice!="zh" && Localization.GetCurrentLanguageCode()!="zh_klei";
        }
        internal static void Configure(string choice) {
            English=UseEnglish(choice);
            if(labels==null) {
                labels=new Dictionary<string,string>(StringComparer.Ordinal);
                GuideEnglish.Fill(labels);
                MenuEnglish.Fill(labels);
                parts=new Dictionary<char,List<string>>();
                foreach(string key in labels.Keys) {
                    if(key.Length==0) continue;
                    List<string> list;
                    if(!parts.TryGetValue(key[0],out list)) parts[key[0]]=list=new List<string>();
                    list.Add(key);
                }
                foreach(var list in parts.Values) list.Sort((a,b)=>b.Length.CompareTo(a.Length));
                // Search both languages in either mode so a live query and its
                // review history stay valid while the window is being rebuilt.
                var index=new Dictionary<Option,string>();
                foreach(var o in Option.All)
                    index[o]=String.Join(" ",Translate(o.SectionTitle),Translate(o.Category),
                        Translate(o.BuildingTitle),Translate(o.Parameter),Translate(o.Help));
                OptionSearch.EnglishLabels=index;
            }
        }

        // A liquid's in-game name follows the game locale; its picker follows
        // the menu preference. Keep the element tag as the stable identity.
        internal static string Liquid(string id,string fallback) {
            if(chineseLiquids==null) chineseLiquids=new Dictionary<string,string>(StringComparer.Ordinal) {
                {"Brine","浓盐水"},
                {"Chlorine","液态氯"},
                {"CrudeOil","原油"},
                {"DirtyWater","污染水"},
                {"Ethanol","乙醇"},
                {"LiquidCarbonDioxide","液态二氧化碳"},
                {"LiquidGunk","粘渣油"},
                {"LiquidHydrogen","液态氢"},
                {"LiquidMethane","液态甲烷"},
                {"LiquidOxygen","液态氧"},
                {"LiquidPhosphorus","液态磷"},
                {"LiquidSulfur","液态硫"},
                {"Magma","岩浆"},
                {"Mercury","汞"},
                {"Milk","咸乳"},
                {"MoltenAluminum","熔融铝"},
                {"MoltenCarbon","熔融碳"},
                {"MoltenCobalt","熔融钴"},
                {"MoltenCopper","熔融铜"},
                {"MoltenGlass","熔融玻璃"},
                {"MoltenGold","熔融金"},
                {"MoltenIridium","熔融铱"},
                {"MoltenIron","熔融铁"},
                {"MoltenLead","熔融铅"},
                {"MoltenNickel","熔融镍"},
                {"MoltenNiobium","熔融铌"},
                {"MoltenSalt","熔融盐"},
                {"MoltenSteel","熔融钢"},
                {"MoltenSucrose","熔融蔗糖"},
                {"MoltenTungsten","熔融钨"},
                {"MoltenUranium","熔融铀"},
                {"Naphtha","液态石脑油"},
                {"NaturalResin","树脂"},
                {"NuclearWaste","液态核废料"},
                {"Petroleum","石油"},
                {"PhytoOil","植物润滑油"},
                {"RefinedLipid","生物柴油"},
                {"Resin","树液"},
                {"SaltWater","盐水"},
                {"SugarWater","花蜜"},
                {"SuperCoolant","超级冷却剂"},
                {"ViscoGel","粘性凝胶流体"},
                {"Water","水"},
            };
            string name;
            return chineseLiquids.TryGetValue(id,out name)?T(name):fallback;
        }
        internal static string ExuberantName(int index) {
            // Other settings use "Default" for the same Chinese label.
            if(English && index==0) return "Original";
            return T(Option.ByKey("ExuberantEffect").Format(index,false));
        }
        internal static string Input(string value) {
            if(!English) return value;
            if(value=="Unlimited") return Option.UnlimitedLabel;
            if(value=="Default") return "原版";
            return value;
        }
        internal static string T(string value) {
            return English?Translate(value):value;
        }
        static string Translate(string value) {
            if(String.IsNullOrEmpty(value)) return value;
            string hit;
            if(labels.TryGetValue(value,out hit)) return hit;
            // Rows with live values combine catalog labels, units and numbers.
            // Match only known fragments in the settings UI. Never pass arbitrary
            // in-game strings or the contents of search fields to this method.
            int first=0;
            while(first<value.Length && value[first]<0x3000) first++;
            if(first==value.Length) return value;
            var result=new StringBuilder(value.Length+20);
            for(int i=0;i<value.Length;) {
                char c=value[i];
                List<string> list;
                string key=null;
                if(parts.TryGetValue(c,out list)) foreach(var k in list) {
                    if(k.Length<=value.Length-i && String.CompareOrdinal(value,i,k,0,k.Length)==0) { key=k; break; }
                }
                if(key!=null) {
                    result.Append(labels[key]); i+=key.Length;
                } else {
                    if(c=='。') result.Append('.');
                    else if(c=='　') result.Append("   ");
                    else if(c!='「' && c!='」') result.Append(c);
                    i++;
                }
            }
            return result.ToString();
        }
    }
}
