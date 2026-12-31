using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace OxygenOptional {
    internal static class BuildInitials {
        sealed class BuildingIndex {
            internal readonly string Id,RawName;
            internal readonly SearchWords Words;
            readonly int[] slots;
            internal BuildingIndex(string id,string raw,string english) {
                Id=id;
                RawName=raw;
                Words=OptionSearch.BuildingWords(id,STRINGS.UI.StripLinkFormatting(raw),english);
                slots=new int[Words.Tokens.Count];
            }
            internal void Merge(SearchUtil.NameDescSearchTermsCache cache) {
                // Other mods can replace or edit the terms in place. Check the
                // last known slot first, then search only for moved tokens.
                var current=cache.searchTerms;
                int count=current==null?0:current.Count;
                List<string> merged=current==null?new List<string>(slots.Length):null;
                for(int i=0;i<slots.Length;i++) {
                    string token=Words.Tokens[i];
                    if(slots[i]<count && current[slots[i]]==token) continue;
                    int j=0;
                    while(j<count && current[j]!=token) j++;
                    if(j<count) slots[i]=j;
                    else {
                        // SearchWords already deduplicates its own tokens.
                        if(merged==null) merged=new List<string>(current);
                        slots[i]=merged.Count;
                        merged.Add(token);
                    }
                }
                if(merged!=null) cache.searchTerms=merged;
            }
        }
        static readonly ConditionalWeakTable<SearchUtil.NameDescSearchTermsCache,BuildingIndex> Index=
            new ConditionalWeakTable<SearchUtil.NameDescSearchTermsCache,BuildingIndex>();
        static readonly MethodInfo assign=AccessTools.PropertySetter(typeof(SearchUtil.NameDescSearchTermsCache),"SearchTermsScore");
        static Dictionary<string,string> english;
        internal static void Install(Harmony h) {
            if(assign==null) return;
            h.Patch(AccessTools.DeclaredMethod(typeof(SearchUtil.NameDescSearchTermsCache),"Bind"),
                postfix:new HarmonyMethod(typeof(BuildInitials),"Score"));
            h.Patch(AccessTools.DeclaredMethod(typeof(SearchUtil),"MakeBuildingDefCache"),
                postfix:new HarmonyMethod(typeof(BuildInitials),"RecipeAliases"));
        }
        // Use the same recipe source as the plan screen. In particular, a DLC
        // can move these products to a different building. Never edit the def,
        // another mod's term list or the list of recipes available for building.
        static void RecipeAliases(BuildingDef __0,SearchUtil.BuildingDefCache __result) {
            if(__0==null || __0.PrefabID!=ChemicalRefineryConfig.ID ||
               Localization.GetCurrentLanguageCode()!="zh_klei" ||
               __result==null || __result.nameDescSearchTerms==null ||
               __result.recipes==null || __result.recipes.Count==0) return;
            var recipes=new List<ComplexRecipe>();
            BuildingDef.CollectFabricationRecipes(__0.PrefabID,recipes);
            bool coolant=false,gel=false;
            var coolantTag=SimHashes.SuperCoolant.CreateTag();
            var gelTag=SimHashes.ViscoGel.CreateTag();
            foreach(var recipe in recipes) {
                if(recipe.results==null) continue;
                foreach(var result in recipe.results) {
                    if(result.material==coolantTag) coolant=true;
                    if(result.material==gelTag) gel=true;
                }
            }
            if(!coolant && !gel) return;
            var cache=__result.nameDescSearchTerms;
            var terms=cache.searchTerms==null?new List<string>():new List<string>(cache.searchTerms);
            if(coolant) AddTerms(terms,"超冷 超冷液 超冷剂 CJLQY CJLQJ SUPERCOOLANT");
            if(gel) AddTerms(terms,"黏胶 粘胶 黏性凝胶 粘性凝胶 黏性凝胶流体 VISCOGEL");
            cache.searchTerms=terms;
        }
        static void AddTerms(List<string> terms,string words) {
            foreach(string word in words.Split(' ')) if(!terms.Contains(word)) terms.Add(word);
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
                // PlanScreen retains existing entries when a category opens. Only
                // newly discovered or renamed buildings need a new pinyin index.
                string raw=cache.nameDesc.name.text??"";
                BuildingIndex entry;
                if(!Index.TryGetValue(cache,out entry) || entry.Id!=pair.Key || entry.RawName!=raw) {
                    string en;
                    english.TryGetValue(pair.Key,out en);
                    var updated=new BuildingIndex(pair.Key,raw,en);
                    if(entry!=null) Index.Remove(cache);
                    entry=updated;
                    Index.Add(cache,entry);
                }
                entry.Merge(cache);
            }
        }
        static void Score(SearchUtil.NameDescSearchTermsCache __instance,string __0) {
            BuildingIndex entry;
            if(String.IsNullOrWhiteSpace(__0) || __instance.Score>=79 || !Index.TryGetValue(__instance,out entry)) return;
            if(entry.Words.Matches(__0))
                assign.Invoke(__instance,new object[]{new FuzzySearch.Match{score=82,token=__0}});
        }
    }
}
