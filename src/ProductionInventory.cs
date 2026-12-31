using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace OxygenOptional {
    // MaterialNeeds includes outstanding requests (including future tune-ups),
    // so WorldInventory.GetAmount may subtract tools that nobody has reserved.
    // Restrict this alternate count to the UI. Logistics, priorities and the
    // actual reservations of every workstation continue to use the game logic.
    internal static class ProductionInventory {
        struct Count {
            internal float Total,Free;
            internal WeightReading AllWeight,FreeWeight,ReservedWeight;
        }
        sealed class Snapshot {
            internal float Refreshed=-1f;
            internal Tag[] Exclusions;
            internal Count Value;
            internal Snapshot Filtered;
        }
        static readonly ConditionalWeakTable<WorldInventory,Snapshot> chips=new ConditionalWeakTable<WorldInventory,Snapshot>();
        static readonly ConditionalWeakTable<WorldInventory,Snapshot> fertilizer=new ConditionalWeakTable<WorldInventory,Snapshot>();
        static bool warned,enabled,weights;
        static readonly FieldInfo target=AccessTools.Field(typeof(SelectedRecipeQueueScreen),"target");
        internal static void Install(Harmony h) {
            enabled=true;
            weights=Entry.Running!=null && Entry.Running.Get("ItemWeights")==1;
            Patch(h,typeof(AllResourcesScreen),"RefreshRows");
            Patch(h,typeof(PinnedResourcesPanel),"SyncRows");
            Patch(h,typeof(PinnedResourcesPanel),"RefreshLine");
            Patch(h,typeof(PinnedResourcesPanel),"Populate");
            Patch(h,typeof(SelectedRecipeQueueScreen),"GetIngredientDescription");
            Patch(h,typeof(ComplexFabricatorSideScreen),"HasAllRecipeRequirements");
            Patch(h,typeof(ComplexFabricatorSideScreen),"HasAnyRecipeRequirements");
            Entry.Attempt("tool resource details",delegate {
                foreach(var method in AccessTools.GetDeclaredMethods(typeof(ResourceEntry)))
                    if(method.Name=="GetAmounts" && method.GetParameters().Length==5)
                        h.Patch(method,postfix:new HarmonyMethod(typeof(ProductionInventory),"ResourceCount"));
            });
        }
        static void Patch(Harmony h,Type type,string method) {
            Entry.Attempt(type.Name+"."+method,delegate {
                h.Patch(AccessTools.DeclaredMethod(type,method),
                    transpiler:new HarmonyMethod(typeof(ProductionInventory),"UseLiveTools"){priority=Priority.Last});
            });
        }
        static IEnumerable<CodeInstruction> UseLiveTools(IEnumerable<CodeInstruction> instructions,MethodBase __originalMethod) {
            var input=new List<CodeInstruction>(instructions);
            var owner=__originalMethod.DeclaringType;
            bool recipe=owner==typeof(SelectedRecipeQueueScreen);
            // Match the complete group of stock reads. Never mix a foreign
            // available count with our total or change unrelated overloads.
            string expected=owner==typeof(AllResourcesScreen)?"ATAT":owner==typeof(ComplexFabricatorSideScreen)?"F":
                __originalMethod.Name=="RefreshLine"?"AA":"A";
            var amount=AccessTools.DeclaredMethod(typeof(WorldInventory),"GetAmount",new[]{typeof(Tag),typeof(bool)});
            var total=AccessTools.DeclaredMethod(typeof(WorldInventory),"GetTotalAmount",new[]{typeof(Tag),typeof(bool)});
            var filtered=AccessTools.DeclaredMethod(typeof(WorldInventory),"GetAmountWithoutTag",new[]{typeof(Tag),typeof(bool),typeof(Tag[])});
            var result=new List<CodeInstruction>(input.Count+2);
            int sites=0;
            foreach(var il in input) {
                var m=il.opcode==OpCodes.Callvirt?il.operand as MethodInfo:null;
                if(m==null || (m!=amount && m!=total && m!=filtered)) { result.Add(il); continue; }
                char kind=m==amount?'A':m==total?'T':'F';
                if(sites>=expected.Length || expected[sites++]!=kind || (recipe && target==null))
                    return Entry.Keep(input,"Inventory "+__originalMethod.Name);
                string hook=recipe?"Recipe":kind=='A'?"Available":kind=='T'?"Total":"Filtered";
                var replacement=new CodeInstruction(il){opcode=OpCodes.Call,
                    operand=AccessTools.DeclaredMethod(typeof(ProductionInventory),hook)};
                if(recipe) {
                    result.Add(new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(replacement));
                    result.Add(new CodeInstruction(OpCodes.Ldfld,target));
                }
                result.Add(replacement);
            }
            return sites==expected.Length?result:Entry.Keep(input,"Inventory "+__originalMethod.Name);
        }
        static bool Tool(Tag tag) {
            return tag==PowerStationToolsConfig.tag || tag==FarmStationToolsConfig.tag;
        }
        internal static bool TryWeight(WorldInventory source,Tag tag,bool all,bool reserved,out float amount,out string suffix) {
            amount=0f;
            suffix="";
            Count count;
            if(!enabled || !weights || !Read(source,tag,false,null,out count)) return false;
            amount=all?count.Total:reserved?count.Total-count.Free:count.Free;
            var reading=all?count.AllWeight:reserved?count.ReservedWeight:count.FreeWeight;
            suffix=reading.Suffix(false);
            return true;
        }
        static void ResourceCount(ResourceEntry __instance,bool __1,ref float __2,ref float __3,ref float __4) {
            if(!Tool(__instance.Resource) || ClusterManager.Instance==null) return;
            var world=ClusterManager.Instance.activeWorld;
            Count value;
            if(world==null || !Read(world.worldInventory,__instance.Resource,false,null,out value)) return;
            __2=value.Free;
            if(__1) { __3=value.Total; __4=value.Total-value.Free; }
        }
        static float Available(WorldInventory source,Tag tag,bool related) {
            Count value;
            return Read(source,tag,related,null,out value)?value.Free:source.GetAmount(tag,related);
        }
        static float Total(WorldInventory source,Tag tag,bool related) {
            Count value;
            return Read(source,tag,related,null,out value)?value.Total:source.GetTotalAmount(tag,related);
        }
        static float Filtered(WorldInventory source,Tag tag,bool related,Tag[] forbidden) {
            Count value;
            return Read(source,tag,related,forbidden,out value)?value.Free:source.GetAmountWithoutTag(tag,related,forbidden);
        }
        static float Recipe(WorldInventory source,Tag tag,bool related,ComplexFabricator fab) {
            Count value;
            if(!Tool(tag) || fab==null || !Read(source,tag,related,fab.ForbiddenTags,out value))
                return source.GetAmount(tag,related);
            // Match the ingredient availability indicator. Delivered ingredients
            // belong to this machine and are excluded from public stock.
            if(fab.inStorage!=null) value.Free+=fab.inStorage.GetAmountAvailable(tag,fab.ForbiddenTags);
            if(fab.buildStorage!=null && fab.buildStorage!=fab.inStorage)
                value.Free+=fab.buildStorage.GetAmountAvailable(tag,fab.ForbiddenTags);
            return value.Free;
        }
        static bool Read(WorldInventory source,Tag tag,bool related,Tag[] forbidden,out Count value) {
            value=new Count();
            if(!Tool(tag) || source==null || !source.HasValidCount || source.WorldContainer==null) return false;
            try {
                if(!related || ClusterManager.Instance==null) {
                    value=Local(source,tag,forbidden);
                } else {
                    int parent=source.WorldContainer.ParentWorldId;
                    foreach(var world in ClusterManager.Instance.WorldContainers) {
                        if(world==null || world.ParentWorldId!=parent || world.worldInventory==null) continue;
                        var current=Local(world.worldInventory,tag,forbidden);
                        value.Total+=current.Total;
                        value.Free+=current.Free;
                    }
                }
                return true;
            } catch(Exception e) {
                if(!warned) Debug.LogWarning("[OxygenOptional] Using vanilla tool count: "+e.Message);
                warned=true;
                return false;
            }
        }
        static Count Local(WorldInventory inventory,Tag tag,Tag[] forbidden) {
            var snapshots=tag==PowerStationToolsConfig.tag?chips:fertilizer;
            var snapshot=snapshots.GetOrCreateValue(inventory);
            if(forbidden!=null && forbidden.Length!=0) {
                snapshot=snapshot.Filtered ?? (snapshot.Filtered=new Snapshot());
                if(!SameTags(snapshot.Exclusions,forbidden)) {
                    snapshot.Exclusions=(Tag[])forbidden.Clone();
                    snapshot.Refreshed=-1f;
                }
            }
            // The resource screen and multiple recipe rows can all ask in the
            // same frame. Never walk every pile on each displayed frame.
            float now=Time.realtimeSinceStartup;
            if(now<snapshot.Refreshed || now-snapshot.Refreshed>=.25f) {
                snapshot.Value=Scan(inventory,tag,forbidden);
                snapshot.Refreshed=now;
            }
            return snapshot.Value;
        }
        static bool SameTags(Tag[] left,Tag[] right) {
            if(left==null || left.Length!=right.Length) return false;
            for(int i=0;i<left.Length;i++) if(left[i]!=right[i]) return false;
            return true;
        }
        static Count Scan(WorldInventory inventory,Tag tag,Tag[] forbidden) {
            var result=new Count();
            var members=inventory.GetPickupables(tag,false);
            if(members==null) return result;
            int world=inventory.WorldContainer.id;
            // The game's local inventory is a HashSet. Enumerate its struct
            // iterator directly, keeping the ICollection path for other mods.
            var set=members as HashSet<Pickupable>;
            if(set!=null) {
                foreach(var item in set) CountItem(ref result,inventory,world,tag,forbidden,item);
            } else {
                foreach(var item in members) CountItem(ref result,inventory,world,tag,forbidden,item);
            }
            return result;
        }
        static void CountItem(ref Count result,WorldInventory inventory,int world,Tag tag,Tag[] forbidden,Pickupable item) {
            if(item==null) return;
            var id=item.KPrefabID;
            if(id==null || id.PrefabTag!=tag || !Grid.IsValidCell(item.cachedCell) || Grid.WorldIdx[item.cachedCell]!=world ||
                id.HasTag(GameTags.StoredPrivate) || (forbidden!=null && id.HasAnyTags(forbidden)) ||
                !inventory.IsReachable(item)) return;
            float units=item.TotalAmount;
            float free=ProductionMath.Available(units,item.ReservedAmount);
            result.Total+=units;
            result.Free+=free;
            if(weights && units>0) {
                var pe=item.PrimaryElement;
                float per=pe==null?0:pe.MassPerUnit;
                result.AllWeight.Add(units,pe==null?0:pe.Mass,per);
                if(free>0) result.FreeWeight.Add(free,(double)free*per,per);
                if(free<units) result.ReservedWeight.Add(units-free,(double)(units-free)*per,per);
            }
        }
    }
}
