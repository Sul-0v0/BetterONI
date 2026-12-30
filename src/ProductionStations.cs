using System;
using System.Collections.Generic;
using HarmonyLib;
using KSerialization;
using UnityEngine;

namespace OxygenOptional {
    // Keep the game's actual workstation, material selection, skills, room,
    // animation and product creation. A second ComplexFabricator would create
    // competing delivery chores and independent ingredient inventories.
    internal static class ProductionStations {
        static int farmTime,powerTime;
        internal static void Install(Harmony h,Settings s) {
            farmTime=s.Get("FarmStationSeconds");
            powerTime=s.Get("PowerControlStationSeconds");
            if(farmTime>0 || powerTime>0)
                h.Patch(AccessTools.DeclaredMethod(typeof(TinkerStation),"OnSpawn"),
                    postfix:new HarmonyMethod(typeof(ProductionStations),"OnSpawn"){priority=Priority.Last});
            if(s.Get("StationOrders")!=1) return;
            StationRecipeView.Install(h);
            h.Patch(AccessTools.DeclaredMethod(typeof(TinkerStation),"ToolsRequested"),
                prefix:new HarmonyMethod(typeof(ProductionStations),"Requested"));
            h.Patch(AccessTools.DeclaredMethod(typeof(TinkerStation),"OnCompleteWork",new[]{typeof(WorkerBase)}),
                prefix:new HarmonyMethod(typeof(ProductionStations),"BeforeWork"),
                postfix:new HarmonyMethod(typeof(ProductionStations),"AfterWork"));
            foreach(var config in new[]{typeof(FarmStationConfig),typeof(PowerControlStationConfig)})
                h.Patch(AccessTools.DeclaredMethod(config,"DoPostConfigureComplete",new[]{typeof(GameObject)}),
                    postfix:new HarmonyMethod(typeof(ProductionStations),"AddQueue"){priority=Priority.Last});
        }

        static int Seconds(bool farm) { return farm ? (farmTime>0?farmTime:15) : (powerTime>0?powerTime:160); }
        static void OnSpawn(TinkerStation __instance) {
            var id=__instance.GetComponent<KPrefabID>();
            if(id==null) return;
            if(id.PrefabTag.Name==FarmStationConfig.ID && farmTime>0 && __instance.toolProductionTime==15f)
                __instance.toolProductionTime=farmTime;
            if(id.PrefabTag.Name==PowerControlStationConfig.ID && powerTime>0 && __instance.toolProductionTime==160f)
                __instance.toolProductionTime=powerTime;
        }
        static void AddQueue(GameObject __0) {
            if(__0==null || __0.GetComponent<ComplexFabricator>()!=null) return;
            var station=__0.GetComponent<TinkerStation>();
            var id=__0.GetComponent<KPrefabID>();
            if(station==null || id==null || station.alwaysTinker || station.massPerTinker!=5f) return;
            bool farm=id.PrefabTag.Name==FarmStationConfig.ID;
            if(!farm && id.PrefabTag.Name!=PowerControlStationConfig.ID) return;
            if(station.inputMaterial!=(farm?FarmStationConfig.MATERIAL_FOR_TINKER:PowerControlStationConfig.MATERIAL_FOR_TINKER)
               || station.outputPrefab!=(farm?FarmStationConfig.TINKER_TOOLS:PowerControlStationConfig.TINKER_TOOLS)) return;
            Entry.Attempt("station recipe "+id.PrefabTag.Name,delegate {
                var ingredients=farm
                    ? new[]{new ComplexRecipe.RecipeElement(station.inputMaterial,station.massPerTinker)}
                    : new[]{new ComplexRecipe.RecipeElement(ElementLoader.FindElementsByTag(station.inputMaterial),station.massPerTinker)};
                var result=new[]{new ComplexRecipe.RecipeElement(station.outputPrefab,1f)};
                string key=ComplexRecipeManager.MakeRecipeID(id.PrefabTag.Name,ingredients,result);
                var manager=ComplexRecipeManager.Get();
                foreach(var old in manager.preProcessRecipes)
                    if(old.id==key) return;
                var recipe=new ComplexRecipe(key,ingredients,result) {
                    time=Seconds(farm),
                    nameDisplay=ComplexRecipe.RecipeNameDisplay.Result,
                    description=farm?"在温室中用肥料制成一份微肥。":"在发电厂用勾选的精炼金属制作微芯片。",
                    fabricators=new List<Tag>{id.PrefabTag}
                };
                __0.AddOrGet<StationQueue>().Category=recipe.recipeCategoryID;
            });
        }
        static bool Requested(TinkerStation __instance,ref bool __result) {
            var queue=__instance.GetComponent<StationQueue>();
            if(queue==null) return true;
            __result=queue.Orders!=0;
            return false;
        }
        static void BeforeWork(TinkerStation __instance,Storage ___storage,out float __state) {
            __state=-1f;
            if(__instance.GetComponent<StationQueue>()!=null && ___storage!=null)
                __state=___storage.GetMassAvailable(__instance.inputMaterial);
        }
        static void AfterWork(TinkerStation __instance,Storage ___storage,float __state) {
            if(__state<0f || ___storage==null) return;
            var queue=__instance.GetComponent<StationQueue>();
            if(queue==null) return;
            float consumed=__state-___storage.GetMassAvailable(__instance.inputMaterial);
            // Vanilla exits the work handler without producing if its input
            // disappeared. Do not consume an order in that case.
            queue.SetOrders(ProductionMath.Complete(queue.Orders,consumed+.0001f>=__instance.massPerTinker));
        }
    }

    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class StationQueue : KMonoBehaviour {
        // Preserve the existing save field, including the in-progress unit.
        [Serialize] internal int Orders;
        public string Category;
        StationRecipeView view;
        TreeFilterable filter;

        protected override void OnSpawn() {
            base.OnSpawn();
            Orders=Normalize(Orders);
            if(GetComponent<TinkerStation>().useFilteredStorage) filter=GetComponent<TreeFilterable>();
            if(filter!=null) {
                filter.uiHeight=TreeFilterable.UISideScreenHeight.Short;
                filter.OnFilterChanged+=FilterChanged;
            }
        }
        protected override void OnCleanUp() {
            if(filter!=null) filter.OnFilterChanged-=FilterChanged;
            base.OnCleanUp();
        }
        void FilterChanged(HashSet<Tag> tags) {
            if(view!=null && DetailsScreen.Instance!=null && DetailsScreen.Instance.target==gameObject)
                view.SelectIngredient(true);
        }
        internal StationRecipeView View(ComplexFabricatorSideScreen list) {
            if(view==null) view=StationRecipeView.Create(this,filter);
            view.List=list;
            view.SelectIngredient(false);
            return view;
        }
        static int Normalize(int value) {
            return value==ComplexFabricator.QUEUE_INFINITE ? value :
                ProductionMath.Adjust(value,0,ComplexFabricator.MAX_QUEUE_SIZE);
        }
        internal void SetOrders(int value) {
            Orders=Normalize(value);
            if(view!=null) view.UpdateCount();
        }
    }
}


