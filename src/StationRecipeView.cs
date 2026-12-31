using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using RecipeStrings=STRINGS.UI.UISIDESCREENS.FABRICATORSIDESCREEN;

namespace OxygenOptional {
    // The vanilla recipe screens require a ComplexFabricator, including its
    // non-virtual queue methods. Keep this view inactive for its entire life.
    // It never spawns, registers for simulation or creates delivery chores.
    internal sealed class StationRecipeView : ComplexFabricator {
        static readonly FieldInfo events=AccessTools.Field(typeof(KMonoBehaviour),"obj");
        static readonly FieldInfo recipes=AccessTools.Field(typeof(ComplexFabricator),"recipe_list");
        static readonly FieldInfo counts=AccessTools.Field(typeof(ComplexFabricator),"recipeQueueCounts");
        static readonly FieldInfo working=AccessTools.Field(typeof(ComplexFabricator),"workingOrderIdx");
        static readonly FieldInfo ready=AccessTools.Field(typeof(ComplexFabricator),"nextOrderIsWorkable");
        static readonly FieldInfo detail=AccessTools.Field(typeof(ComplexFabricatorSideScreen),"recipeScreen");
        static readonly FieldInfo target=AccessTools.Field(typeof(SelectedRecipeQueueScreen),"target");

        internal ComplexFabricatorSideScreen List;
        StationQueue queue;
        TinkerStation station;
        TreeFilterable filter;
        List<ComplexRecipe> variants;
        readonly ComplexRecipe[] row=new ComplexRecipe[1];
        readonly Dictionary<string,int> quantities=new Dictionary<string,int>();

        internal static void Install(Harmony h) {
            if(events==null || recipes==null || counts==null || working==null || ready==null ||
                    detail==null || target==null)
                throw new MissingMemberException("Station recipe screen");
            var screen=typeof(ComplexFabricatorSideScreen);
            h.Patch(AccessTools.DeclaredMethod(typeof(ComplexFabricator),"RefreshQueue"),
                prefix:new HarmonyMethod(typeof(StationRecipeView),"ApplyOrder"));
            h.Patch(AccessTools.DeclaredMethod(screen,"IsValidForTarget"),
                postfix:new HarmonyMethod(typeof(StationRecipeView),"IncludeStation"));
            h.Patch(AccessTools.DeclaredMethod(screen,"SetTarget"),
                prefix:new HarmonyMethod(typeof(StationRecipeView),"UseStation"));
            h.Patch(AccessTools.DeclaredMethod(screen,"HasAllRecipeRequirements"),
                prefix:new HarmonyMethod(typeof(StationRecipeView),"HasMetal"));
            h.Patch(AccessTools.DeclaredMethod(typeof(SelectedRecipeQueueScreen),"GetIngredientDescription"),
                prefix:new HarmonyMethod(typeof(StationRecipeView),"IngredientDescription"));
        }
        static void IncludeStation(GameObject __0,ref bool __result) {
            if(!__result && __0!=null && __0.GetComponent<StationQueue>()!=null) __result=true;
        }
        static void UseStation(ComplexFabricatorSideScreen __instance,ref GameObject __0) {
            var owner=__0.GetComponent<StationQueue>();
            if(owner!=null) __0=owner.View(__instance).gameObject;
        }
        internal static StationRecipeView Create(StationQueue owner,TreeFilterable selection) {
            var child=new GameObject("StationRecipeView");
            child.SetActive(false);
            child.transform.SetParent(owner.transform,false);
            child.AddComponent<KSelectable>().SetName(owner.GetProperName());
            var view=child.AddComponent<StationRecipeView>();
            view.queue=owner;
            view.station=owner.GetComponent<TinkerStation>();
            view.filter=selection;
            view.variants=ComplexRecipeManager.Get().GetRecipesInCategory(owner.Category);
            view.sideScreenStyle=ComplexFabricatorSideScreen.StyleSetting.ListQueueHybrid;
            view.inStorage=owner.GetComponent<Storage>();
            // The vanilla requirements check adds both storages together.
            view.buildStorage=child.AddComponent<Storage>();
            events.SetValue(view,owner.KObj);
            recipes.SetValue(view,view.row);
            counts.SetValue(view,view.quantities);
            owner.Subscribe((int)GameHashes.OnStorageChange,view.StorageChanged);
            owner.Subscribe((int)GameHashes.WorkableStartWork,view.ActivityChanged);
            owner.Subscribe((int)GameHashes.WorkableStopWork,view.ActivityChanged);
            return view;
        }
        // All four vanilla controls first change recipeQueueCounts, then call
        // RefreshQueue. Let the real TinkerStation handle cancellation and work.
        static bool ApplyOrder(ComplexFabricator __instance) {
            var view=__instance as StationRecipeView;
            if(ReferenceEquals(view,null)) return true;
            if(view!=null && view.queue!=null) {
                view.queue.SetOrders(view.quantities[view.row[0].id]);
                view.station.Sim1000ms(0f);
            }
            return false;
        }
        SelectedRecipeQueueScreen ActiveDetail() {
            if(List==null || !List.isActiveAndEnabled || DetailsScreen.Instance==null ||
                DetailsScreen.Instance.target!=queue.gameObject) return null;
            var panel=detail.GetValue(List) as SelectedRecipeQueueScreen;
            return panel!=null && panel.isActiveAndEnabled && ReferenceEquals(target.GetValue(panel),this) ? panel : null;
        }
        // Native "current" and "next" labels read these indices. Do not
        // reserve the ingredients again or count the unit in progress twice.
        void ReadActivity() {
            bool active=queue.Orders!=0 && station.GetWorker()!=null;
            int inProgress=active?1:0;
            int available=0;
            if(queue.Orders<0 || queue.Orders>inProgress) {
                foreach(var item in inStorage.items) {
                    if(item==null || !item.HasTag(station.inputMaterial)) continue;
                    available+=(int)(item.GetComponent<PrimaryElement>().Mass/station.massPerTinker);
                    if(available>inProgress) break;
                }
            }
            working.SetValue(this,active?0:-1);
            ready.SetValue(this,available>inProgress);
        }
        void ActivityChanged(object data) {
            if(this==null || queue==null || DetailsScreen.Instance==null || DetailsScreen.Instance.target!=queue.gameObject) return;
            ReadActivity();
            queue.Trigger((int)GameHashes.FabricatorOrdersUpdated,(object)this);
        }
        void StorageChanged(object data) {
            ActivityChanged(data);
            if(this==null || queue==null) return;
            // The event updates the list. The adjacent editor otherwise keeps
            // the old numbers after a delivery or a completed unit.
            var panel=ActiveDetail();
            if(panel!=null && !panel.QueueCount.field.isFocused)
                panel.SetRecipeCategory(List,this,row[0].recipeCategoryID);
        }
        internal void UpdateCount() {
            // For edits the native button/input handler refreshes the editor.
            // A completion comes from TinkerStation and changes the count here.
            bool external=quantities[row[0].id]!=queue.Orders;
            quantities[row[0].id]=queue.Orders;
            if(external) StorageChanged(null);
            else ActivityChanged(null);
        }

        // A power station has ONE order across all checked metals. Use one
        // discovered variant for the native icon instead of duplicating the
        // order for every possible metal. Never change the station's filter.
        internal void SelectIngredient(bool changed) {
            ComplexRecipe choice=variants[0];
            if(filter!=null) {
                foreach(var recipe in variants) {
                    Tag tag=recipe.ingredients[0].material;
                    if(!DiscoveredResources.Instance.IsDiscovered(tag)) continue;
                    choice=recipe;
                    if(filter.ContainsTag(tag)) break;
                }
            }
            row[0]=choice;
            quantities.Clear();
            quantities[choice.id]=queue.Orders;
            mostRecentRecipeSelectionByCategory[choice.recipeCategoryID]=choice.id;
            ReadActivity();
            if(changed) {
                var panel=ActiveDetail();
                if(panel!=null) panel.SetRecipeCategory(List,this,choice.recipeCategoryID);
                queue.Trigger((int)GameHashes.FabricatorOrdersUpdated,(object)this);
            }
        }
        float Stock(out bool enough,bool needTotal) {
            var inventory=this.GetMyWorld().worldInventory;
            float required=row[0].ingredients[0].amount;
            if(filter==null) {
                float kg=Available(inventory,station.inputMaterial);
                enough=kg>=required;
                return kg;
            }
            float total=0f;
            enough=false;
            foreach(Tag metal in filter.GetTags()) {
                float kg=Available(inventory,metal);
                total+=kg;
                // The indicator only asks whether one checked metal suffices.
                // The description still needs the sum across all checked metals.
                if(kg>=required) {
                    enough=true;
                    if(!needTotal) break;
                }
            }
            return total;
        }
        float Available(WorldInventory inventory,Tag material) {
            // WorldInventory excludes material already delivered to this station.
            return Math.Max(0f,inventory.GetAmount(material,true))+inStorage.GetAmountAvailable(material,ForbiddenTags);
        }
        static bool HasMetal(ComplexFabricator ___targetFab,ref bool __result) {
            var view=___targetFab as StationRecipeView;
            if(view==null || view.filter==null) return true;
            view.Stock(out __result,needTotal:false);
            return false;
        }
        static bool IngredientDescription(ComplexFabricator ___target,ComplexRecipe.RecipeElement __0,
                ref bool __1,ref string __result) {
            var view=___target as StationRecipeView;
            if(view==null) return true;
            int n=view.filter==null?1:view.filter.GetTags().Count;
            float available=view.Stock(out __1,needTotal:true);
            string name=n==1 && (view.filter==null || view.filter.ContainsTag(__0.material))
                ? Assets.GetPrefab(__0.material).GetProperName() : "精炼金属";
            string text=n==0?"未勾选精炼金属":String.Format(RecipeStrings.RECIPE_AVAILABLE,GameUtil.GetFormattedMass(available));
            __result=String.Format(RecipeStrings.RECIPE_REQUIREMENT,name,GameUtil.GetFormattedMass(__0.amount))+"\n<size=12>"+
                (__1?text:"<color=#E68280>"+text+"</color>")+"</size>";
            return false;
        }
    }
}
