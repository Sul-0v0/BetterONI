using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace OxygenOptional {
    internal static class BuildInitials {
        static readonly ConditionalWeakTable<SearchUtil.NameDescSearchTermsCache,SearchWords> Index=
            new ConditionalWeakTable<SearchUtil.NameDescSearchTermsCache,SearchWords>();
        static readonly MethodInfo assign=AccessTools.PropertySetter(typeof(SearchUtil.NameDescSearchTermsCache),"SearchTermsScore");
        static Dictionary<string,string> english;
        internal static void Install(Harmony h) {
            if(assign==null) return;
            h.Patch(AccessTools.DeclaredMethod(typeof(SearchUtil.NameDescSearchTermsCache),"Bind"),
                postfix:new HarmonyMethod(typeof(BuildInitials),"Score"));
        }
        // The installed bilingual catalog supplies names for the player's build and DLC.
        static Dictionary<string,string> ReadNames() {
            var result=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            const string start="msgctxt \"STRINGS.BUILDINGS.PREFABS.",end=".NAME\"";
            string path=Path.Combine(Application.streamingAssetsPath,"strings","strings_preinstalled_zh_klei.po");
            if(!File.Exists(path)) return result;
            try {
                using(var file=File.OpenText(path)) {
                    string s;
                    while((s=file.ReadLine())!=null) {
                        if(!s.StartsWith(start,StringComparison.Ordinal) || !s.EndsWith(end,StringComparison.Ordinal)) continue;
                        string key=s.Substring(start.Length,s.Length-start.Length-end.Length);
                        if(key.IndexOf('.')>=0) continue;
                        s=file.ReadLine();
                        if(s==null || !s.StartsWith("msgid \"",StringComparison.Ordinal) || s.Length<9) continue;
                        result[key]=System.Text.RegularExpressions.Regex.Replace(s.Substring(7,s.Length-8),"<[^>]+>","");
                    }
                }
            } catch(IOException ex) { Debug.LogWarning("[OxygenOptional] English search: "+ex.Message); }
            return result;
        }
        static void Extend(Dictionary<string,SearchUtil.BuildingDefCache> ___buildingDefSearchCaches) {
            if(Localization.GetCurrentLanguageCode()!="zh_klei" || ___buildingDefSearchCaches==null) return;
            if(english==null) english=ReadNames();
            foreach(var pair in ___buildingDefSearchCaches) {
                var cache=pair.Value.nameDescSearchTerms;
                if(cache==null || cache.nameDesc==null || cache.nameDesc.name==null) continue;
                string name=STRINGS.UI.StripLinkFormatting(cache.nameDesc.name.text??"");
                string en;
                english.TryGetValue(pair.Key,out en);
                var words=OptionSearch.BuildingWords(pair.Key,name,en);
                Index.Remove(cache); Index.Add(cache,words);
                var terms=cache.searchTerms==null?new List<string>():new List<string>(cache.searchTerms);
                foreach(string t in words.Tokens) if(!terms.Contains(t)) terms.Add(t);
                cache.searchTerms=terms;
            }
        }
        static void Score(SearchUtil.NameDescSearchTermsCache __instance,string __0) {
            SearchWords words;
            if(String.IsNullOrWhiteSpace(__0) || __instance.Score>=79 || !Index.TryGetValue(__instance,out words)) return;
            if(words.Matches(__0))
                assign.Invoke(__instance,new object[]{new FuzzySearch.Match{score=82,token=__0}});
        }
    }
}
