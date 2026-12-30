using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace OxygenOptional {
    internal static class FallingSandOrders {
        // The simulator creates a pooled object per falling tile. Keep the order
        // outside the object so neither the pool nor a save inherits a marker.
        sealed class Column {
            internal int bottom,top,remaining;
            internal double deadline;
            internal byte world;
            internal PrioritySetting priority;
        }
        const float InactivityTimeout=3f;
        struct Tile {
            internal Column column;
            internal SimHashes element;
        }
        static readonly Dictionary<int,Tile> expected=new Dictionary<int,Tile>();
        static readonly Dictionary<GameObject,Tile> falling=new Dictionary<GameObject,Tile>();
        static readonly Dictionary<int,Tile> landed=new Dictionary<int,Tile>();
        static readonly System.Action<object> expire=Expire;

        static HarmonyMethod Hook(string name) {
            return new HarmonyMethod(typeof(FallingSandOrders),name){priority=Priority.Last};
        }
        internal static void Install(Harmony h) {
            foreach(var a in AppDomain.CurrentDomain.GetAssemblies())
                if(string.Equals(a.GetName().Name,"FallingSand",StringComparison.OrdinalIgnoreCase) ||
                   a.GetType("PeterHan.FallingSand.FallingSandPatches",false)!=null) {
                    UnityEngine.Debug.Log("[OxygenOptional] Falling Sand loaded. Leaving dig orders to it.");
                    return;
                }
            var manager=typeof(UnstableGroundManager);
            // Install the only source of new work last. Unsupported APIs leave
            // the rest inert. No frame update or changes to the mining yield.
            h.Patch(AccessTools.DeclaredMethod(typeof(Game),"OnDestroy",Type.EmptyTypes),prefix:Hook("Reset"));
            h.Patch(AccessTools.DeclaredMethod(manager,"RemoveFromPending",new[]{typeof(int)}),postfix:Hook("Settled"));
            h.Patch(AccessTools.DeclaredMethod(manager,"ReleaseGO",new[]{typeof(GameObject)}),prefix:Hook("Released"));
            h.Patch(AccessTools.DeclaredMethod(manager,"Spawn",new[]{typeof(int),typeof(Element),typeof(float),
                typeof(float),typeof(byte),typeof(int)}),postfix:Hook("Spawned"));
            h.Patch(AccessTools.DeclaredMethod(typeof(WorldDamage),"DestroyCell",new[]{typeof(int)}),postfix:Hook("Mined"));
        }

        static void Reset() {
            expected.Clear();
            falling.Clear();
            landed.Clear();
        }
        static bool Unstable(int cell,byte world) {
            return Grid.IsValidCell(cell) && Grid.WorldIdx[cell]==world && Grid.Solid[cell] &&
                !Grid.Foundation[cell] && Grid.Element[cell]!=null && Grid.Element[cell].IsUnstable;
        }
        static void Mined(int __0,bool __runOriginal) {
            if(!__runOriginal || App.isLoading || !Grid.IsWorldValidCell(__0) || !Grid.Solid[__0] ||
               Grid.Foundation[__0] || GameScheduler.Instance==null || GameClock.Instance==null) return;
            int first=Grid.CellAbove(__0);
            byte world=Grid.WorldIdx[__0];
            if(!Unstable(first,world)) return;
            var dig=Diggable.GetDiggable(__0);
            if(dig==null || !dig.WillDigTile() || dig.worker==null ||
               dig.worker.GetComponent<MinionIdentity>()==null) return;
            var priority=dig.GetComponent<Prioritizable>();
            if(priority==null) return;
            var batch=new Column{bottom=first,world=world,priority=priority.GetMasterPriority()};
            // Snapshot before the sim removes the column, including mixed stacks.
            // Stale candidates (e.g. a new support) must not match a later fall.
            for(int cell=first;Unstable(cell,world);cell=Grid.CellAbove(cell)) {
                expected[cell]=new Tile{column=batch,element=Grid.Element[cell].id};
                batch.top=cell;
                batch.remaining++;
            }
            batch.deadline=GameClock.Instance.GetTimeAsDouble()+InactivityTimeout;
            GameScheduler.Instance.Schedule("OO.ExpireFallingColumn",InactivityTimeout,expire,batch);
        }
        static void Expire(object data) {
            var batch=(Column)data;
            if(expected.Count==0 || batch.remaining==0) return;
            // The sim may release a tall stack one tile per second. Only time
            // out after a gap, keeping at most one scheduled check per column.
            if(GameClock.Instance!=null && GameScheduler.Instance!=null) {
                double delay=batch.deadline-GameClock.Instance.GetTimeAsDouble();
                if(delay>0) {
                    GameScheduler.Instance.Schedule("OO.ExpireFallingColumn",Math.Max(.05f,(float)delay),expire,batch);
                    return;
                }
            }
            for(int cell=batch.bottom;cell<=batch.top;cell=Grid.CellAbove(cell)) {
                Tile tile;
                if(expected.TryGetValue(cell,out tile) && tile.column==batch) expected.Remove(cell);
            }
        }
        static void Spawned(int __0,Element __1,List<GameObject> ___fallingObjects,bool __runOriginal) {
            Tile tile;
            if(!__runOriginal || expected.Count==0 || !expected.TryGetValue(__0,out tile)) return;
            expected.Remove(__0);
            tile.column.remaining--;
            if(__1==null || __1.id!=tile.element || ___fallingObjects==null || ___fallingObjects.Count==0) return;
            var obj=___fallingObjects[___fallingObjects.Count-1];
            if(obj==null || Grid.PosToCell(obj)!=__0) return;
            falling[obj]=tile;
            if(tile.column.remaining>0 && GameClock.Instance!=null)
                tile.column.deadline=GameClock.Instance.GetTimeAsDouble()+InactivityTimeout;
        }
        static void Released(GameObject __0,List<int> ___pendingCells) {
            Tile tile;
            if(falling.Count==0 || __0==null || !falling.TryGetValue(__0,out tile)) return;
            falling.Remove(__0);
            // A cleared or despawned object has no corresponding pending deposit.
            if(___pendingCells==null || ___pendingCells.Count==0) return;
            int cell=Grid.PosToCell(__0);
            if(___pendingCells[___pendingCells.Count-1]!=cell || !Grid.IsValidCell(cell) ||
               Grid.WorldIdx[cell]!=tile.column.world) return;
            landed[cell]=tile;
        }
        static void Settled(int __0,bool __runOriginal) {
            Tile tile;
            if(landed.Count==0 || !landed.TryGetValue(__0,out tile)) return;
            landed.Remove(__0);
            if(!__runOriginal || App.isLoading || DigTool.Instance==null || !Unstable(__0,tile.column.world) ||
               Grid.Element[__0].id!=tile.element || Diggable.Undiggable(Grid.Element[__0]) ||
               Grid.Objects[__0,(int)ObjectLayer.DigPlacer]!=null) return;
            // Vanilla already keeps some orders on their original cell. Use
            // the normal tool for unmarked destinations to honor construction
            // exclusions and retain cancellation, skill and priority handling.
            var order=DigTool.PlaceDig(__0,0);
            var priority=order==null?null:order.GetComponent<Prioritizable>();
            if(priority!=null) priority.SetMasterPriority(tile.column.priority);
        }
    }
}
