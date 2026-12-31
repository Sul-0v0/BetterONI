using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using Newtonsoft.Json;
using ToggleData=ToolParameterMenu.ToggleData;
using FilterState=ToolParameterMenu.ToggleState;

namespace OxygenOptional {
    internal static class BuildPreferences {
        internal static void Install(Harmony h,Settings s) {
            if(s.Get("BuildFavorites")==1)
                Entry.Attempt("favorite buildings",delegate { FavoriteBuildings.Install(h); });
            if(s.Get("RememberToolFilters")==1)
                Entry.Attempt("tool filter preferences",delegate { ToolFilters.Install(h); });
        }

        // These are player preferences, shared by colonies like material choices.
        // Reading them never changes settings.json or creates an empty file.
        internal static T Read<T>(string file) where T:class,new() {
            string path=Path.Combine(Path.GetDirectoryName(Store.FilePath),file);
            if(!File.Exists(path)) return new T();
            return JsonConvert.DeserializeObject<T>(File.ReadAllText(path))??new T();
        }
        internal static bool Write(string file,object choices) {
            string path=Path.Combine(Path.GetDirectoryName(Store.FilePath),file);
            string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(tmp,JsonConvert.SerializeObject(choices,Formatting.Indented));
                if(File.Exists(path)) File.Replace(tmp,path,path+".bak"); else File.Move(tmp,path);
                return true;
            } catch(Exception e) {
                UnityEngine.Debug.LogWarning("[OxygenOptional] Failed to save "+file+": "+e.Message);
                try { File.Delete(tmp); } catch(IOException) {} catch(UnauthorizedAccessException) {}
                return false;
            }
        }
    }

    internal static class ToolFilters {
        const string FileName="tool-filters.json";
        static Dictionary<string,Dictionary<string,bool>> saved;
        internal static void Install(Harmony h) {
            saved=BuildPreferences.Read<Dictionary<string,Dictionary<string,bool>>>(FileName);
            h.Patch(AccessTools.DeclaredMethod(typeof(FilteredDragTool),"OnPrefabInit"),
                postfix:new HarmonyMethod(typeof(ToolFilters),"Restore"));
            // SaveUserFilters also runs when entering a pipe or wire overlay.
            // Only OnParametersChanged represents an edit in the stock tool menu.
            h.Patch(AccessTools.DeclaredMethod(typeof(FilteredDragTool),"OnParametersChanged"),
                postfix:new HarmonyMethod(typeof(ToolFilters),"Edited"));
        }
        static string Key(FilteredDragTool tool) {
            if(tool.GetType()==typeof(DigTool)) return "Dig";
            if(tool.GetType()==typeof(DeconstructTool)) return "Deconstruct";
            return null;
        }
        static void Restore(FilteredDragTool __instance,ToggleData[] ___currentFilters,
                ToggleData[] ___userSelectedFilters) {
            string key=Key(__instance);
            Dictionary<string,bool> states;
            if(key==null || !saved.TryGetValue(key,out states) || states==null ||
               ___currentFilters==null || ___userSelectedFilters==null ||
               ___currentFilters.Length!=states.Count || ___userSelectedFilters.Length!=states.Count) return;
            int selected=0;
            for(int i=0;i<___currentFilters.Length;i++) {
                var item=___currentFilters[i];
                var backup=___userSelectedFilters[i];
                bool on;
                if(item==null || backup==null || item.name!=backup.name || String.IsNullOrEmpty(item.name) ||
                   item.state==FilterState.Disabled || backup.state==FilterState.Disabled ||
                   !states.TryGetValue(item.name,out on)) return;
                if(on) selected++;
            }
            // Dig has independent checkboxes. Deconstruct requires one radio choice.
            if(key=="Deconstruct" && selected!=1) return;
            for(int i=0;i<___currentFilters.Length;i++) {
                var item=___currentFilters[i];
                item.state=___userSelectedFilters[i].state=states[item.name]?FilterState.On:FilterState.Off;
            }
        }
        static void Edited(FilteredDragTool __instance,bool ___isOverlayDriven,ToggleData[] ___userSelectedFilters) {
            if(___isOverlayDriven || ___userSelectedFilters==null) return;
            string key=Key(__instance);
            if(key==null) return;
            var choices=new Dictionary<string,bool>();
            Dictionary<string,bool> old;
            bool changed=!saved.TryGetValue(key,out old) || old==null || old.Count!=___userSelectedFilters.Length;
            foreach(var item in ___userSelectedFilters) {
                if(item==null || String.IsNullOrEmpty(item.name) || item.state==FilterState.Disabled ||
                   choices.ContainsKey(item.name)) return;
                bool previous,on=item.state==FilterState.On;
                choices.Add(item.name,on);
                if(!changed && (!old.TryGetValue(item.name,out previous) || previous!=on)) changed=true;
            }
            if(!changed) return;
            var update=new Dictionary<string,Dictionary<string,bool>>(saved);
            update[key]=choices;
            if(BuildPreferences.Write(FileName,update)) saved=update;
        }
    }
}
