using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OxygenOptional {
    // Keep favorites outside the category grid. The original toggles still own
    // research, material selection, tool activation, copying and search order.
    internal sealed class FavoriteBuildings {
        const string FileName="building-favorites.json";
        const int PageSize=5, Capacity=2*PageSize, BarHeight=40, RowWidth=264;
        static List<string> favorites;
        static FavoriteBuildings tray;
        readonly PlanScreen screen;
        readonly RectTransform root;
        readonly Button edit,previous,next;
        readonly TextMeshProUGUI caption,editLabel;
        readonly ToolTip editTip;
        readonly Button[] slots=new Button[PageSize];
        readonly Image[] icons=new Image[PageSize];
        readonly ToolTip[] tips=new ToolTip[PageSize];
        readonly List<BuildingDef> visible=new List<BuildingDef>();
        readonly Dictionary<string,BuildingDef> catalog=new Dictionary<string,BuildingDef>();
        BuildingDef selected;
        int page;

        internal static void Install(Harmony h) {
            favorites=BuildPreferences.Read<List<string>>(FileName)
                .Where(id=>!String.IsNullOrWhiteSpace(id)).Distinct().ToList();
            h.Patch(AccessTools.DeclaredMethod(typeof(PlanScreen),"OpenCategoryPanel"),
                postfix:new HarmonyMethod(typeof(FavoriteBuildings),"Open"));
            foreach(string name in new[]{"OnSelectBuilding","CloseRecipe","SoftCloseRecipe","OnResearchComplete"})
                h.Patch(AccessTools.DeclaredMethod(typeof(PlanScreen),name),
                    postfix:new HarmonyMethod(typeof(FavoriteBuildings),"Refresh"));
            h.Patch(AccessTools.DeclaredMethod(typeof(PlanScreen),"OnCleanUp"),
                prefix:new HarmonyMethod(typeof(FavoriteBuildings),"CleanUp"));
        }
        static void CleanUp(PlanScreen __instance) {
            if(tray!=null && tray.screen==__instance) tray=null;
        }
        static void Open(PlanScreen __instance) {
            if(__instance.buildingGroupsRoot==null || __instance.PlanCategoryLabel==null) return;
            if(tray==null || tray.screen!=__instance || tray.root==null) tray=new FavoriteBuildings(__instance);
            tray.catalog.Clear();
            foreach(var pair in __instance.activeCategoryBuildingToggles)
                if(pair.Key!=null && pair.Value!=null) tray.catalog[pair.Key.PrefabID]=pair.Key;
            tray.Draw();
        }
        static void Refresh(PlanScreen __instance) {
            if(tray!=null && tray.screen==__instance && tray.root!=null && tray.root.gameObject.activeInHierarchy)
                tray.Draw();
        }
        FavoriteBuildings(PlanScreen plan) {
            screen=plan;
            var ui=new Controls(plan.PlanCategoryLabel.font);
            // The native panel grows upward from the category buttons. Move its
            // base once so the tray occupies the bottom strip outside the scroll mask.
            var frame=plan.buildingGroupsRoot;
            var bar=Controls.Box(frame,"OO-Favorites",0,0,0,BarHeight,Controls.Slate);
            bar.raycastTarget=true;
            root=bar.rectTransform;
            root.anchorMin=Vector2.zero;
            root.anchorMax=Vector2.right;
            root.pivot=new Vector2(.5f,1);
            root.gameObject.AddComponent<LayoutElement>().ignoreLayout=true;
            edit=ui.Button(root,"ToggleFavorite","收藏",3,3,47,34,Controls.Rose,Toggle,14);
            editLabel=edit.GetComponentInChildren<TextMeshProUGUI>();
            editTip=edit.gameObject.AddComponent<ToolTip>();
            caption=ui.Text(root,"选中建筑后点「收藏」",53,3,207,34,14,Controls.Light,false,TextAlignmentOptions.Center);
            previous=ui.Button(root,"Previous","",52,3,21,34,Controls.Neutral,delegate { Turn(-1); });
            next=ui.Button(root,"Next","",240,3,21,34,Controls.Neutral,delegate { Turn(1); });
            MenuGlyphs.PageArrow(previous.transform,true);
            MenuGlyphs.PageArrow(next.transform,false);
            for(int i=0;i<PageSize;i++) {
                int slot=i;
                var button=ui.Button(root,"Favorite"+i,"",75+i*33,3,31,34,Controls.Neutral,
                    delegate { Select(slot); },16,ButtonTone.Toggle);
                slots[i]=button;
                tips[i]=button.gameObject.AddComponent<ToolTip>();
                icons[i]=Controls.Box(button.transform,"Building",0,0,27,28,Controls.White);
                // Image.preserveAspect distributes spare space around its pivot.
                var icon=icons[i].rectTransform;
                icon.anchorMin=icon.anchorMax=icon.pivot=Vector2.one*.5f;
                icons[i].preserveAspect=true;
            }
            // Keep the controls centred on wider layouts and include the lower
            // margin in the hit area without extending into the category buttons.
            foreach(RectTransform item in root) {
                item.anchorMin=item.anchorMax=new Vector2(.5f,1);
                item.anchoredPosition-=new Vector2(RowWidth/2,0);
                var hit=item.GetComponent<Image>();
                if(hit!=null) hit.raycastPadding=new Vector4(-1,-3,-1,-3);
            }
            frame.anchoredPosition+=Vector2.up*BarHeight;
            // The recipe panel's transparent hover area overlaps the right arrow.
            // Leave its hit testing unchanged everywhere outside the visible tray.
            var hover=plan.ProductInfoScreen==null?null:plan.ProductInfoScreen.transform.Find("BG/HoverHitBox");
            if(hover!=null) {
                var filter=hover.GetComponent<FavoriteTrayHitFilter>();
                if(filter==null) filter=hover.gameObject.AddComponent<FavoriteTrayHitFilter>();
                filter.tray=root;
            }
        }
        bool Available(BuildingDef def) {
            PlanBuildingToggle button;
            return def!=null && screen.activeCategoryBuildingToggles.TryGetValue(def,out button) &&
                button!=null && def.IsAvailable() && def.ShouldShowInBuildMenu() &&
                Game.IsCorrectDlcActiveForCurrentSave(def) &&
                PlanScreen.TechRequirementsMet(Db.Get().TechItems.TryGet(def.PrefabID));
        }
        void Draw() {
            selected=null;
            var current=screen.SelectedBuildingGameObject;
            if(current!=null) {
                foreach(var pair in screen.activeCategoryBuildingToggles) {
                    if(pair.Value!=null && pair.Value.gameObject==current && Available(pair.Key)) {
                        selected=pair.Key;
                        break;
                    }
                }
            }
            visible.Clear();
            // Preserve lists from versions without a cap. Removing an entry
            // reveals the next available favorite without truncating the file.
            foreach(string id in favorites) {
                BuildingDef def;
                if(catalog.TryGetValue(id,out def) && Available(def)) visible.Add(def);
                if(visible.Count==Capacity) break;
            }
            page=Mathf.Clamp(page,0,Math.Max(0,visible.Count-1)/PageSize);
            bool pinned=selected!=null && favorites.Contains(selected.PrefabID);
            bool full=favorites.Count>=Capacity;
            edit.interactable=selected!=null && (pinned || !full);
            editLabel.text=pinned?"移除":full?"已满":"收藏";
            editTip.SetSimpleTooltip(pinned?"将选中的建筑移出收藏栏。":full?
                "收藏上限为 10 个。请先移除已有收藏。":"选中一种建筑即可收藏，每页 5 个，最多 2 页。");
            edit.targetGraphic.color=pinned?Controls.Selected:Controls.Rose;
            caption.gameObject.SetActive(visible.Count==0);
            caption.text=full?"当前存档没有可用的收藏":selected==null?"选中建筑后点「收藏」":"收藏当前建筑，方便下次建造";
            previous.gameObject.SetActive(visible.Count>PageSize);
            next.gameObject.SetActive(visible.Count>PageSize);
            for(int i=0;i<PageSize;i++) {
                int index=page*PageSize+i;
                var button=slots[i];
                button.gameObject.SetActive(index<visible.Count);
                if(index>=visible.Count) continue;
                var def=visible[index];
                button.targetGraphic.color=selected==def?Controls.Rose:Controls.Neutral;
                NaturalTerrainArt.FavoriteIcon(icons[i],def);
                tips[i].SetSimpleTooltip(STRINGS.UI.StripLinkFormatting(def.Name)+"\n选中建筑后可点「移除」取消收藏。");
            }
        }
        void Turn(int direction) {
            int count=(visible.Count+PageSize-1)/PageSize;
            if(count<2) return;
            page=(page+count+direction)%count;
            Draw();
        }
        void Toggle() {
            if(!Available(selected) || screen.activeCategoryBuildingToggles[selected].gameObject!=screen.SelectedBuildingGameObject)
                return;
            var update=new List<string>(favorites);
            bool add=!update.Remove(selected.PrefabID);
            if(add) {
                if(update.Count>=Capacity) return;
                update.Add(selected.PrefabID);
            }
            if(!BuildPreferences.Write(FileName,update)) return;
            favorites=update;
            if(add) page=visible.Count/PageSize;
            Draw();
        }
        void Select(int slot) {
            int index=page*PageSize+slot;
            if(index>=visible.Count) return;
            var def=visible[index];
            if(!Available(def)) { Draw(); return; }
            // Use the real button even when it belongs to a different category.
            // CopyBuildingOrder would bypass the player's material/facade defaults.
            var native=screen.activeCategoryBuildingToggles[def];
            screen.OnSelectBuilding(native.gameObject,def,null);
        }
    }

    internal sealed class FavoriteTrayHitFilter : MonoBehaviour, ICanvasRaycastFilter {
        internal RectTransform tray;

        public bool IsRaycastLocationValid(Vector2 point,Camera camera) {
            return tray==null || !tray.gameObject.activeInHierarchy ||
                !RectTransformUtility.RectangleContainsScreenPoint(tray,point,camera);
        }
    }
}
