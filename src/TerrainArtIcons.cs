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
        // Stock plan buttons and the default facade use different sprite
        // sources. Only replace the two temporary building IDs at binding time.
        internal static void InstallIcons(Harmony h) {
            h.Patch(AccessTools.DeclaredMethod(typeof(PlanBuildingToggle),"Config"),
                postfix:new HarmonyMethod(typeof(NaturalTerrainArt),"PlanIcon"){priority=Priority.Last});
            h.Patch(AccessTools.DeclaredMethod(typeof(FacadeSelectionPanel),"AddDefaultBuildingFacadeToggle"),
                postfix:new HarmonyMethod(typeof(NaturalTerrainArt),"FacadeIcon"){priority=Priority.Last});
        }
        static bool Own(string id) {return id==NaturalTerrain.TileID || id==NaturalTerrain.WallID;}
        static void PlanIcon(PlanBuildingToggle __instance,BuildingDef __0,LocText ___text,
            LocText ___text_listView,ref string ___labelText,ref Sprite ___sprite) {
            if(__0==null || !Own(__0.PrefabID))return;
            var icon=Icon(__0.PrefabID==NaturalTerrain.WallID);
            if(icon!=null)___sprite=__0.UISprite=icon;
            if(___text!=null) {
                ___text.enableAutoSizing=true;
                ___text.fontSizeMin=9;
                ___text.fontSizeMax=14;
                ___text.textWrappingMode=TextWrappingModes.NoWrap;
                ___text.overflowMode=TextOverflowModes.Ellipsis;
                // Natural Construction can share this tab. Stock RefreshLabel
                // reapplies the default size. Fit the extra name in two rows
                // on the grid only and keep the full name for list and hover.
                string name=__0.Name;
                if(name!=null && (name.Contains(" (BetterONI)") || name.Contains("（"+Entry.DisplayName+"）"))) {
                    ___labelText=name;
                    if(___text_listView!=null)___text_listView.text=name;
                    ___text.richText=true;
                    ___text.text="<size=11>"+name.Replace("Natural Backwall","Backwall").Replace("Natural Tile","Tile")
                        .Replace(" (BetterONI)","\n(BetterONI)")
                        .Replace("（"+Entry.DisplayName+"）","\n"+Entry.DisplayName)+"</size>";
                }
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
            var icon=Icon(id==NaturalTerrain.WallID);
            if(icon!=null)image.sprite=icon;
        }
    }
}
