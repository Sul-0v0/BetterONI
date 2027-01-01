using System.Collections;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OxygenOptional {
    internal static partial class NaturalTerrainArt {
        static readonly Sprite[] icons=new Sprite[4];
        internal static Sprite Icon(bool wall,bool menu=false) {
            int i=(wall?1:0)+(menu?2:0);
            if(icons[i]!=null)return icons[i];
            string name=menu?(wall?"NaturalWallIcon":"NaturalTileIcon"):(wall?"GraniteIcon":"SandstoneIcon");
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
        // Full-colour menu sprites are separate from the tintable settings icons.
        internal static void InstallIcons(Harmony h) {
            h.Patch(AccessTools.DeclaredMethod(typeof(PlanBuildingToggle),"Config"),
                postfix:new HarmonyMethod(typeof(NaturalTerrainArt),"PlanIcon"){priority=Priority.Last});
            h.Patch(AccessTools.DeclaredMethod(typeof(FacadeSelectionPanel),"AddDefaultBuildingFacadeToggle"),
                postfix:new HarmonyMethod(typeof(NaturalTerrainArt),"FacadeIcon"){priority=Priority.Last});
        }
        static bool Own(string id) {return id==NaturalTerrain.TileID || id==NaturalTerrain.WallID;}
        internal static void FavoriteIcon(Image image,BuildingDef def) {
            var icon=Own(def.PrefabID)?Icon(def.PrefabID==NaturalTerrain.WallID,true):null;
            image.sprite=icon!=null?icon:def.GetUISprite();
        }
        static void PlanIcon(PlanBuildingToggle __instance,BuildingDef __0,LocText ___text,
            Image ___buildingIcon,Image ___buildingIcon_listView,ref Sprite ___sprite) {
            if(__0==null || !Own(__0.PrefabID))return;
            var icon=Icon(__0.PrefabID==NaturalTerrain.WallID,true);
            if(icon!=null) {
                ___sprite=__0.UISprite=icon;
                if(___buildingIcon!=null) {
                    ___buildingIcon.sprite=icon;
                    // Include the transparent margins when matching Tile and Drywall.
                    // Klei divides native size by 4 on desktop or 3.25 with a gamepad.
                    const float gridSide=55f;
                    float side=Mathf.Max(icon.rect.width,icon.rect.height);
                    if(side>0)___buildingIcon.rectTransform.localScale=Vector3.one*(gridSide*4f/100f*icon.pixelsPerUnit/side);
                }
                if(___buildingIcon_listView!=null)___buildingIcon_listView.sprite=icon;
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
            var icon=Icon(id==NaturalTerrain.WallID,true);
            if(icon!=null)image.sprite=icon;
        }
    }
}
