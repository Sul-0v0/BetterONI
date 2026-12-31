using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace OxygenOptional {
    // Kilograms belong to the order, not the construction menu. Keep just
    // the two scalar fields needed to reconstruct its fetch list on load.
    [KSerialization.SerializationConfig(KSerialization.MemberSerialization.OptIn)]
    public sealed class NaturalTerrainOrder : KMonoBehaviour {
        [KSerialization.Serialize] internal int kilograms;
        [KSerialization.Serialize] internal Tag material;
    }

    internal static class NaturalTerrainMass {
        internal const int Minimum=1,Maximum=5000;
        static int tileKg,wallKg;
        static readonly Tag tileTag=new Tag(NaturalTerrain.TileID),wallTag=new Tag(NaturalTerrain.WallID);
        // ONI copies the selected tags into each site's own array. Both its
        // FetchList2 reservations and ClearMaterialNeeds pass that same array
        // to GetAllIngredients. Bind by identity so adjacent orders that use
        // the same element can have different masses. No scene roots retained.
        static readonly ConditionalWeakTable<IList<Tag>,NaturalTerrainOrder> sites=
            new ConditionalWeakTable<IList<Tag>,NaturalTerrainOrder>();

        internal static void Install(Harmony h){
            h.Patch(AccessTools.DeclaredMethod(typeof(Recipe),"GetAllIngredients",new[]{typeof(IList<Tag>)}),
                postfix:new HarmonyMethod(typeof(NaturalTerrainMass),"Quantity"){priority=Priority.Last});
            h.Patch(AccessTools.DeclaredMethod(typeof(BuildingDef),"Instantiate"),
                postfix:new HarmonyMethod(typeof(NaturalTerrainMass),"Capture"){priority=Priority.Last});
        }
        static int Clamp(int kg){ return Math.Max(Minimum,Math.Min(Maximum,kg)); }
        internal static int Default(bool wall){
            if(Entry.Running==null) return wall?250:2000;
            return Clamp(Entry.Running.GetOrStock(Option.ByKey(wall?"NaturalWallKg":"NaturalTileKg")));
        }
        internal static int Get(bool wall){
            int selected=wall?wallKg:tileKg;
            return selected>0?selected:Default(wall);
        }
        internal static void Set(bool wall,int kg){
            if(wall) wallKg=Clamp(kg);
            else tileKg=Clamp(kg);
        }
        internal static bool IsManual(bool wall){ return (wall?wallKg:tileKg)>0; }
        internal static void Reset(bool wall){
            if(wall) wallKg=0;
            else tileKg=0;
        }
        // OnSpawn can run a tick later. Snapshot the slider before TryPlace
        // returns, even if the player places a second order in the same tick.
        static void Capture(BuildingDef __instance,UnityEngine.GameObject __result){
            bool wall=__instance.PrefabID==NaturalTerrain.WallID;
            if(!wall && __instance.PrefabID!=NaturalTerrain.TileID || __result==null) return;
            var site=__result.GetComponent<Constructable>();
            if(site==null) return;
            var tags=site.SelectedElementsTags;
            if(tags!=null && tags.Count==1) Bind(site,wall,tags);
        }
        internal static bool Bind(Constructable site,bool wall,IList<Tag> tags){
            var order=site.GetComponent<NaturalTerrainOrder>();
            if(order==null) return false;
            if(order.kilograms==0){
                order.kilograms=Get(wall);
                order.material=tags[0];
            }
            if(order.material!=tags[0] || order.kilograms<Minimum || order.kilograms>Maximum) return false;
            NaturalTerrainOrder prior;
            if(sites.TryGetValue(tags,out prior)) return prior==order;
            sites.Add(tags,order);
            return true;
        }
        static void Quantity(Recipe __instance,IList<Tag> __0,Recipe.Ingredient[] __result){
            bool wall=__instance.Result==wallTag;
            if(!wall && __instance.Result!=tileTag) return;
            if(__result==null || __result.Length!=1 || __result[0]==null || __0==null || __0.Count!=1 ||
                __result[0].tag!=__0[0]) return;
            NaturalTerrainOrder order;
            __result[0].amount=sites.TryGetValue(__0,out order)?order.kilograms:Get(wall);
        }
        internal static float RequestedMass(Constructable site,IList<Tag> tags){
            NaturalTerrainOrder order;
            if(!sites.TryGetValue(tags,out order) || order==null || order.material!=tags[0]) return 0;
            var recipe=site.Recipe;
            if(recipe==null) return 0;
            var parts=recipe.GetAllIngredients(tags);
            if(parts==null || parts.Length!=1 || parts[0]==null || parts[0].tag!=tags[0] ||
                parts[0].amount!=order.kilograms) return 0;
            return order.kilograms;
        }
    }
}
