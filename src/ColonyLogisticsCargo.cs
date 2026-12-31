using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Chain=ChainedBuilding.StatesInstance;
using Mode=ModularConduitPortController.Mode;
using Kind=CargoBay.CargoType;

namespace OxygenOptional {
    // Resolve the same chain and endpoints as LaunchPadMaterialDistributor.
    // No polling, simulation callbacks, pickup probes or transfer state writes.
    public sealed class OOCargoReport : KMonoBehaviour {
        protected override void OnSpawn() {
            base.OnSpawn();
            Subscribe((int)GameHashes.RefreshUserMenu,OnMenu);
        }
        void OnMenu(object data) { Button(this); }
        internal static void Button(Component source) {
            SupplyQuality.ActionButton(source,"icon_category_shipping","装卸诊断",
                "分别核对发射平台连接的端口、货舱筛选和剩余容量。只显示当前状态。",delegate {
                    Show(source,source.GetComponent<IConduitDispenser>()==null);
                });
        }
        sealed class Row {
            internal string title,detail;
            internal Row(string title,string detail) { this.title=title; this.detail=detail; }
        }
        static string Position(Component obj) {
            int x,y;
            Grid.CellToXY(Grid.PosToCell(obj.gameObject),out x,out y);
            return "("+x+", "+y+")";
        }
        static string Material(Kind type) {
            return type==Kind.Solids?"固体":type==Kind.Liquids?"液体":type==Kind.Gasses?"气体":"其他";
        }
        static string Mass(float kg) { return GameUtil.GetFormattedMass(Math.Max(0f,kg)); }
        static string Contents(Storage store) {
            return "库存 "+Mass(store.MassStored())+"　余量 "+Mass(store.RemainingCapacity());
        }
        static string Bay(CargoBayCluster bay) {
            return Material(bay.storageType)+"货舱 "+Position(bay);
        }
        sealed class Port {
            internal GameObject building;
            internal Storage store;
            internal Kind type;
            internal bool enabled,correctMode;
            internal string label;
            internal static Port Read(GameObject go,bool load) {
                var source=go.GetComponent<IConduitConsumer>();
                var sink=go.GetComponent<IConduitDispenser>();
                if(load?source==null:sink==null) return null;
                Kind type;
                if(!CargoBayConduit.ElementToCargoMap.TryGetValue(load?source.ConduitType:sink.ConduitType,out type)) return null;
                var store=load?source.Storage:sink.Storage;
                if(store==null) return null;
                var state=go.GetSMI<ModularConduitPortController.Instance>();
                var op=go.GetComponent<Operational>();
                return new Port{building=go,store=store,type=type,enabled=op==null || op.IsOperational,
                    correctMode=state==null || state.SelectedMode==Mode.Both || state.SelectedMode==(load?Mode.Load:Mode.Unload),
                    label=Material(type)+(load?"装载口 ":"卸载口 ")+Position(store)};
            }
        }
        static string Filter(Storage target,GameObject item) {
            var f=target.GetComponent<TreeFilterable>();
            if(f==null || f.AcceptedTags==null) return "无法读取筛选";
            var id=item.GetComponent<KPrefabID>();
            if(id==null) return "无法识别物料";
            if(f.AcceptedTags.Contains(id.PrefabTag)) return null;
            var categories=target.storageFilters;
            if(categories!=null && categories.Count>0 &&
               !categories.Contains(DiscoveredResources.GetCategoryForEntity(id)))
                return "未允许，类别不在清单内";
            return "筛选未允许";
        }
        // Loading checks bay filters and *user* capacity. Stock unloading
        // checks the dispenser's operational state, filter and physical room.
        // A non-operational loader can still yield materials already inside it.
        internal static string Assess(bool load,Storage target,GameObject item,float free,bool enabled) {
            string gate=Filter(target,item);
            string reason=!load && !enabled?"卸载口未运作　":"";
            reason+=gate??"筛选允许";
            if(free<=0f) return reason+(load?"　货舱已达上限":"　卸载口已满");
            reason+="　余 "+Mass(free);
            if(gate!=null || (!load && !enabled)) return reason;
            var p=item.GetComponent<Pickupable>();
            if(p==null) return reason+"　无法取货";
            var pe=p.PrimaryElement;
            if(pe!=null && pe.MassPerUnit>1f && pe.MassPerUnit>free)
                return reason+(!load && target.IsEmpty()?"　空端口可取整件":"　单件超出余量");
            return reason+(load && !enabled?"　可取口内存货":"　通过");
        }
        sealed class Stack {
            internal GameObject item;
            internal float kg;
        }
        static List<Stack> Stacks(Storage source) {
            var map=new Dictionary<Tag,Stack>();
            var list=new List<Stack>();
            for(int i=source.items.Count-1;i>=0;i--) {
                var obj=source.items[i];
                if(obj==null) continue;
                var p=obj.GetComponent<PrimaryElement>();
                if(p==null || !(p.Mass>0f)) continue;
                Tag id=obj.PrefabID();
                Stack stack;
                if(!map.TryGetValue(id,out stack)) {
                    stack=new Stack{item=obj};
                    list.Add(stack);
                    map.Add(id,stack);
                }
                stack.kg+=p.Mass;
            }
            return list;
        }
        static void Inspect(List<Row> rows,Port port,List<CargoBayCluster> bays,bool load) {
            string state=port.enabled?"可运作":load?"未运作，仍可装入已有物料":"未运作，暂停卸货";
            if(!port.correctMode) state="端口方向不匹配";
            rows.Add(new Row(port.label+"　"+state,Contents(port.store)));
            if(!port.correctMode) return;
            var fromPort=load?Stacks(port.store):null;
            int matching=0;
            foreach(var bay in bays) {
                if(bay.storageType!=port.type) continue;
                matching++;
                var stacks=load?fromPort:Stacks(bay.storage);
                var target=load?bay.storage:port.store;
                float free=load?bay.RemainingCapacity:port.store.RemainingCapacity();
                if(stacks.Count==0) rows.Add(new Row(Bay(bay)+"　"+(load?"装载口无物料":"货舱为空"),
                    load?"货舱余量 "+Mass(free)+"　检查来料和管线":"卸载口余量 "+Mass(free)));
                foreach(var stack in stacks) {
                    string item=stack.item.PrefabID().ProperNameStripLink()+" "+Mass(stack.kg);
                    string path=load?Position(port.store)+" → "+Position(bay):Position(bay)+" → "+Position(port.store);
                    rows.Add(new Row(item+"　"+path,Assess(load,target,stack.item,free,port.enabled)));
                }
            }
            if(matching==0) {
                string why="没有相容的"+Material(port.type)+"货舱";
                if(load && fromPort.Count>0) foreach(var stack in fromPort)
                    rows.Add(new Row(stack.item.PrefabID().ProperNameStripLink()+" "+Mass(stack.kg),why));
                else rows.Add(new Row(port.label,why));
            }
        }
        static void ReadPad(List<Row> rows,LaunchPad pad,List<Port> ports,bool load) {
            var bottom=pad.LandedRocket;
            var craft=bottom==null?null:bottom.CraftInterface;
            string name="发射平台 "+Position(pad);
            if(craft==null) {
                rows.Add(new Row(name,"平台没有停靠的火箭。"));
                foreach(var port in ports) rows.Add(new Row(port.label,Contents(port.store)));
                return;
            }
            var smi=pad.gameObject.GetSMI<LaunchPadMaterialDistributor.Instance>();
            string status=smi==null || !smi.IsInsideState(smi.sm.operational.hasRocket)?
                "平台尚未进入转运状态":smi.IsInsideState(smi.sm.operational.hasRocket.transferComplete)?
                "平台已完成转运":"平台正在转运";
            if(craft.HasCargoModule) status+=craft.gameObject.HasTag(GameTags.TransferringCargoComplete)?
                "　火箭清单已完成":"　火箭清单未完成";
            var bays=new List<CargoBayCluster>();
            foreach(var reference in craft.ClusterModules) {
                var module=reference==null?null:reference.Get();
                if(module==null || module.CraftInterface!=craft || !module.gameObject.activeInHierarchy) continue;
                var bay=module.GetComponent<CargoBayCluster>();
                if(bay!=null && bay.storage!=null && bay.storageType!=Kind.Entities) bays.Add(bay);
            }
            rows.Add(new Row(name+"　"+ports.Count+" 个端口　"+bays.Count+" 个货舱",status));
            foreach(var port in ports) Inspect(rows,port,bays,load);
            foreach(var bay in bays) if(!ports.Exists(p=>p.correctMode && p.type==bay.storageType)) {
                rows.Add(new Row(Bay(bay)+"　缺少"+(load?"装载":"卸载")+"口",
                    "库存 "+Mass(bay.storage.MassStored())+"　货舱余量 "+Mass(bay.RemainingCapacity)));
                if(!load) foreach(var stack in Stacks(bay.storage))
                    rows.Add(new Row(stack.item.PrefabID().ProperNameStripLink()+" "+Mass(stack.kg),"没有相容的卸载口"));
            }
            if(ports.Count==0 && bays.Count==0) rows.Add(new Row("无可核对的货舱和端口","仅检查固体、液体和气体货舱。"));
        }
        static List<Row> Scan(Component source,bool load) {
            var rows=new List<Row>();
            var module=source.GetComponent<RocketModuleCluster>();
            var pad=source.GetComponent<LaunchPad>();
            if(module!=null && module.CraftInterface!=null) pad=module.CraftInterface.CurrentPad;
            var start=pad==null?source.gameObject:pad.gameObject;
            var chain=start.GetSMI<Chain>();
            var pads=new List<LaunchPad>();
            if(pad!=null) pads.Add(pad);
            var ports=new List<Port>();
            if(chain!=null) {
                var links=HashSetPool<Chain,Chain>.Allocate();
                try {
                    chain.GetLinkedBuildings(ref links);
                    foreach(var link in links) {
                        if(link==null || link.gameObject==null) continue;
                        var other=link.GetComponent<LaunchPad>();
                        if(pad==null && other!=null) pads.Add(other);
                        var port=Port.Read(link.gameObject,load);
                        if(port!=null) ports.Add(port);
                    }
                } finally { links.Recycle(); }
            }
            ports.Sort((a,b)=>Grid.PosToCell(a.store).CompareTo(Grid.PosToCell(b.store)));
            int selected=ports.FindIndex(p=>p.building==source.gameObject);
            if(selected>0) { var first=ports[selected]; ports.RemoveAt(selected); ports.Insert(0,first); }
            if(pads.Count==0) {
                rows.Add(new Row("未连接发射平台","检查端口与平台之间的连接和延伸桥。"));
                foreach(var port in ports) rows.Add(new Row(port.label,Contents(port.store)));
            } else foreach(var p in pads) ReadPad(rows,p,ports,load);
            return rows;
        }
        internal static void Show(Component source,bool load) {
            if(source==null) return;
            var rows=Scan(source,load);
            SupplyDialog.Show("火箭装卸诊断 · "+(load?"装入货舱":"卸出货舱"),552,delegate(SupplyDialog d) {
                d.Line("按当前库存逐项核对。通过表示符合筛选和容量条件，不保证已经转运。",
                    18,53,510,Controls.Tip,14);
                d.Line(load?"货物流向　装载口坐标 → 货舱坐标":"货物流向　货舱坐标 → 卸载口坐标",
                    18,79,510,Controls.Light,14);
                var titles=new TextMeshProUGUI[5];
                var details=new TextMeshProUGUI[5];
                for(int i=0;i<titles.Length;i++) {
                    titles[i]=d.Line("",18,114+i*62,510,Controls.Label,16,true);
                    details[i]=d.Line("",28,141+i*62,500,Controls.Light,15);
                }
                d.Pages(rows.Count,titles.Length,434,delegate(int start) {
                    for(int i=0;i<titles.Length;i++) {
                        int n=start+i;
                        titles[i].text=n<rows.Count?rows[n].title:"";
                        details[i].text=n<rows.Count?rows[n].detail:"";
                    }
                });
                d.Btn("装货",145,108,load?Controls.Mint:Controls.Neutral,delegate {
                    d.Deactivate(); Show(source,true);
                });
                d.Btn("卸货",265,108,load?Controls.Neutral:Controls.Mint,delegate {
                    d.Deactivate(); Show(source,false);
                });
                d.Btn("刷新",419,108,Controls.Neutral,delegate {
                    d.Deactivate(); Show(source,load);
                });
            });
        }
    }
}
