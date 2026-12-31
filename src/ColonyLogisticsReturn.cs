using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace OxygenOptional {
    public sealed class OOGunReturn : KMonoBehaviour {
        RailGun gun;
        protected override void OnSpawn() {
            base.OnSpawn();
            gun=GetComponent<RailGun>();
            if(gun!=null) Subscribe((int)GameHashes.RefreshUserMenu,OnMenu);
        }
        void OnMenu(object data) {
            SupplyQuality.ActionButton(this,"action_empty_contents","退回物料",
                "预览并退回发射器内尚未发射的物料。保留辐射粒子，飞行中的载荷不受影响。",Open);
        }
        // Never look up a Storage by position, payload or destination. Only
        // non-firing states of this gun may release its own stored objects.
        bool Ready(Storage store) {
            if(this==null || gun==null || !gameObject.activeInHierarchy || store==null ||
               store.gameObject!=gameObject || gun.resourceStorage!=store) return false;
            var smi=gun.smi;
            if(smi==null || !smi.IsRunning()) return false;
            var sm=smi.sm;
            return smi.IsInsideState(sm.off) || smi.IsInsideState(sm.on.wait_for_storage) ||
                smi.IsInsideState(sm.on.cooldown);
        }
        sealed class Item {
            internal readonly GameObject obj;
            readonly SimHashes element;
            internal readonly float mass;
            internal readonly string text;
            internal readonly bool eligible;
            internal Item(GameObject o,PrimaryElement p,Storage store) {
                obj=o; mass=p.Mass; element=p.ElementID;
                string form=p.Element.IsSolid?"固体":p.Element.IsLiquid?"瓶装":"罐装";
                eligible=Valid(store);
                text=o.PrefabID().ProperNameStripLink()+"　"+GameUtil.GetFormattedMass(mass)+"　"+
                    GameUtil.GetFormattedTemperature(p.Temperature)+"　"+(eligible?form:"留在仓内");
            }
            internal bool Valid(Storage store) {
                if(obj==null || !obj.activeInHierarchy) return false;
                var pickup=obj.GetComponent<Pickupable>();
                var p=obj.GetComponent<PrimaryElement>();
                if(pickup==null || pickup.storage!=store || p==null || p.ElementID!=element ||
                    !(mass>0f) || p.Mass!=mass || pickup.ReservedAmount>0f) return false;
                // Stock liquid and gas chunks already are bottles/canisters.
                // No mass conversion, release command or terrain write.
                return p.Element.IsSolid || ((p.Element.IsLiquid || p.Element.IsGas) &&
                    obj.GetComponent<SubstanceChunk>()!=null && obj.PrefabID()==p.Element.tag);
            }
        }
        static List<Item> Snapshot(Storage store) {
            var result=new List<Item>();
            if(store!=null) foreach(var o in store.items) {
                if(o==null) continue;
                var p=o.GetComponent<PrimaryElement>();
                if(p!=null && p.Mass>0f) result.Add(new Item(o,p,store));
            }
            return result;
        }
        bool Return(Storage store,List<Item> preview) {
            if(!Ready(store)) return false;
            // Verify the entire preview before changing anything. Fresh arrivals
            // and replacements cannot get swept up by an old confirmation.
            var now=Snapshot(store);
            if(now.Count!=preview.Count) return false;
            for(int i=0;i<preview.Count;i++) {
                var old=preview[i];
                if(now[i].obj!=old.obj || now[i].mass!=old.mass || now[i].eligible!=old.eligible) return false;
                if(old.eligible && !old.Valid(store)) return false;
            }
            foreach(var row in preview) {
                if(!row.eligible) continue;
                if(!Ready(store) || !row.Valid(store) || !store.items.Contains(row.obj)) return false;
                // Release the identical object without exchanging germs with the building.
                store.Drop(row.obj,false);
                if(store.items.Contains(row.obj)) return false;
            }
            return true;
        }
        internal void Open() {
            if(this==null || gun==null) return;
            var store=gun.resourceStorage;
            var preview=Snapshot(store);
            float total=0f;
            foreach(var row in preview) if(row.eligible) total+=row.mass;
            bool ready=Ready(store);
            SupplyDialog.Show("星际发射器 · 退回物料",466,delegate(SupplyDialog d) {
                d.Line(!ready?"正在发射或切换状态，暂不能退料。":preview.Count==0?"仓内没有待发射物料。":
                    "可退回 "+GameUtil.GetFormattedMass(total)+"。物料会落在发射器旁，气液保持瓶装或罐装。",
                    18,52,510,Controls.Tip,15);
                d.Line("只退回清单中可取出的物料。管道仍能进料，辐射粒子和在途载荷不变。",
                    18,80,510,Controls.Light,14);
                var labels=new TextMeshProUGUI[6];
                for(int i=0;i<labels.Length;i++) labels[i]=d.Line("",20,117+i*35,506,Controls.Label);
                d.Pages(preview.Count,labels.Length,344,delegate(int start) {
                    for(int i=0;i<labels.Length;i++)
                        labels[i].text=start+i<preview.Count?preview[start+i].text:"";
                });
                var status=d.Line("",122,412,254,Controls.Tip,14);
                UnityEngine.UI.Button confirm=null;
                confirm=d.Btn("确认退料",390,136,Controls.Rose,delegate {
                    if(this!=null && Return(store,preview)) {
                        d.Deactivate();
                        if(this!=null) Game.Instance.userMenu.Refresh(gameObject);
                    } else {
                        status.text="库存或状态有变化，请重新预览。";
                        confirm.interactable=false;
                    }
                });
                confirm.interactable=ready && total>0f;
            });
        }
    }
}
