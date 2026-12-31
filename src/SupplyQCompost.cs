using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using KSerialization;
using HarmonyLib;
using TMPro;
using UnityEngine.UI;

namespace OxygenOptional {
    internal static partial class SupplyQuality {
        static void AddPile(GameObject __0) {
            if(__0.GetComponent<Compost>()!=null) __0.AddOrGet<SupplyCompost>();
        }
        static void AddCompostItem(GameObject __0,GameObject __result) {
            // Only originals with a real stock replacement prefab get automatic handling.
            if(__result!=null && __0!=null && __0.GetComponent<Pickupable>()!=null &&
               __0.GetComponent<Compostable>()!=null) __0.AddOrGet<SupplyCompostItem>();
        }
        // Pickupable already holds its required KPrefabID. The Component.HasTag
        // extension would cross into Unity again for every individual tag.
        internal static KPrefabID Identity(Pickupable p) {
            var id=p.KPrefabID;
            return id!=null?id:p.GetComponent<KPrefabID>();
        }
        internal static bool Loose(Pickupable p) { return LooseIdentity(p)!=null; }
        internal static KPrefabID LooseIdentity(Pickupable p) {
            if(p==null || !p.isSpawned || p.storage!=null || !p.gameObject.activeInHierarchy) return null;
            var id=Identity(p);
            if(id==null || id.HasTag(GameTags.Stored) || id.HasTag(GameTags.StoredPrivate) ||
                id.HasTag(GameTags.MarkedForMove)) return null;
            // Stock TotalAmount dereferences the required primary element.
            if(!(p.ReservedAmount<=0) || p.PrimaryElement==null || !(p.TotalAmount>0) ||
                !Grid.IsValidCell(p.cachedCell) || !Grid.IsVisible(p.cachedCell)) return null;
            return id;
        }
    }

    // The native manual command replaces the original with its compost prefab.
    // Subscribe before the split, so undoing that command is authoritative even after a save.
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class SupplyCompostItem : KMonoBehaviour {
        [Serialize] bool manual;
        // The native event entry already stores a context. Share two handlers
        // across all items, retaining their pre-spawn subscription order.
        static readonly System.Action<object,object> split=(owner,data)=>((SupplyCompostItem)owner).OnSplit(data);
        static readonly System.Action<object,object> store=(owner,data)=>((SupplyCompostItem)owner).Schedule(data);
        protected override void OnPrefabInit() {
            base.OnPrefabInit();
            Subscribe((int)GameHashes.SplitFromChunk,split,this);
            Subscribe((int)GameHashes.OnStore,store,this);
        }
        protected override void OnSpawn() {
            base.OnSpawn();
            if(!manual) SupplyCompostQueue.Schedule(this,true);
        }
        void OnSplit(object sender) {
            var source=sender as Pickupable;
            if(source==null) return;
            var id=SupplyQuality.Identity(source);
            if(id!=null && id.HasTag(GameTags.Compostable)) { manual=true; return; }
            var previous=source.GetComponent<SupplyCompostItem>();
            manual=previous!=null && previous.manual;
        }
        internal void Schedule(object data) {
            // OnStore(Storage) is an entry notification. A drop sends OnStore(null).
            if(data is Storage || manual || !isSpawned) return;
            SupplyCompostQueue.Schedule(this,false);
        }
        internal Pickupable Mark(Pickupable p) {
            if(manual || !isSpawned) return null;
            var id=SupplyQuality.LooseIdentity(p);
            if(id==null || id.HasTag(GameTags.Compostable)) return null;
            var c=GetComponent<Compostable>();
            if(c==null || c.isMarkedForCompost || c.compostPrefab==null) return null;
            return EntitySplitter.Split(p,p.TotalAmount,c.compostPrefab);
        }
    }

    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class SupplyCompost : KMonoBehaviour {
        [Serialize] List<string> chosen=new List<string>();
        SupplyCompostQueue queue;
        int world;
        bool waiting;

        protected override void OnSpawn() {
            base.OnSpawn();
            Subscribe((int)GameHashes.RefreshUserMenu,OnMenu);
            if(chosen.Count==0) return;
            Register(chosen,true);
        }
        IEnumerator RetryWorld(Game game) {
            // A mod can spawn the building before placing it on a valid grid.
            // Only unplaced piles with selections need to wait for a world.
            yield return null;
            WaitForSecondsRealtime delay=null;
            while(this!=null && waiting && queue==null && chosen.Count!=0 && ReferenceEquals(game,Game.Instance)) {
                if(this.GetMyWorldId()>=0) {
                    Register(chosen,false);
                    break;
                }
                if(delay==null) delay=new WaitForSecondsRealtime(.5f);
                yield return delay;
            }
            waiting=false;
        }
        protected override void OnForcedCleanUp() {
            // KMonoBehaviour skips OnCleanUp during scene changes.
            if(queue!=null) queue.Detach(world,chosen);
            queue=null;
            waiting=false;
            base.OnForcedCleanUp();
        }
        void Register(List<string> ids,bool loading) {
            int here=this.GetMyWorldId();
            // Acquire first to keep running work for unchanged choices.
            var next=here<0 || ids.Count==0 ? null : SupplyCompostQueue.Attach(here,ids,
                queue!=null && world==here ? chosen : null,loading);
            if(queue!=null) queue.Detach(world,chosen);
            world=here;
            queue=next;
            chosen=ids;
            if(here<0 && ids.Count!=0 && !waiting) {
                waiting=true;
                StartCoroutine(RetryWorld(Game.Instance));
            }
        }
        internal void Apply(List<string> ids) {
            Register(new List<string>(ids),false);
            Game.Instance.userMenu.Refresh(gameObject);
        }
        void OnMenu(object data) {
            SupplyQuality.ActionButton(this,"action_compost","自动收料","按种类为本星地面物品添加堆肥标记。当前选中 "+chosen.Count+" 种。",Open);
        }
        internal void Open() {
            var picks=new List<string>(chosen);
            var names=new Dictionary<string,string>();
            foreach(var prefab in Assets.Prefabs) {
                if(prefab==null || prefab.GetComponent<SupplyCompostItem>()==null || prefab.HasTag(GameTags.Compostable)) continue;
                Tag tag=prefab.PrefabTag;
                if(!picks.Contains(tag.Name) && !DiscoveredResources.Instance.IsDiscovered(tag)) continue;
                names[tag.Name]=tag.ProperNameStripLink();
            }
            foreach(var id in picks) if(!names.ContainsKey(id)) names[id]=id+"（暂不可用）";
            var ids=new List<string>(names.Keys);
            ids.Sort((a,b)=>picks.Contains(b)!=picks.Contains(a)?picks.Contains(b)?1:-1:
                String.Compare(names[a],names[b],StringComparison.CurrentCulture));
            SupplyDialog.Show("堆肥堆 · 自动收料",550,delegate(SupplyDialog d) {
                d.Line("勾选后，本星地面上现有和新掉落的同类物品都会标记为堆肥。",18,52,510,Controls.Tip,15);
                d.Line("各堆肥堆共用原版收料。取消勾选后，已有标记保留，可手动撤销。",18,80,510,Controls.Light,14);
                var counter=d.Line("",126,496,218,Controls.Success);
                var rows=new Button[12];
                var shown=new string[rows.Length];
                System.Action refresh=delegate {
                    for(int i=0;i<shown.Length;i++) {
                        string id=shown[i];
                        var b=rows[i];
                        b.gameObject.SetActive(id!=null);
                        if(id==null) continue;
                        bool on=picks.Contains(id);
                        b.targetGraphic.color=on?Controls.Mint:Controls.Neutral;
                        var t=b.GetComponentInChildren<TextMeshProUGUI>(true);
                        t.text=(on?"已选　":"")+names[id];
                        t.enableAutoSizing=true; t.fontSizeMin=11; t.fontSizeMax=16;
                        t.overflowMode=TextOverflowModes.Ellipsis;
                    }
                    counter.text="已选 "+picks.Count+" 种";
                };
                for(int i=0;i<rows.Length;i++) {
                    int k=i;
                    rows[i]=d.Btn("物品 "+i,18+258*(i%2),250,Controls.Neutral,delegate {
                        string id=shown[k];
                        if(!picks.Remove(id)) picks.Add(id);
                        refresh();
                    },126+(i/2)*49);
                }
                if(ids.Count==0) d.Line("尚未发现可堆肥的物品。",20,140,506,Controls.Light);
                d.Pages(ids.Count,rows.Length,430,delegate(int start) {
                    for(int i=0;i<rows.Length;i++) shown[i]=start+i<ids.Count?ids[start+i]:null;
                    refresh();
                });
                d.Btn("确认收料",382,144,Controls.Rose,delegate {
                    d.Deactivate();
                    if(this!=null) Apply(picks);
                });
            });
        }
    }
}
