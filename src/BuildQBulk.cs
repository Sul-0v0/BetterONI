using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace OxygenOptional {
    // Extensions are registered through the loaded Settings Change Tool's own
    // mode registry. It remains the owner of the hotkey, drag, label and cursor.
    internal static class BuildBulkActions {
        const string Namespace="PeterHan.BulkSettingsChange.";
        const string Hide="OxygenOptional.Hide", Empty="OxygenOptional.Bottles";
        static Type tool,button;
        static MethodInfo menu,key,available,hide;
        static ConstructorInfo constructor;
        static FieldInfo modes;
        static object hideMode,emptyMode;
        static bool bottles;
        static string current;
        static int world;
        static readonly HashSet<GameObject> seen=new HashSet<GameObject>();
        static readonly Dictionary<SimHashes,List<Dumpable>> groups=new Dictionary<SimHashes,List<Dumpable>>();
        static Type Loaded(string name){
            foreach(var assembly in AppDomain.CurrentDomain.GetAssemblies()){
                var type=assembly.GetType(name,false);
                if(type!=null) return type;
            }
            return null;
        }
        internal static void Install(Harmony h,Settings settings) {
            tool=Loaded(Namespace+"BulkChangeTool");
            var type=Loaded(Namespace+"BulkToolMode");
            var panel=Loaded(Namespace+"BulkParameterMenu");
            if(tool==null || type==null || panel==null) return;
            bottles=settings.Get("EmptyBottles")==1;
            button=settings.Get("BulkHideIcons")==1?Loaded("SuppressNotifications.SuppressionButton"):null;
            if(button!=null){
                available=AccessTools.Method(button,"AreSuppressable",Type.EmptyTypes);
                hide=AccessTools.Method(button,"OnSuppressClick",Type.EmptyTypes);
                if(available==null || available.ReturnType!=typeof(bool) || hide==null) button=null;
            }
            if(button==null && !bottles) return;
            menu=AccessTools.PropertyGetter(panel,"Instance");
            key=AccessTools.PropertyGetter(panel,"SelectedKey");
            modes=AccessTools.Field(type,"MODES");
            constructor=AccessTools.Constructor(type,new[]{typeof(string),typeof(LocString),typeof(LocString)});
            if(menu==null || key==null || modes==null || constructor==null)
                throw new MissingMemberException("Unsupported Settings Change Tool version");
            h.Patch(AccessTools.DeclaredMethod(typeof(DragTool),"OnLeftClickUp"),
                prefix:Hook("Start"),postfix:Hook("End"),finalizer:Hook("Clear"));
            h.Patch(AccessTools.DeclaredMethod(tool,"OnDragTool"),prefix:Hook("Collect"));
            h.Patch(AccessTools.DeclaredMethod(type,"AllTools"),postfix:Hook("AddModes"));
        }
        static HarmonyMethod Hook(string name){ return new HarmonyMethod(typeof(BuildBulkActions),name); }
        static void AddModes(){Entry.Attempt("register bulk actions",RegisterModes);}
        static void RegisterModes(){
            // AllTools has initialized the stock modes and returns MODES.Values.
            var dict=modes.GetValue(null) as IDictionary;
            if(dict==null) return;
            if(button!=null && !dict.Contains(Hide)) {
                hideMode=constructor.Invoke(new object[]{Hide,new LocString("隐藏图标"),new LocString("已隐藏")});
                dict.Add(Hide,hideMode);
            }
            if(bottles && !dict.Contains(Empty)) {
                emptyMode=constructor.Invoke(new object[]{Empty,new LocString("清空地面液瓶"),new LocString("选择液体")});
                dict.Add(Empty,emptyMode);
            }
        }
        // The tool can retain an old selection, or another mod can own the same key.
        // Check once per gesture before suppressing any of its cell callbacks.
        static bool OwnMode(string selected) {
            object mode=selected==Hide && button!=null?hideMode:selected==Empty && bottles?emptyMode:null;
            if(mode==null) return false;
            var dict=modes.GetValue(null) as IDictionary;
            return dict!=null && dict.Contains(selected) && ReferenceEquals(dict[selected],mode);
        }
        static void Start(DragTool __instance) {
            if(!tool.IsInstanceOfType(__instance)) return;
            Clear(__instance);
            if(!__instance.Dragging) return;
            var target=menu.Invoke(null,null);
            if(target==null || ClusterManager.Instance==null) return;
            string selected=key.Invoke(target,null) as string;
            if(!OwnMode(selected)) return;
            world=ClusterManager.Instance.activeWorldId;
            current=selected;
        }
        static void Clear(DragTool __instance){
            if(!tool.IsInstanceOfType(__instance)) return;
            current=null; seen.Clear(); groups.Clear();
        }
        static bool Collect(int __0){
            if(current!=Hide && current!=Empty) return true;
            int cell=__0;
            if(!Grid.IsValidCell(cell) || Grid.WorldIdx[cell]!=world || Grid.Visible[cell]==0) return false;
            if(current==Hide) for(int layer=0;layer<(int)ObjectLayer.NumLayers;layer++){
                var go=Grid.Objects[cell,layer];
                if(go!=null) Suppress(go);
            }
            var first=Grid.Objects[cell,(int)ObjectLayer.Pickupables];
            var item=first==null?null:first.GetComponent<Pickupable>();
            if(item!=null) for(var n=item.objectLayerListItem;n!=null;n=n.nextItem){
                var go=n.gameObject;
                if(go==null) continue;
                if(current==Hide){ Suppress(go); continue; }
                var d=go.GetComponent<Dumpable>();
                if(d==null) continue;
                var pe=go.GetComponent<PrimaryElement>();
                if(pe==null || !SupplyBottleTool.CanDump(d,pe.ElementID,world) || !seen.Add(go)) continue;
                List<Dumpable> list;
                if(!groups.TryGetValue(pe.ElementID,out list)) groups.Add(pe.ElementID,list=new List<Dumpable>());
                list.Add(d);
            }
            return false;
        }
        static void Suppress(GameObject target){
            if(!seen.Add(target)) return;
            var component=target.GetComponent(button);
            if(component!=null && (bool)available.Invoke(component,null)) hide.Invoke(component,null);
        }
        static void End(DragTool __instance){
            if(current!=Empty || !tool.IsInstanceOfType(__instance)) return;
            var choices=new List<KeyValuePair<SimHashes,List<Dumpable>>>(groups);
            int here=world;
            if(choices.Count==1) {
                SupplyBottleTool.Preview(choices[0].Value.ToArray(),choices[0].Key,here);
                return;
            }
            SupplyDialog.Show("清空地面液瓶",choices.Count==0?188:430,delegate(SupplyDialog dialog){
                if(choices.Count==0){
                    dialog.Line("选区中没有可清空的地面液瓶。",20,62,506,Controls.Label);
                    return;
                }
                dialog.Line("选择一种液体，再核对数量并确认。",20,56,506,Controls.Label);
                var rows=new Button[5]; int start=0;
                for(int i=0;i<rows.Length;i++){
                    int row=i;
                    rows[i]=dialog.Btn("",20,506,Controls.Neutral,delegate {
                        var selected=choices[start+row];
                        dialog.Deactivate();
                        if(ClusterManager.Instance.activeWorldId==here)
                            SupplyBottleTool.Preview(selected.Value.ToArray(),selected.Key,here);
                    },98+i*43);
                    dialog.ui.Text(rows[i].transform,"",10,0,486,40,15,Controls.Title);
                }
                dialog.Pages(choices.Count,rows.Length,318,delegate(int offset) {
                    start=offset;
                    for(int i=0;i<rows.Length;i++){
                        int at=start+i;
                        rows[i].gameObject.SetActive(at<choices.Count);
                        if(at<choices.Count) rows[i].GetComponentInChildren<TMP_Text>().text=
                            choices[at].Key.CreateTag().ProperNameStripLink()+"　"+choices[at].Value.Count+" 瓶";
                    }
                });
            });
        }
    }
}
