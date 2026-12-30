using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace OxygenOptional {
    internal static class BuildQuality {
        internal static void Install(Harmony h,Settings s) {
            if(s.Get("FallingSand")==1) Entry.Attempt("falling sand",delegate { FallingSandOrders.Install(h); });
            if(s.Get("PixelPalette")==1) Entry.Attempt("pixel palette",delegate { BuildPixelChoice.Install(h); });
            if(s.Get("LockMaterials")==1) Entry.Attempt("material defaults",delegate { BuildMaterialDefaults.Install(h); });
            if(s.Get("BuildPinyin")==1) Entry.Attempt("build search",delegate {
                h.Patch(AccessTools.Method(typeof(PlanScreen),"CacheSearchCaches"),
                    postfix:new HarmonyMethod(typeof(BuildInitials),"Extend"));
            });
            if(s.Get("CopyRebuild")==1 || s.Get("CopyFacade")==1)
                Entry.Attempt("copy building choices",delegate { BuildingChoices.Install(h,s); });
            if(s.Get("BulkHideIcons")==1 || s.Get("EmptyBottles")==1)
                Entry.Attempt("settings change tool",delegate { BuildBulkActions.Install(h,s); });
            Entry.Attempt("natural seeds",delegate { NaturalSeeds.Install(h,s.Get("NaturalSeeds")==1); });
        }
    }

    // Read the stock tool's deduplicated targets before it consumes them. This also
    // covers reconstructable structures which have no settings of their own.
    internal static class BuildingChoices {
        static bool rebuild,facade;
        static readonly System.Action<object,object> addCopy=ShowCopyAction;
        static readonly System.Reflection.FieldInfo materials=AccessTools.Field(typeof(Reconstructable),"selectedElementsTags");
        internal static void Install(Harmony h,Settings s) {
            rebuild=s.Get("CopyRebuild")==1;
            facade=s.Get("CopyFacade")==1;
            h.Patch(AccessTools.DeclaredMethod(typeof(CopySettingsTool),"OnDragComplete"),
                prefix:new HarmonyMethod(typeof(BuildingChoices),"Apply"));
            h.Patch(AccessTools.DeclaredMethod(typeof(BuildingComplete),"OnSpawn"),
                postfix:new HarmonyMethod(typeof(BuildingChoices),"AddCopyAction"));
        }
        static bool HasFacades(BuildingDef def){
            return facade && def!=null && def.AvailableFacades!=null && def.AvailableFacades.Count>0;
        }
        static void AddCopyAction(BuildingComplete __instance) {
            if(!HasFacades(__instance.Def) && (!rebuild || __instance.GetComponent<Reconstructable>()==null)) return;
            if(__instance.GetComponent<CopyBuildingSettings>()!=null) return;
            __instance.Subscribe((int)GameHashes.RefreshUserMenu,addCopy,__instance);
        }
        static void ShowCopyAction(object owner,object data){
            var source=owner as BuildingComplete;
            if(source==null || source.GetComponent<CopyBuildingSettings>()!=null) return;
            var order=rebuild?source.GetComponent<Reconstructable>():null;
            bool queued=order!=null && order.ReconstructRequested && order.AllowReconstruct;
            bool skin=HasFacades(source.Def) && source.GetComponent<BuildingFacade>()!=null;
            if(!queued && !skin) return;
            string help=queued?(skin?"复制外观，并用相同材料安排重建。":"使用相同材料安排重建。"):"复制当前外观蓝图。";
            var button=new KIconButtonMenu.ButtonInfo("action_mirror",
                STRINGS.UI.USERMENUACTIONS.COPY_BUILDING_SETTINGS.NAME,delegate {
                    if(source==null || (!skin && (order==null || !order.ReconstructRequested))) return;
                    CopySettingsTool.Instance.SetSourceObject(source.gameObject);
                    PlayerController.Instance.ActivateTool(CopySettingsTool.Instance);
                },global::Action.BuildingUtility1,tooltipText:"框选同类型建筑，"+help);
            Game.Instance.userMenu.AddButton(source.gameObject,button,1f);
        }
        static void Apply(GameObject ___sourceGameObject,Dictionary<GameObject,KPrefabID> ___targets) {
            var source=___sourceGameObject;
            if(source==null || ___targets==null || ___targets.Count==0) return;
            var building=source.GetComponent<BuildingComplete>();
            if(building==null || building.Def==null) return;
            var order=rebuild?source.GetComponent<Reconstructable>():null;
            bool queued=order!=null && order.ReconstructRequested && order.AllowReconstruct;
            var skin=facade?source.GetComponent<BuildingFacade>():null;
            if(!queued && skin==null) return;
            var tags=queued && materials!=null?materials.GetValue(order) as Tag[]:null;
            var tag=tags!=null && tags.Length>0?tags[0]:Tag.Invalid;
            bool hasSkin=skin!=null && HasFacades(building.Def);
            string id=hasSkin?skin.CurrentFacade:null;
            bool original=hasSkin && (skin.IsOriginal || id==FacadeSelectionPanel.DEFAULT_FACADE_ID);
            var permit=hasSkin && !original && FacadeDefaults.Valid(building.Def,id)?Db.GetBuildingFacades().TryGet(id):null;
            foreach(var target in ___targets.Keys) {
                if(target==null || target==source || target.GetMyWorldId()!=source.GetMyWorldId()) continue;
                var other=target.GetComponent<BuildingComplete>();
                if(other==null || other.Def!=building.Def) continue;
                if(original || permit!=null) {
                    var display=target.GetComponent<BuildingFacade>();
                    if(display!=null && display.CurrentFacade!=id) {
                        if(original) display.ApplyDefaultFacade(true);
                        else display.ApplyBuildingFacade(permit,true);
                    }
                }
                if(!queued || !tag.IsValid) continue;
                var request=target.GetComponent<Reconstructable>();
                var deconstruct=target.GetComponent<Deconstructable>();
                // RequestReconstruct is a toggle. Repeated pastes must never cancel an order.
                if(request==null || !request.AllowReconstruct || request.ReconstructRequested ||
                   deconstruct==null || deconstruct.IsMarkedForDeconstruction()) continue;
                if(deconstruct.constructionElements!=null && deconstruct.constructionElements.Length>0 &&
                   deconstruct.constructionElements[0]==tag) continue;
                request.RequestReconstruct(tag);
            }
        }
    }
}

