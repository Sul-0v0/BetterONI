using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace OxygenOptional {
    internal static partial class SpaceQuality {
        static void RocketShown(ClusterMapVisualizer __instance,ClusterGridEntity ___entity,ClusterRevealLevel ___lastRevealLevel) {
            var craft=___entity as Clustercraft;
            if(craft==null || __instance.animContainer==null) return;
            var badge=__instance.GetComponent<SpaceEngineBadge>();
            bool visible=___lastRevealLevel==ClusterRevealLevel.Visible;
            if(badge==null && visible) badge=__instance.gameObject.AddComponent<SpaceEngineBadge>();
            if(badge!=null) badge.Bind(__instance,craft,visible);
        }

        static void AddUnload(RocketModuleCluster __instance) {
            __instance.Subscribe((int)GameHashes.RefreshUserMenu,delegate(object ignored) {
                if(__instance==null || !Grounded(__instance.CraftInterface)) return;
                var target=__instance.CraftInterface;
                var bays=Bays(target);
                if(bays.Count>0)
                    SupplyQuality.ActionButton(__instance,"action_empty_contents","卸下工艺品",
                        "查看本火箭可卸下的 "+bays.Count+" 件工艺品。",delegate { Offer(target); });
            });
        }
        static bool Grounded(CraftModuleInterface craft) {
            if(craft==null || craft.CurrentPad==null) return false;
            var rocket=craft.GetComponent<Clustercraft>();
            return rocket!=null && !rocket.Exploding && !rocket.LaunchRequested && rocket.Status==Clustercraft.CraftStatus.Grounded;
        }
        internal static List<ArtifactModule> Bays(CraftModuleInterface craft) {
            var result=new List<ArtifactModule>();
            if(!Grounded(craft)) return result;
            foreach(var reference in craft.ClusterModules) {
                var module=reference==null?null:reference.Get();
                if(module==null || module.CraftInterface!=craft || !module.gameObject.activeInHierarchy) continue;
                var bay=module.GetComponent<ArtifactModule>();
                if(bay==null || bay.GetActiveRequest!=null || bay.Occupant==null || !bay.Occupant.activeInHierarchy) continue;
                if(!result.Contains(bay)) result.Add(bay);
            }
            return result;
        }
        internal static void Offer(CraftModuleInterface craft) {
            var bays=Bays(craft);
            if(bays.Count==0) return;
            var occupants=new List<GameObject>();
            var names=new List<string>();
            foreach(var bay in bays) {
                var item=bay.Occupant;
                occupants.Add(item);
                names.Add(item.GetComponent<KPrefabID>().PrefabTag.ProperNameStripLink());
            }
            SupplyDialog.Show("卸下工艺品 · "+craft.GetComponent<Clustercraft>().Name,437,delegate(SupplyDialog d) {
                d.Line("共 "+names.Count+" 件。起飞、换货或已卸载的舱会跳过。",20,54,506,Controls.Tip);
                var labels=new TMPro.TextMeshProUGUI[6];
                for(int i=0;i<labels.Length;i++) labels[i]=d.Line("",20,94+i*34,506,Controls.Label);
                d.Pages(names.Count,labels.Length,316,delegate(int start) {
                    for(int i=0;i<labels.Length;i++) {
                        int n=start+i;
                        labels[i].text=n<names.Count?(n+1)+"　"+names[n]:"";
                    }
                });
                d.Btn("确认卸下",390,136,Controls.Rose,delegate {
                    d.Deactivate();
                    var valid=Bays(craft);
                    for(int i=0;i<bays.Count;i++) {
                        var bay=bays[i];
                        if(bay!=null && valid.Contains(bay) && bay.Occupant!=null && bay.Occupant==occupants[i] &&
                           Grounded(craft)) bay.OrderRemoveOccupant();
                    }
                    foreach(var bay in valid) if(bay!=null) Game.Instance.userMenu.Refresh(bay.gameObject);
                });
            });
        }
    }

    public sealed class SpaceEngineBadge : MonoBehaviour {
        Clustercraft craft;
        ClusterMapVisualizer view;
        int change=-1,launch=-1,land=-1;
        bool visible;
        Image icon;
        GameObject mount;
        internal void Bind(ClusterMapVisualizer owner,Clustercraft next,bool show) {
            if(craft==next && visible==show) return;
            if(craft!=next) {
                Disconnect();
                craft=next;
                change=craft.Subscribe((int)GameHashes.RocketModuleChanged,Refresh);
                launch=craft.Subscribe((int)GameHashes.RocketLaunched,Refresh);
                land=craft.Subscribe((int)GameHashes.RocketLanded,Refresh);
            }
            view=owner;
            visible=show;
            Refresh(null);
        }
        void Disconnect() {
            if(craft==null) return;
            if(change!=-1) craft.Unsubscribe(change);
            if(launch!=-1) craft.Unsubscribe(launch);
            if(land!=-1) craft.Unsubscribe(land);
            change=launch=land=-1;
        }
        void OnDestroy() { Disconnect(); }
        void Refresh(object data) {
            if(mount!=null) mount.SetActive(false);
            if(!visible || view==null || view.animContainer==null || craft==null || craft.ModuleInterface==null) return;
            var engine=craft.ModuleInterface.GetEngine();
            if(engine==null) return;
            var art=Def.GetUISprite(engine.gameObject,"ui",false);
            if(art.first==null) return;
            if(icon==null) {
                var rt=Controls.Rect(view.animContainer,"OO-Engine",0,0,32,32);
                mount=rt.gameObject;
                rt.pivot=rt.anchorMax=rt.anchorMin=Vector2.one*.5f;
                rt.anchoredPosition=new Vector2(0,-35);
                Controls.Paint(rt,new Color(.10f,.12f,.18f,.92f),true);
                var inner=Controls.Rect(rt,"Icon",0,0,0,0);
                Controls.Stretch(inner,3);
                icon=inner.gameObject.AddComponent<Image>();
                icon.preserveAspect=true;
                icon.raycastTarget=false;
            }
            icon.sprite=art.first;
            icon.color=art.second;
            mount.SetActive(true);
        }
    }
}
