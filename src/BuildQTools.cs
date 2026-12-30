using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace OxygenOptional {
    internal static class BuildMaterialDefaults {
        static readonly System.Reflection.FieldInfo selectors=AccessTools.Field(typeof(MaterialSelectionPanel),"materialSelectors");
        static Dictionary<string,string[]> choices;
        static string path;
        static BuildingDef active;
        static MaterialSelectionPanel panel;
        static RectTransform buttons;
        [ThreadStatic] static int copying;

        internal static void Install(Harmony h) {
            path=Path.Combine(Path.GetDirectoryName(Store.FilePath),"building-materials.json");
            choices=File.Exists(path)?Newtonsoft.Json.JsonConvert.DeserializeObject<Dictionary<string,string[]>>(File.ReadAllText(path)):null;
            if(choices==null) choices=new Dictionary<string,string[]>();
            if(selectors==null) throw new MissingFieldException("materialSelectors");
            var type=typeof(BuildMaterialDefaults);
            h.Patch(AccessTools.Method(typeof(PlanScreen),"CopyBuildingOrder",new[]{typeof(BuildingDef),typeof(string)}),
                prefix:new HarmonyMethod(type,"CopyStart"),finalizer:new HarmonyMethod(type,"CopyEnd"));
            h.Patch(AccessTools.Method(typeof(ProductInfoScreen),"SetMaterials"),
                prefix:new HarmonyMethod(type,"Close"),postfix:new HarmonyMethod(type,"Open"));
            h.Patch(AccessTools.Method(typeof(ProductInfoScreen),"ClearProduct"),prefix:new HarmonyMethod(type,"Close"));
        }
        static void CopyStart(){copying++;}
        static void CopyEnd(){copying--;}
        static void Close(){
            if(buttons!=null) buttons.gameObject.SetActive(false);
            active=null; panel=null;
        }
        static void Open(ProductInfoScreen __instance,BuildingDef __0) {
            var target=__instance.materialSelectionPanel;
            if(target==null || __0==null || __0.Mass==null || __0.Mass.Length==0 || __0.CraftRecipe==null) return;
            var list=(List<MaterialSelector>)selectors.GetValue(target);
            if(list==null || !list.Any(m=>m!=null && m.gameObject.activeSelf && m.ElementToggles.Count>1)) return;
            if(buttons==null || buttons.parent!=target.transform) {
                buttons=FacadeDefaults.Bar(target.transform,"OO-MaterialDefaults");
                var ui=new Controls(__instance.productDescriptionText.font);
                var save=ui.Button(buttons,"SaveMaterial","设为默认建材",0,1,132,30,Controls.Mint,delegate { Update(false); },14);
                var reset=ui.Button(buttons,"ResetMaterial","恢复默认建材",0,1,132,30,Controls.Neutral,delegate { Update(true); },14);
                FacadeDefaults.Halves(save,reset);
                save.gameObject.AddComponent<ToolTip>().SetSimpleTooltip("从建造菜单选择此建筑时，优先使用当前材料组合。缺料时沿用游戏选材，复制已有建筑时尊重来源。");
                reset.gameObject.AddComponent<ToolTip>().SetSimpleTooltip("清除此建筑的选材偏好，不改变已放置的蓝图。");
            }
            active=__0; panel=target;
            buttons.SetAsLastSibling();
            buttons.gameObject.SetActive(true);
            string[] preferred;
            if(copying!=0 || !choices.TryGetValue(active.PrefabID,out preferred) || preferred==null ||
                preferred.Length!=active.Mass.Length || preferred.Any(String.IsNullOrEmpty)) return;
            var slots=list.Where(m=>m!=null && m.gameObject.activeSelf).ToArray();
            if(slots.Length!=preferred.Length) return;
            for(int i=0;i<preferred.Length;i++) {
                var material=new Tag(preferred[i]);
                if(slots[i].ElementToggles.ContainsKey(material))
                    slots[i].TrySelectMaterial(material,__0.CraftRecipe,false);
            }
        }
        static void Update(bool reset) {
            if(panel==null || active==null || (!reset && !panel.AllSelectorsSelected())) return;
            var updated=new Dictionary<string,string[]>(choices);
            if(reset) updated.Remove(active.PrefabID);
            else {
                var tags=panel.GetSelectedElementAsList;
                if(tags.Count!=active.Mass.Length || tags.Any(tag=>!tag.IsValid)) return;
                updated[active.PrefabID]=tags.Select(tag=>tag.Name).ToArray();
            }
            var tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(tmp,Newtonsoft.Json.JsonConvert.SerializeObject(updated,Newtonsoft.Json.Formatting.Indented));
                if(File.Exists(path)) File.Replace(tmp,path,path+".bak"); else File.Move(tmp,path);
                choices=updated;
            } catch(Exception e) {
                UnityEngine.Debug.LogWarning("[OxygenOptional] Material preferences: "+e.Message);
                return;
            } finally { if(File.Exists(tmp)) File.Delete(tmp); }
            PopFXManager.Instance.SpawnFX(Assets.GetSprite("icon_category_base"),
                reset?"已恢复默认建材":"已记住默认建材",panel.transform,Vector3.zero);
        }
    }
}
