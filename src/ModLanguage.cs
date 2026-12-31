using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace OxygenOptional {
    internal static partial class ModLanguage {
        static readonly Dictionary<MethodBase,Dictionary<string,string>> sites=
            new Dictionary<MethodBase,Dictionary<string,string>>();
        static bool applied;

        // ONI chooses the language at startup, after mods load. Its default English
        // locale can report an empty code. Never consult our options menu language.
        internal static bool Supported(string code) {
            return code=="zh_klei" || code=="en" || string.IsNullOrEmpty(code);
        }
        internal static void Apply(Harmony h,string code) {
            if(applied || h==null || !Supported(code)) return;
            applied=true;
            bool zh=code=="zh_klei";
            foreach(var assembly in AppDomain.CurrentDomain.GetAssemblies()) {
                string name=assembly.GetName().Name;
                if(name=="MoveThisHere") {
                    Entry.Attempt(name,delegate { HaulingLanguage.Install(h,assembly,zh); });
                    continue;
                }
                if(name=="Auto Drop Gas Bottler and Liquid") {
                    Entry.Attempt(name,delegate {
                        var type=assembly.GetType("Auto_Drop_Gas_Bottler_and_Liquid.Patcher.Toggle");
                        string title=zh?"自动掉瓶：":"Auto-Drop: ";
                        Literals(h,type,"OnRefreshUserMenu",new Dictionary<string,string>{
                            {"Enable AutoDrop",title+State(zh,false)},
                            {"Disable AutoDrop",title+State(zh,true)},
                            {"Enables the automatic drop behavior for this bottler.",zh?"点击开启。装满后自动把瓶子放在地上。":"Click to drop full bottles automatically."},
                            {"Disables the automatic drop behavior for this bottler.",zh?"点击关闭。装满后保留瓶子，等待取用。":"Click to keep full bottles in the bottler."}
                        });
                    });
                    continue;
                }
                if(!zh) {
                    if(name=="CustomGameSettingsModifier") Entry.Attempt(name,delegate { Difficulty(assembly,false); });
                    if(name=="BetterInfoCards") Entry.Attempt(name,delegate {
                        Field(assembly.GetType("BetterInfoCards.OPTIONS+INFOCARDOPACITY"),"TOOLTIP",
                            "Opactiy of info card backgrounds.  (Base game = 90%)","Opacity of info card backgrounds.  (Base game = 90%)");
                    });
                    continue;
                }
                switch(name) {
                    case "GeyserOverlay": Entry.Attempt(name,delegate { Geysers(h,assembly); }); break;
                    case "CustomGameSettingsModifier": Entry.Attempt(name,delegate { Difficulty(assembly,true); }); break;
                    case "NoManualDelivery": Entry.Attempt(name,delegate { Manual(assembly); }); break;
                    case "ResearchQueue": Entry.Attempt(name,delegate {
                        string hotkey=STRINGS.UI.PRE_KEYWORD+"{0}"+STRINGS.UI.PST_KEYWORD;
                        Field(assembly.GetType("PeterHan.ResearchQueue.ResearchQueueStrings"),"QueueTooltip",
                            "Hold "+hotkey+" and click to add to research queue","按住 "+hotkey+" 并点击，加入研究队列。");
                    }); break;
                    case "BetterInfoCards": Entry.Attempt(name,delegate { InfoCards(assembly); }); break;
                    case "BetterLogicOverlay": Entry.Attempt(name,delegate { Logic(assembly); }); break;
                }
            }
        }

        internal static string State(bool zh,bool on) {
            return (on?"<color=#96D4B8>":"<color=#FF9087>")+
                (zh?(on?"开启":"关闭"):(on?"On":"Off"))+"</color>";
        }

        // Resolve each literal once in the named peer method. A subsequent Harmony
        // rebuild sees the incoming instructions again, including other translators.
        internal static void Literals(Harmony h,Type type,string method,Dictionary<string,string> rules) {
            if(type==null) return;
            MethodInfo found=null;
            foreach(var m in type.GetMethods(BindingFlags.Static|BindingFlags.Instance|BindingFlags.Public|
                                             BindingFlags.NonPublic|BindingFlags.DeclaredOnly)) {
                if(m.Name!=method) continue;
                if(found!=null) return;
                found=m;
            }
            if(found==null || found.IsAbstract || found.ContainsGenericParameters || sites.ContainsKey(found)) return;
            sites.Add(found,rules);
            h.Patch(found,transpiler:new HarmonyMethod(typeof(ModLanguage),"Translate"){priority=Priority.Last});
        }
        static IEnumerable<CodeInstruction> Translate(IEnumerable<CodeInstruction> instructions,MethodBase original) {
            Dictionary<string,string> rules;
            if(!sites.TryGetValue(original,out rules)) return instructions;
            var result=new List<CodeInstruction>();
            foreach(var i in instructions) {
                string text=i.operand as string, replacement;
                if(i.opcode==OpCodes.Ldstr && text!=null && rules.TryGetValue(text,out replacement))
                    result.Add(new CodeInstruction(i){operand=replacement});
                else result.Add(i);
            }
            return result;
        }

        internal static void Registered(string key,string source,string translated) {
            StringEntry old;
            if(Strings.TryGet(key,out old) && old.String==source) Strings.Add(key,translated);
        }
        static void Field(Type type,string name,string source,string translated) {
            if(type==null) return;
            var f=type.GetField(name,BindingFlags.Public|BindingFlags.Static|BindingFlags.DeclaredOnly);
            if(f==null || f.IsInitOnly || f.FieldType!=typeof(LocString)) return;
            var value=(LocString)f.GetValue(null);
            if(value==null || value.text!=source) return;
            // A peer may use the field for its side screen and a registered key
            // for PLib settings. Respect an existing translation in either place.
            string key=value.key.String;
            StringEntry entry;
            if(!string.IsNullOrEmpty(key) && Strings.TryGet(key,out entry)) {
                if(entry.String!=source) return;
                Strings.Add(key,translated);
            }
            var replacement=new LocString(translated);
            replacement.SetKey(value.key);
            f.SetValue(null,replacement);
        }

        static void Difficulty(Assembly a,bool zh) {
            const string root="CustomGameSettingsModifier.STRINGS+UI+CUSTOMGAMESETTINGSCHANGER";
            var t=a.GetType(root);
            const string warning="Changing the majority of these settings wont have an immediate effect.\nTo activate the effects:\n1. Change settings to your desired configuration.\n2. Save the game.\n3. Load that save game.\n4. Your changes should now be active.";
            Field(t,"CHANGEWARNINGTOOLTIP",warning,zh?
                "大部分设置不会立即生效。\n调整难度后，保存游戏并重新载入刚才的存档。":warning.Replace(" wont "," won't "));
            if(!zh) return;
            Field(t,"BUTTONTEXT","Change Difficulty Settings","修改难度设置");
            Field(t,"CHANGEWARNING","<color=#fec315>Most of these changes require a reload!</color>",
                "<color=#fec315>大部分改动需重新读档后生效！</color>");
            Field(a.GetType(root+"+TITLE"),"TITLETEXT","Difficulty Settings","难度设置");
            Field(a.GetType(root+"+CLOSE"),"TEXT","Close","关闭");
        }
        static void Manual(Assembly a) {
            var t=a.GetType("NoManualDelivery.STRINGS");
            Field(t,"ALLOWMANUALSTORE","Allow Manual Storage","允许手动存入");
            Field(t,"ALLOWMANUALPIKUP","Allow Manual Pickup","允许手动取走");
            string arm=STRINGS.UI.FormatAsKeyWord(STRINGS.UI.StripLinkFormatting(STRINGS.BUILDINGS.PREFABS.SOLIDTRANSFERARM.NAME));
            foreach(string label in new[]{"{SOLIDTRANSFERARM}",arm})
                Field(t,"AUTOMATABLE_TOOLTIP","Allow only if the "+label+" can't do it in a certain time",
                    "仅当"+label+"未能在指定时间内完成任务时，才允许复制人搬运。");
        }
    }
}
