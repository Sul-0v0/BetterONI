using System.Collections;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OxygenOptional {
    internal static partial class NaturalTerrainArt {
        static readonly Sprite[] icons=new Sprite[2];
        internal static Sprite Icon(bool wall) {
            int i=wall?1:0;
            if(icons[i]!=null)return icons[i];
            string name=wall?"GraniteIcon":"SandstoneIcon";
            using(var stream=typeof(NaturalTerrainArt).Assembly.GetManifestResourceStream("OxygenOptional.Terrain."+name+".png")) {
                if(stream==null)return null;
                var bytes=new System.IO.BinaryReader(stream).ReadBytes((int)stream.Length);
                var texture=new Texture2D(2,2,TextureFormat.RGBA32,true);
                if(!ImageConversion.LoadImage(texture,bytes,true)) {
                    Object.Destroy(texture);
                    return null;
                }
                texture.name="OO-"+name;
                texture.wrapMode=TextureWrapMode.Clamp;
                texture.filterMode=FilterMode.Trilinear;
                texture.hideFlags=HideFlags.HideAndDontSave;
                var sprite=Sprite.Create(texture,new Rect(0,0,texture.width,texture.height),
                    Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
                sprite.name=texture.name;
                sprite.hideFlags=HideFlags.HideAndDontSave;
                return icons[i]=sprite;
            }
        }
        // Construction menus use live game art. The settings and in-world
        // blueprints keep their separate sandstone and granite outlines.
        internal static void InstallIcons(Harmony h) {
            h.Patch(AccessTools.DeclaredMethod(typeof(PlanBuildingToggle),"Config"),
                postfix:new HarmonyMethod(typeof(NaturalTerrainArt),"PlanIcon"){priority=Priority.Last});
            h.Patch(AccessTools.DeclaredMethod(typeof(FacadeSelectionPanel),"AddDefaultBuildingFacadeToggle"),
                postfix:new HarmonyMethod(typeof(NaturalTerrainArt),"FacadeIcon"){priority=Priority.Last});
        }
        static bool Own(string id) {return id==NaturalTerrain.TileID || id==NaturalTerrain.WallID;}
        static Sprite Sandstone() {
            var element=ElementLoader.FindElementByHash(SimHashes.SandStone);
            if(element==null || element.substance==null || element.substance.anim==null)return null;
            var sprite=Def.GetUISprite(element,"ui",false).first;
            return sprite==Assets.GetSprite("unknown")?null:sprite;
        }
        static void Badge(Image parent,string id,Sprite pooledBase=null) {
            if(parent==null)return;
            const string name="OO-TerrainBadge";
            var child=parent.transform.Find(name);
            var def=Own(id)?Assets.GetBuildingDef(id==NaturalTerrain.WallID?ExteriorWallConfig.ID:TileConfig.ID):null;
            var sprite=def==null?null:def.GetUISprite("ui",false);
            if(sprite==null || sprite==Assets.GetSprite("unknown")) {
                if(child!=null)child.gameObject.SetActive(false);
                return;
            }
            Image image;
            if(child==null) {
                var box=Controls.Rect(parent.transform,name,0,0,0,0);
                box.anchorMin=new Vector2(.52f,.52f);
                box.anchorMax=Vector2.one;
                box.offsetMin=box.offsetMax=Vector2.zero;
                image=box.gameObject.AddComponent<Image>();
                image.preserveAspect=true;
                image.raycastTarget=false;
                // Keep the stock unavailable tint without covering the tech lock.
                parent.RegisterDirtyMaterialCallback(delegate {
                    if(image!=null)image.material=parent.material;
                });
                // The facade panel recycles its buttons for other buildings.
                if(pooledBase!=null)parent.RegisterDirtyVerticesCallback(delegate {
                    if(image!=null && parent.sprite!=pooledBase)image.gameObject.SetActive(false);
                });
            } else image=child.GetComponent<Image>();
            image.sprite=sprite;
            image.material=parent.material;
            image.gameObject.SetActive(true);
        }
        internal static void FavoriteIcon(Image image,BuildingDef def) {
            bool own=Own(def.PrefabID);
            var rock=own?Sandstone():null;
            image.sprite=rock!=null?rock:def.GetUISprite();
            if(own || image.transform.childCount!=0)Badge(image,rock!=null?def.PrefabID:null);
        }
        static void PlanIcon(PlanBuildingToggle __instance,BuildingDef __0,LocText ___text,
            Image ___buildingIcon,Image ___buildingIcon_listView,ref Sprite ___sprite) {
            if(__0==null || !Own(__0.PrefabID))return;
            var icon=Sandstone();
            if(icon!=null) {
                ___sprite=__0.UISprite=icon;
                // The stock grid uses native sprite pixels divided by four.
                // Match a regular 48-unit building regardless of the ore's size.
                if(___buildingIcon!=null) {
                    float side=Mathf.Max(icon.rect.width,icon.rect.height);
                    if(side>0)___buildingIcon.rectTransform.localScale=Vector3.one*(1.92f*icon.pixelsPerUnit/side);
                }
                Badge(___buildingIcon,__0.PrefabID);
                Badge(___buildingIcon_listView,__0.PrefabID);
            }
            if(___text!=null) {
                ___text.enableAutoSizing=true;
                ___text.fontSizeMin=9;
                ___text.fontSizeMax=14;
                ___text.textWrappingMode=TextWrappingModes.NoWrap;
                ___text.overflowMode=TextOverflowModes.Ellipsis;
            }
            if(__instance.gameObject.activeSelf)__instance.Refresh(null);
        }
        static void FacadeIcon(FacadeSelectionPanel __instance,IDictionary ___activeFacadeToggles) {
            string id=__instance.SelectedBuildingDefID;
            if(!Own(id) || ___activeFacadeToggles==null)return;
            var entry=___activeFacadeToggles[FacadeSelectionPanel.DEFAULT_FACADE_ID];
            if(entry==null)return;
            var prop=AccessTools.Property(entry.GetType(),"gameObject");
            var go=prop==null?null:prop.GetValue(entry,null) as GameObject;
            var refs=go==null?null:go.GetComponent<HierarchyReferences>();
            var image=refs==null?null:refs.GetReference<Image>("FGImage");
            if(image==null)return;
            var icon=Sandstone();
            if(icon!=null) {
                image.sprite=icon;
                Badge(image,id,icon);
            }
        }
    }
}
