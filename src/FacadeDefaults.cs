using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace OxygenOptional {
    internal static class FacadeDefaults {
        static readonly string Default=FacadeSelectionPanel.DEFAULT_FACADE_ID;
        static Dictionary<string,string> choices;
        static string path;
        [ThreadStatic] static int copying;

        internal static void Install(Harmony h) {
            path=Path.Combine(Path.GetDirectoryName(Store.FilePath),"building-facades.json");
            choices=File.Exists(path)?JsonConvert.DeserializeObject<Dictionary<string,string>>(File.ReadAllText(path)):null;
            if(choices==null)choices=new Dictionary<string,string>();
            // Copying a building with the stock appearance may supply null. Scope
            // the entire native copy operation so even that case wins over a default.
            h.Patch(AccessTools.Method(typeof(PlanScreen),"CopyBuildingOrder",new[]{typeof(BuildingDef),typeof(string)}),
                prefix:new HarmonyMethod(typeof(FacadeDefaults),"CopyStart"),
                finalizer:new HarmonyMethod(typeof(FacadeDefaults),"CopyEnd"));
            h.Patch(AccessTools.Method(typeof(PlanScreen),"OnSelectBuilding"),
                prefix:new HarmonyMethod(typeof(FacadeDefaults),"Prefer"));
            h.Patch(AccessTools.Method(typeof(ProductInfoScreen),"ConfigureScreen",new[]{typeof(BuildingDef),typeof(string)}),
                postfix:new HarmonyMethod(typeof(FacadeDefaults),"Show"));
        }
        static void CopyStart(){copying++;}
        static void CopyEnd(){copying--;}
        internal static bool Valid(BuildingDef def,string id){
            if(def==null || String.IsNullOrEmpty(id) || def.AvailableFacades==null || !def.AvailableFacades.Contains(id))return false;
            var permit=Db.GetBuildingFacades().TryGet(id);
            return permit!=null && permit.PrefabID==def.PrefabID && permit.IsUnlocked();
        }
        static void Prefer(BuildingDef __1,ref string __2) {
            if(copying!=0 || __1==null || (!String.IsNullOrEmpty(__2) && __2!=Default))return;
            string id;
            if(choices.TryGetValue(__1.PrefabID,out id) && Valid(__1,id))__2=id;
        }
        static bool Write(string building,string id) {
            var updated=new Dictionary<string,string>(choices);
            if(id==Default)updated.Remove(building);else updated[building]=id;
            string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(tmp,JsonConvert.SerializeObject(updated,Formatting.Indented));
                if(File.Exists(path))File.Replace(tmp,path,path+".bak");else File.Move(tmp,path);
                choices=updated;
                return true;
            } catch(Exception ex) { UnityEngine.Debug.LogWarning("[OxygenOptional] Building facade write: "+ex.Message); return false; }
            finally {if(File.Exists(tmp))File.Delete(tmp);}
        }
        static void Show(ProductInfoScreen __instance,BuildingDef __0) {
            var panel=__instance.FacadeSelectionPanel;
            if(panel==null)return;
            var bar=panel.transform.Find("OO-Defaults");
            if(__0==null || __0.AvailableFacades==null || __0.AvailableFacades.Count==0) {
                if(bar!=null)bar.gameObject.SetActive(false);
                return;
            }
            if(bar!=null){bar.gameObject.SetActive(true);return;}
            var type=panel.GetComponentInChildren<TMP_Text>(true);
            if(type==null)type=__instance.GetComponentInChildren<TMP_Text>(true);
            if(type==null)return;
            var ui=new Controls(type.font);
            var root=Bar(panel.transform,"OO-Defaults");
            var set=ui.Button(root,"Set","设为默认",0,1,102,30,Controls.Mint,delegate{Update(panel,false);},14);
            var reset=ui.Button(root,"Reset","恢复默认",0,1,102,30,Controls.Neutral,delegate{Update(panel,true);},14);
            Halves(set,reset);
            set.gameObject.AddComponent<ToolTip>().SetSimpleTooltip("以后从建造菜单选择同类建筑时，使用当前外观。");
            reset.gameObject.AddComponent<ToolTip>().SetSimpleTooltip("清除此建筑的外观偏好，恢复游戏默认外观。");
        }
        internal static RectTransform Bar(Transform parent,string name) {
            var bar=Controls.Rect(parent,name,0,0,0,32);
            bar.anchorMax=Vector2.one;
            var layout=bar.gameObject.AddComponent<LayoutElement>();
            layout.minHeight=layout.preferredHeight=32;
            layout.flexibleWidth=1;
            return bar;
        }
        internal static void Halves(Button left,Button right) {
            var a=(RectTransform)left.transform;
            var b=(RectTransform)right.transform;
            a.anchorMin=Vector2.zero; a.anchorMax=new Vector2(.5f,1);
            b.anchorMin=new Vector2(.5f,0); b.anchorMax=Vector2.one;
            // The native panel already provides the margins for the whole row.
            a.offsetMin=new Vector2(0,1); a.offsetMax=new Vector2(-3,-1);
            b.offsetMin=new Vector2(3,1); b.offsetMax=new Vector2(0,-1);
        }
        static void Update(FacadeSelectionPanel panel,bool reset) {
            var key=panel.SelectedBuildingDefID;
            string id=reset?Default:panel.SelectedFacade;
            if(String.IsNullOrEmpty(key) || (id!=Default && !Valid(Assets.GetBuildingDef(key),id)))return;
            if(!Write(key,id))return;
            if(reset)panel.SelectedFacade=Default;
            PopFXManager.Instance.SpawnFX(Assets.GetSprite("icon_category_base"),reset?"已恢复默认外观":"已记住默认外观",panel.transform,Vector3.zero);
        }
    }
}
