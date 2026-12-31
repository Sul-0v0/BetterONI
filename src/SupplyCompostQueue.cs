using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace OxygenOptional {
    // One on-demand worker for all worlds so a multi-asteroid load shares the same budget.
    internal sealed class SupplyCompostQueue {
        const int ChecksPerFrame=128, SplitsPerFrame=16, ScansPerFrame=4;
        sealed class Selection {
            internal int world,owners,due;
            internal Tag tag;
            internal bool requested;
        }
        static SupplyCompostQueue active;
        readonly Game game=Game.Instance;
        readonly Dictionary<int,Dictionary<string,Selection>> worlds=new Dictionary<int,Dictionary<string,Selection>>();
        readonly Queue<Selection> scans=new Queue<Selection>();
        readonly Queue<SupplyCompostItem> drops=new Queue<SupplyCompostItem>();
        Dictionary<SupplyCompostItem,int> pending=new Dictionary<SupplyCompostItem,int>();
        readonly List<Pickupable> snapshot=new List<Pickupable>();
        Selection scanning;
        int cursor;
        bool running,trimDrops,warned;

        internal static SupplyCompostQueue Attach(int world,List<string> ids,List<string> previous,bool loading) {
            if(active==null || !ReferenceEquals(active.game,Game.Instance)) active=new SupplyCompostQueue();
            var queue=active;
            Dictionary<string,Selection> choices;
            if(!queue.worlds.TryGetValue(world,out choices))
                queue.worlds.Add(world,choices=new Dictionary<string,Selection>(StringComparer.Ordinal));
            foreach(var id in ids) {
                Selection choice;
                if(!choices.TryGetValue(id,out choice))
                    choices.Add(id,choice=new Selection{world=world,tag=(Tag)id});
                ++choice.owners;
                // One scan on load. A later explicit addition can retry previously reserved items.
                if(choice.requested || (choice.owners>1 && (loading || (previous!=null && previous.Contains(id)))))
                    continue;
                choice.requested=true;
                choice.due=unchecked(Time.frameCount+(loading?2:1));
                queue.scans.Enqueue(choice);
            }
            if(queue.scans.Count!=0) queue.Start();
            return queue;
        }

        internal void Detach(int world,List<string> ids) {
            var choices=worlds[world];
            foreach(var id in ids) if(--choices[id].owners==0) choices.Remove(id);
            if(choices.Count==0) worlds.Remove(world);
            if(worlds.Count==0 && active==this) active=null;
        }

        bool Matches(SupplyCompostItem item,out Pickupable pickup) {
            pickup=null;
            Dictionary<string,Selection> choices;
            if(!worlds.TryGetValue(item.GetMyWorldId(),out choices)) return false;
            pickup=item.GetComponent<Pickupable>();
            var prefab=pickup==null?item.GetComponent<KPrefabID>():SupplyQuality.Identity(pickup);
            return prefab!=null && !prefab.pendingDestruction && prefab.PrefabTag.Name!=null &&
                choices.ContainsKey(prefab.PrefabTag.Name);
        }

        internal static void Schedule(SupplyCompostItem item,bool spawning) {
            var queue=active;
            if(queue==null || !ReferenceEquals(queue.game,Game.Instance)) return;
            if(queue.pending.ContainsKey(item)) {
                // A fresh release while waiting must still defer through the rest of this frame.
                queue.pending[item]=Time.frameCount;
                return;
            }
            Pickupable pickup;
            if(!queue.Matches(item,out pickup)) return;
            // A release callback may run before Pickupable.OnStore clears its old storage.
            if(spawning && (pickup==null || pickup.storage!=null)) return;
            queue.pending.Add(item,Time.frameCount);
            queue.drops.Enqueue(item);
            if(queue.drops.Count>2048) queue.trimDrops=true;
            queue.Start();
        }

        void Start() {
            if(running) return;
            running=true;
            game.StartCoroutine(Drain());
        }

        IEnumerator Drain() {
            try {
                while(scanning!=null || scans.Count!=0 || drops.Count!=0) {
                    yield return null;
                    if(active!=this || !ReferenceEquals(game,Game.Instance)) yield break;
                    ProcessFrame(Time.frameCount);
                }
            } finally {
                running=false;
                // Keep small buffers for normal drops, release the peak load footprint when idle.
                if(snapshot.Count==0 && snapshot.Capacity>2048) snapshot.Capacity=0;
                if(trimDrops && drops.Count==0) {
                    drops.TrimExcess();
                    pending=new Dictionary<SupplyCompostItem,int>();
                    trimDrops=false;
                }
            }
        }

        void ProcessFrame(int frame) {
            int splits=0, copies=0, available=drops.Count;
            for(int check=0; active==this && check<ChecksPerFrame && splits<SplitsPerFrame; ++check) {
                if(scanning!=null && (scanning.owners==0 || cursor==snapshot.Count)) {
                    scanning=null;
                    snapshot.Clear();
                    cursor=0;
                }
                bool canScan=scanning!=null || (copies<ScansPerFrame && scans.Count!=0 &&
                    unchecked(frame-scans.Peek().due)>=0);
                // Alternate new drops and inventory work. Never split a new item in its event frame.
                try {
                    SupplyCompostItem item;
                    Pickupable p;
                    if(available!=0 && (!canScan || (check&1)==0)) {
                        --available;
                        item=drops.Dequeue();
                        if(item!=null && pending[item]==frame) {
                            drops.Enqueue(item);
                            continue;
                        }
                        pending.Remove(item);
                        if(item==null || !Matches(item,out p)) continue;
                    } else if(canScan) {
                        if(scanning==null) {
                            ++copies;
                            Capture(scans.Dequeue());
                            continue;
                        }
                        p=snapshot[cursor];
                        snapshot[cursor++]=null; // Do not retain wrappers after processing a large batch.
                        if(p==null || p.storage!=null || p.KPrefabID==null || p.KPrefabID.pendingDestruction ||
                           p.KPrefabID.PrefabTag.Name!=scanning.tag.Name || p.GetMyWorldId()!=scanning.world) continue;
                        item=p.GetComponent<SupplyCompostItem>();
                        if(item==null || pending.ContainsKey(item)) continue;
                    } else break;
                    if(item.Mark(p)!=null) ++splits;
                } catch(Exception e) {
                    // A broken third-party prefab must not strand the remaining queue.
                    ++splits;
                    if(!warned) {
                        warned=true;
                        UnityEngine.Debug.LogWarning("[OxygenOptional] Skipped AutoCompost: "+e);
                    }
                }
            }
        }

        void Capture(Selection choice) {
            choice.requested=false;
            if(choice.owners==0) return;
            var world=ClusterManager.Instance.GetWorld(choice.world);
            if(world==null || world.worldInventory==null) return;
            var items=world.worldInventory.GetPickupables(choice.tag,false);
            if(items==null || items.Count==0) return;
            // Native inventory returns a live HashSet. EntitySplitter and storage events can mutate it.
            snapshot.AddRange(items);
            scanning=choice;
        }
    }
}
