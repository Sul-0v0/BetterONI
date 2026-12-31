using System;
using System.Reflection;
using System.Text.RegularExpressions;
using HarmonyLib;

namespace OxygenOptional {
    internal static class ChineseText {
        const string Log = "[OxygenOptional] Chinese text: ";
        const string Root = "STRINGS.";
        static Harmony patcher;

        // Do not initialize the language or fonts here. Global.Awake does that after loading mods.
        internal static void Install(Harmony harmony) {
            try {
                patcher=harmony;
                var target=AccessTools.DeclaredMethod(typeof(Localization),"Initialize",Type.EmptyTypes);
                if (target==null || !target.IsStatic || target.ReturnType!=typeof(void))
                    throw new MissingMethodException("Localization.Initialize()");
                harmony.Patch(target,postfix:new HarmonyMethod(typeof(ChineseText),"AfterInitialize") {
                    priority=Priority.Last
                });
            } catch (Exception e) { UnityEngine.Debug.LogWarning(Log+"not installed. "+e.Message); }
        }

        static bool LegacyLoaded() {
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies()) {
                if (!string.Equals(assembly.GetName().Name,"TranslateFixMod",StringComparison.OrdinalIgnoreCase)) continue;
                UnityEngine.Debug.LogWarning(Log+"TranslateFixMod.dll is loaded. Skipping corrections.");
                return true;
            }
            return false;
        }

        static void AfterInitialize() {
            try {
                string language=Localization.GetCurrentLanguageCode();
                Entry.Attempt("mod text",delegate { ModLanguage.Apply(patcher,language); });
                // A mod loaded after us may already own these translations.
                if (!ModLanguage.Supported(language) || LegacyLoaded()) return;
                if(language=="zh_klei") {
                    if(Localization.GetSelectedLanguageType()!=Localization.SelectedLanguageType.Preinstalled) return;
                    var locale=Localization.GetLocale();
                    if(locale!=null && locale.Code=="zh") ApplyRules(ChineseRules.All,Log);
                } else ApplyRules(new[]{
                    new[]{"STRINGS.COLONY_ACHIEVEMENTS.ACTIVATEGEOTHERMALPLANT.STATUSITEMS.VENT.READY_TOOLTIP",
                        "This geo vent is ready to recieve materials","This geo vent is ready to receive materials"},
                    new[]{"STRINGS.UI.BUILDINGEFFECTS.TOOLTIPS.TRANSFORMER_OUTPUT_WIRE",
                        "The <style=\"KKeyword\">Power</style> provided by the the small <style=\"KKeyword\">Output</style> will be limited to {0}.",
                        "The <style=\"KKeyword\">Power</style> provided by the small <style=\"KKeyword\">Output</style> will be limited to {0}."}
                },"[OxygenOptional] English text: ");
            } catch (Exception e) { UnityEngine.Debug.LogWarning(Log+"skipped. "+e.Message); }
        }

        static void ApplyRules(string[][] rules,string log) {
            int applied=0, unmatched=0, rejected=0, errors=0;
            foreach (string[] rule in rules) {
                try {
                    if (rule==null || rule.Length!=3 || string.IsNullOrEmpty(rule[0]) ||
                        string.IsNullOrEmpty(rule[1]) || string.IsNullOrEmpty(rule[2]) || rule[1]==rule[2]) {
                        rejected++;
                        continue;
                    }
                    string key=rule[0], oldText=rule[1], newText=rule[2];
                    FieldInfo field=FindField(key);
                    var current=field==null ? null : field.GetValue(null) as LocString;
                    // A changed key or text can indicate a newer game version or another translation.
                    if (current==null || current.key.String!=key || current.text!=oldText) {
                        unmatched++;
                        continue;
                    }
                    if (!SameTokens(oldText,newText) ||
                        Localization.ValidateTranslatedString(oldText,newText)!=Localization.TranslationError.None) {
                        rejected++;
                        continue;
                    }
                    field.SetValue(null,new LocString(newText,key));
                    ModLanguage.Registered(key,oldText,newText);
                    applied++;
                } catch (Exception e) {
                    if (++errors==1) UnityEngine.Debug.LogWarning(log+"failed at "+rule[0]+". "+e.Message);
                }
            }
            UnityEngine.Debug.Log(log+"total="+rules.Length+" applied="+applied+" unmatched="+unmatched+
                " rejected="+rejected+" errors="+errors);
        }

        static FieldInfo FindField(string key) {
            int dot=key.LastIndexOf('.');
            if (!key.StartsWith(Root,StringComparison.Ordinal) || dot<=Root.Length || dot==key.Length-1) return null;
            string typeName=Root+key.Substring(Root.Length,dot-Root.Length).Replace('.','+');
            Assembly game=typeof(Localization).Assembly;
            var type=game.GetType(typeName,false,false);
            if (type==null || type.Assembly!=game) return null;
            var field=type.GetField(key.Substring(dot+1),BindingFlags.Public|BindingFlags.Static|BindingFlags.DeclaredOnly);
            if (field==null || field.IsInitOnly || field.IsLiteral || field.FieldType!=typeof(LocString)) return null;
            return field;
        }

        // Require the same ordered sequence, including repeated placeholders, hotkeys,
        // mouse/controller actions and complete rich-text tags with their attributes.
        static readonly Regex tokens=new Regex(
            @"\{[^{}\r\n]*\}|\(ClickType/[^()\r\n]*\)|<[^<>\r\n]+>|\[[a-zA-Z0-9_]+\]|[{}<>]",
            RegexOptions.CultureInvariant);
        static bool SameTokens(string before,string after) {
            Match a=tokens.Match(before), b=tokens.Match(after);
            while (a.Success && b.Success) {
                if (a.Value!=b.Value) return false;
                a=a.NextMatch();
                b=b.NextMatch();
            }
            return !a.Success && !b.Success;
        }
    }
}
