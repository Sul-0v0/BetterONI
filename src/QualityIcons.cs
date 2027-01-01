using System;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.UI;

namespace OxygenOptional {
    // Prefer live game sprites. Keep UI artwork separate from gameplay content.
    internal static class QualityIcons {
        static readonly Vector2 Center=new Vector2(.5f,.5f);
        static readonly ConditionalWeakTable<Sprite,Alignment> alignments=new ConditionalWeakTable<Sprite,Alignment>();
        static Sprite repeat,pointer;

        static Sprite Find(string id) {
            if(string.IsNullOrEmpty(id)) return null;
            try {
                var sprite=Assets.GetSprite(id);
                if(sprite!=null) return sprite;
                var def=Assets.GetBuildingDef(id);
                if(def!=null) {
                    sprite=def.UISprite;
                    if(sprite==null && def.AnimFiles!=null && def.AnimFiles.Length>0 && def.AnimFiles[0]!=null)
                        sprite=def.GetUISprite();
                } else {
                    var prefab=Assets.TryGetPrefab(new Tag(id));
                    if(prefab!=null) sprite=Def.GetUISprite(prefab,"ui",false).first;
                }
                return sprite==Assets.GetSprite("unknown")?null:sprite;
            } catch(Exception) { return null; } // missing DLC or replacement prefab
        }

        // Offset is in units of the longest side of the original sprite.
        // Unity already positions a packed sprite's trimmed quad within its
        // untrimmed rectangle. Move that rectangle by the padding imbalance.
        sealed class Alignment {
            internal readonly Vector2 Offset;
            internal Alignment(Sprite sprite) {
                Rect r=sprite.rect;
                float side=Mathf.Max(r.width,r.height);
                if(side<1) return;
                var pad=UnityEngine.Sprites.DataUtility.GetPadding(sprite);
                Offset=new Vector2(pad.z-pad.x,pad.w-pad.y)*(.5f/side);
                // Never make a texture readable or copy it to the GPU/CPU.
                // For a readable, unpacked image a small bounded sample finds
                // transparent gutters absent from its FullRect metadata.
                Texture2D t=sprite.texture;
                if(sprite.packed || t==null || !t.isReadable || r.width<2 || r.height<2) return;
                switch(t.format) {
                    case TextureFormat.RGBA32: case TextureFormat.ARGB32:
                    case TextureFormat.BGRA32: case TextureFormat.Alpha8:
                    case TextureFormat.DXT5: case TextureFormat.RGBA4444: break;
                    default:return;
                }
                int nx=Math.Min(40,Mathf.FloorToInt(r.width)), ny=Math.Min(40,Mathf.FloorToInt(r.height));
                int left=nx,right=-1,low=ny,high=-1;
                for(int j=0;j<ny;j++) {
                    int y=Mathf.FloorToInt(r.y+(j+.5f)*r.height/ny);
                    for(int i=0;i<nx;i++) {
                        int x=Mathf.FloorToInt(r.x+(i+.5f)*r.width/nx);
                        if(t.GetPixel(x,y).a<.15f) continue;
                        left=Math.Min(left,i); right=Math.Max(right,i);
                        low=Math.Min(low,j); high=Math.Max(high,j);
                    }
                }
                if(right>=left) Offset=new Vector2((nx-1-left-right)*r.width/nx,
                    (ny-1-low-high)*r.height/ny)*(.5f/side);
            }
        }
        static Alignment Measure(Sprite s) { return new Alignment(s); }
        static Image Draw(Transform p,Sprite sprite,float x,float y,float side,Color color,bool align=true) {
            Vector2 shift=Vector2.zero;
            if(align) {
                try { shift=alignments.GetValue(sprite,Measure).Offset*side; }
                catch(Exception) { /* Center pivot still works on unsupported textures. */ }
            }
            var rt=Controls.Rect(p,"Icon",0,0,side,side);
            rt.pivot=Center;
            rt.anchoredPosition=new Vector2(x+shift.x,-y+shift.y);
            var image=rt.gameObject.AddComponent<Image>();
            image.sprite=sprite; image.color=color; image.preserveAspect=true; image.raycastTarget=false;
            return image;
        }
        internal static void Arrow(Transform parent,float x,float y,float size,Color tint,bool back=false) {
            var sprite=Find(back?"arrow_back":"arrow_forward");
            if(sprite!=null) Draw(parent,sprite,x,y,size,tint);
        }
        internal static bool Place(Transform parent,string id,float x,float y,float size) {
            var art=Find(id);
            if(art==null || size<=10) return false;
            Draw(parent,art,x+size*.5f,y+size*.5f,size-10,Color.white);
            return true;
        }
        static Sprite Art(string id,string fallback) {
            var art=Find(id);
            if(art==null) art=Find(fallback);
            return art!=null?art:Assets.GetSprite("icon_category_base");
        }
        static void Mark(Transform p,float size,string id,Color bg,Color ink) {
            var badge=Find(id);
            if(badge==null) return;
            bool selection=id=="Cursor-Select-icon-Sprite";
            float w=size*.44f,x=size*(selection ? .71f : .745f),y=size*(selection ? .29f : .265f);
            Controls.Box(p,"BadgeRim",x-w*.5f,y-w*.5f,w,w,Controls.Black,true);
            Controls.Box(p,"BadgeColor",x-w*.41f,y-w*.41f,w*.82f,w*.82f,bg,true);
            // Both the dashed box and the arrow tail touch the sprite corners.
            // Fit the whole square inside the coloured disk, without optical offsets.
            Draw(p,badge,x,y,w*(selection ? .53f : .65f),ink,!selection);
        }
        static void Night(Transform p,float d) {
            float side=d-9;
            var face=Art("asteroid_underlay","ic_asteroid");
            if(face!=null) Draw(p,face,d*.5f,d*.54f,side,Color.white,false).rectTransform.localRotation=
                Quaternion.Euler(0,0,22.5f);
            var dark=Assets.GetSprite("asteroid_centerdark");
            if(dark!=null) Draw(p,dark,d*.5f,d*.54f,side,new Color(1,1,1,.8f),false);
            if(pointer==null) pointer=Accent(false);
            Draw(p,pointer,d*.5f,d*.19f,d*.27f,Color.white,false);
        }
        static void Pair(Transform p,float d,string left,string right,string fallback) {
            var a=Find(left); var b=Find(right);
            if(a!=null && b!=null) {
                Draw(p,a,d*.37f,d*.39f,d*.57f,Color.white);
                Draw(p,b,d*.63f,d*.62f,d*.56f,Color.white);
            } else {
                var art=a!=null?a:b!=null?b:Find(fallback);
                if(art!=null) Draw(p,art,d*.5f,d*.5f,d-10,Color.white);
            }
        }
        static Sprite ExampleItem(string prefab,string anim) {
            var sprite=Find(prefab);
            if(sprite!=null) return sprite;
            // An expansion prefab may be absent even when the game loaded its UI art.
            KAnimFile file;
            if(!Assets.TryGetAnim(anim,out file) || file==null) return null;
            var icon=Def.GetUISpriteFromMultiObjectAnim(file);
            return icon==Assets.GetSprite("unknown")?null:icon;
        }
        // Disabled but owned content isn't in Assets. Resolve only the guide icon,
        // without instantiating the prefab or registering anything with the simulation.
        static Sprite radPreview,greasePreview;
        static Sprite OwnedPreview(ref Sprite cached,string dlc,string root,string anim) {
            if(cached!=null && cached.texture!=null) return cached;
            try {
                KAnimFile item;
                if(DlcManager.IsContentSubscribed(dlc) || !DlcManager.IsContentOwned(dlc) ||
                    !Assets.TryGetAnim("pill_foodpoisoning_kanim",out item) || item==null) return null;
                string fileName=DlcManager.GetContentBundleName(dlc);
                string path=System.IO.Path.Combine(Application.streamingAssetsPath,fileName);
                if(!System.IO.File.Exists(path)) return null;
                foreach(var active in AssetBundle.GetAllLoadedAssetBundles())
                    if(active!=null && active.name==fileName) return null;
                var bundle=AssetBundle.LoadFromFile(path);
                if(bundle==null) return null;
                try {
                    var prefab=bundle.LoadAsset<GameObject>(root);
                    var pack=prefab!=null?prefab.GetComponent<BundledAssets>():null;
                    if(pack==null || pack.AnimAssets==null) return null;
                    var file=pack.AnimAssets.Find(f=>f!=null && f.name==anim);
                    if(file==null) return null;
                    // Use the game's UI frame reader with a temporary item group.
                    var group=new KBatchGroupData(item.batchTag);
                    try {
                        int index=KGlobalAnimParser.ParseBuildData(group,new KAnimHashedString(file.name),
                            new FastReader(file.buildBytes),file.textureList);
                        if(index<0) return null;
                        KGlobalAnimParser.PostParse(group);
                        var sprite=Def.GetSpriteFromKAnimFile(file,new KAnimFileData(file.name),
                            group.GetBuild(index),group,"ui",false,null);
                        if(sprite!=null && sprite!=Assets.GetSprite("unknown")) cached=sprite;
                    } finally { group.FreeResources(); }
                } finally {
                    // Release the bundle. The UI sprite references its original texture.
                    bundle.Unload(cached==null);
                }
                return cached;
            } catch(Exception) { return null; } // Optional artwork must not block the guide.
        }
        static void WeightExample(Transform tile,float size) {
            var pill=ExampleItem("BasicCure","pill_foodpoisoning_kanim");
            var rad=ExampleItem("BasicRadPill","pill_radiation_kanim");
            var grease=ExampleItem("TallowLubricationStick","lubricant_applicator_tallow_kanim");
            if(rad==null || rad==pill)
                rad=OwnedPreview(ref radPreview,DlcManager.EXPANSION1_ID,"Expansion1Assets","pill_radiation_kanim");
            if(grease==null || grease==pill || grease==rad)
                grease=OwnedPreview(ref greasePreview,DlcManager.DLC3_ID,"DLC3Assets","lubricant_applicator_tallow_kanim");
            // Never substitute drawings or duplicate an item when a pack is absent.
            if(rad==null || grease==null || pill==null) {
                var first=rad!=null?rad:grease;
                var second=pill!=null?pill:rad!=null?grease:null;
                if(first!=null && second!=null) {
                    Draw(tile,first,size*.36f,size*.36f,size*.56f,Color.white);
                    Draw(tile,second,size*.65f,size*.65f,size*.55f,Color.white);
                } else if(first!=null || second!=null) {
                    Draw(tile,first!=null?first:second,size*.5f,size*.5f,size*.73f,Color.white);
                }
                return;
            }
            Draw(tile,grease,size*.65f,size*.45f,size*.55f,Color.white);
            Draw(tile,rad,size*.335f,size*.345f,size*.49f,Color.white);
            Draw(tile,pill,size*.41f,size*.685f,size*.53f,Color.white);
        }
        static void LiquidBar(Transform tile,float size,int row,Color tint,SimHashes? id=null) {
            var sprite=Assets.GetSprite("element_liquid");
            var element=!id.HasValue || ElementLoader.elements==null?null:ElementLoader.FindElementByHash(id.Value);
            if(element!=null && element.IsLiquid && element.substance!=null) {
                var icon=Def.GetUISprite(element,"ui",false);
                if(icon.first!=null) sprite=icon.first;
                if(icon.second.a>0) tint=icon.second;
            }
            tint.a=1;
            const int height=10, gap=4;
            float y=size*.5f+(row-1)*(height+gap);
            var bar=Controls.Box(tile,"Liquid",4,y-height*.5f,size-8,height,
                new Color(tint.r*.68f,tint.g*.68f,tint.b*.68f,1));
            Controls.SettingsCorners(bar,5);
            // Leave one unit above and below each droplet, including for packed sprites.
            if(sprite!=null) Draw(tile,sprite,row==1?size-11:11,y,height-2,tint,false);
        }
        internal static void Tile(Transform parent,string key,float x,float y,float size) {
            var p=Controls.Panel(parent,"FeatureIcon",x,y,size,size,Controls.Inset).transform.parent;
            string id=key,fallback="icon_category_base",badge=null;
            Color color=Color.white,bg=Controls.Selected,ink=Color.white;
            switch(key) {
                case "Light": id="FloorLamp"; fallback="icon_category_furniture"; break;
                case "NightLightPercent": Night(p,size);return;
                case "LampGlarePercent":
                    id="PinkRock";fallback="PinkRockCarved";
                    if(Assets.TryGetPrefab(new Tag(id))==null && Assets.TryGetPrefab(new Tag(fallback))==null) {
                        id="icon_category_lights";color=Controls.RGB(255,184,203);
                    }
                    break;
                case "Camera": id="action_follow_cam";fallback="targetIcon"; break;
                case "Drag": id="icon_mouse_left";fallback="icon_action_select";badge="Cursor-Select-icon-Sprite";break;
                case "DragKeepVisible": id="targetIcon";fallback="eye_icon";break;
                case "DragRoomArea": id="overlay_rooms";fallback="status_item_room_required";badge="targetIcon";break;
                case "DragFontPercent": id="zoom_in";fallback="icon_main_menu_patch_notes";break;
                case "DragTextContrast": id="eye_icon";fallback="icon_main_menu_patch_notes";break;
                case "DragTextRGB": id="icon_main_menu_patch_notes";fallback="icon_pencil";badge="icon_pencil";break;
                case "DragTintRGB": id="PixelPack";fallback="icon_pencil";badge="icon_pencil";break;
                case "DragEdgePan": id="action_follow_cam";fallback="targetIcon";badge="arrow_forward";break;
                case "DragEdgeRange": id="targetIcon";badge="arrow_forward";break;
                case "DragEdgeSpeed": id="icon_clock";badge="arrow_forward";break;
                case "FastHome": id="Headquarters";fallback="printing_pod_whiteline";badge="arrow_back"; break;
                case "ReturnSeconds": id="icon_clock";badge="arrow_back";break;
                case "Text": id="icon_main_menu_patch_notes";badge="icon_pencil";break;
                case "WeightExample": WeightExample(p,size);return;
                case "LiquidAppearance":
                    // The first swatch keeps the previous blue droplet icon.
                    LiquidBar(p,size,0,Controls.RGB(112,201,255));
                    LiquidBar(p,size,1,Controls.RGB(87,154,169),SimHashes.LiquidOxygen);
                    LiquidBar(p,size,2,Controls.RGB(55,173,147),SimHashes.SuperCoolant);
                    return;
                case "WallCover": id="ExteriorWall";fallback="Tile";badge="LiquidConduit";break;
                case "WallHidesUtilities": id="ExteriorWall";fallback="Tile";break;
                case "PlateHidesUtilities": id="ThermalBlock";fallback="overlay_temperature";break;
                case "GlassHidesUtilities": id="GlassExteriorWall";fallback="GlassTile";break;
                case "StationOrders": Pair(p,size,"FarmStationTools","PowerStationTools","icon_errand_operate");return;
                case "EmptyBottles": id="action_empty_contents";fallback="BottleEmptier";break;
                case "Mutant": id="PrickleFlowerSeed";fallback="PrickleFlower";
                    badge="status_item_unknown_mutation";bg=Controls.RGB(255,206,70);ink=Controls.Black;break;
                case "MutantSeedHarvest": id="PrickleFlower";badge="action_harvest";break;
                case "MutantSeedChancePercent": id="PrickleFlowerSeed";fallback="ui_icon_viability";break;
                case "MutantSeedAgriculture": id="icon_archetype_farm";fallback="icon_errand_farm";break;
                case "ExuberantNaturalColor": id="WormSuperFruit";fallback="PrickleFruit";break;
                case "ExuberantEffect": id="SuperWormPlant";fallback="PrickleFlower";break;
                case "NaturalSeeds": id="PrickleFlower";fallback="PrickleFlowerSeed";badge="ui_icon_wildness";
                    bg=Controls.Success;ink=Controls.Black;break;
                case "FallingSand": id="Sand";fallback="icon_action_dig";badge="icon_action_dig";break;
                case "DigBothLayers": id="icon_action_dig";fallback="Tile";badge="ExteriorWall";break;
                case "Terrain":
                    var naturalTile=NaturalTerrainArt.Icon(false,true);
                    if(naturalTile==null) { id="Tile";fallback="icon_archetype_build";break; }
                    var naturalWall=NaturalTerrainArt.Icon(true,true);
                    if(naturalWall==null) {
                        Draw(p,naturalTile,size*.5f,size*.5f,size*.86f,Color.white,false);
                        return;
                    }
                    // The wall sprite has its own outline. Layer it directly over the tile.
                    Draw(p,naturalTile,size*.46f,size*.54f,size*.86f,Color.white,false);
                    Draw(p,naturalWall,size*.715f,size*.285f,size*.42f,Color.white,false);
                    return;
                case "NaturalTile": case "NaturalWall":
                    bool wall=key=="NaturalWall";
                    var terrain=NaturalTerrainArt.Icon(wall);
                    if(terrain!=null) {
                        Draw(p,terrain,size*.5f,size*.5f,size-8,
                            wall?Controls.RGB(169,211,255):Controls.RGB(255,222,161),false);
                        return;
                    }
                    id=wall?"ExteriorWall":"Tile";
                    break;
                case "Radiation": case "RadiationThreshold": id="icon_category_radiation";fallback="RadiationSensor";break;
                case "NeuralVacillator": id="GeneShuffler";fallback="GeneShufflerRecharge";break;
                case "AutoCompost": id="Compost";fallback="action_compost";break;
                case "Build": id="icon_archetype_build";fallback="icon_errand_build";break;
                case "FacadeDefaults": id="SupplyClosetIcon_Blueprints";fallback="icon_display_screen_blueprint";break;
                case "LockMaterials": id="ui_refinedmetal";fallback="icon_display_screen_material";badge="lock";break;
                case "Copy": id="icon_duplicate";break;
                case "CopyFacade": id="icon_display_screen_skin";badge="icon_duplicate";break;
                case "CopyRebuild": id="icon_errand_build";badge="icon_duplicate";break;
                case "BuildPinyin": id="zoom_in";fallback="OverviewUI_research_nav_icon";break;
                case "BuildFavorites": id="icon_errand_build";fallback="icon_archetype_build";badge="lock";break;
                case "RememberToolFilters": id="icon_display_screen_errands";fallback="ic_checklist";badge="icon_clock";break;
                case "WireLocator": id="WireBridge";fallback="Wire";badge="targetIcon";break;
                case "FilterOutlets": id="LiquidFilter";fallback="GasFilter";break;
                case "HighGasOverlay": id="overlay_oxygen";fallback="LogicPressureSensorGas";break;
                case "CritterSpecies": id="LogicCritterCountSensor";fallback="Hatch";break;
                case "LoaderRedStop": id="SolidConduitInbox";fallback="SolidConduit";break;
                case "RefineryForecast": id="MetalRefinery";fallback="overlay_temperature";break;
                case "SpaceCargo": id="CargoBayCluster";fallback="ic_rocket";break;
                case "RailGunReturn": id="RailGun";fallback="ic_rocket";break;
                case "CargoReasons": id="ModularLaunchpadPortSolid";fallback="CargoBayCluster";break;
                case "BulkHideIcons": id="eye_icon";badge="icon_action_cancel";break;
                case "Notify": id="notification_exclamation";fallback="iconWarning";break;
                case "CritterHunger": id="Hatch";fallback="skillbadge_role_rancher1";badge="crew_state_hungry";break;
                case "ParticleInjury": id="radbolt";fallback="status_item_need_high_energy_particles";badge="iconWarning";break;
                case "RoomReasons": id="overlay_rooms";fallback="status_item_room_required";break;
                case "RailDirection": id="SolidConduit";fallback="overlay_conveyor";badge="pipe_flow_arrow";
                    bg=Controls.Adjusted;ink=Controls.Black;break;
                case "RailCargoVisibility": id="SolidConduit";fallback="overlay_conveyor";badge="eye_icon";
                    bg=Controls.Adjusted;ink=Controls.Black;break;
                case "Staff": Pair(p,size,"OverviewUI_vitals_icon","OverviewUI_consumables_icon","ic_dupe");return;
                case "StaffSize": id="OverviewUI_vitals_icon";fallback="ic_dupe";break;
                case "DietScroll": id="OverviewUI_consumables_icon";fallback="icon_category_food";break;
                case "Pod": id="Headquarters";fallback="printing_pod_whiteline";break;
                case "PodGoals": id="ic_checklist";break;
                case "LocateHijack": id="HijackedHeadquarters";fallback="Printerceptor_icon";badge="targetIcon";break;
                case "Idle": id="ic_dupe";fallback="crew_state_happy";break;
                case "NearIdle": id="action_navigable_regions";fallback="overlay_reachability";break;
                case "SuitReturnSeconds": id="SuitLocker";fallback="overlay_suit";badge="icon_clock";break;
                case "PillAnimation": id="BasicCure";fallback="mod_medicine";break;
                case "Space": id="OverviewUI_starmap_icon";fallback="ic_asteroid";break;
                case "RenameWorld": id="ic_asteroid";fallback="asteroid";badge="icon_pencil";break;
                case "EngineIcons": id="SteamEngineCluster";fallback="SteamEngine";break;
                case "BlockedLaunch": id="ic_rocket";badge="icon_action_cancel";break;
                case "Return": id="rocket_landing";fallback="starmap_rocket";break;
                case "ReturnBed": id="Bed";fallback="ui_room_sleep";badge="arrow_back";break;
                case "UnloadArtifacts": id="ic_artifacts";fallback="all_artifacts";badge="arrow_forward";break;
            }
            var art=Art(id,fallback);
            if(art==null) return;
            Draw(p,art,size*.5f,size*.5f,size-10,color);
            if(key=="Camera") {
                Draw(p,MenuArtwork.CameraReturn,size*.755f,size*.234f,size*.44f,Color.white,false);
            } else if(key=="AutoCompost") {
                if(repeat==null) repeat=Accent(true);
                Draw(p,repeat,size*.745f,size*.265f,size*.48f,Color.white,false);
            } else if(badge!=null) Mark(p,size,badge,bg,ink);
        }

        // Two opposing arcs with hand-sized arrowheads and a dark ink edge.
        // The clock marker is a single downward-pointing red triangle.
        static Sprite Accent(bool loop) {
            const int n=80;
            var tex=new Texture2D(n,n,TextureFormat.RGBA32,true);
            tex.name=loop?"OO continuous compost":"OO night indicator";
            tex.hideFlags=HideFlags.HideAndDontSave;
            tex.filterMode=FilterMode.Trilinear;tex.wrapMode=TextureWrapMode.Clamp;
            var pixels=new Color32[n*n];
            for(int j=0;j<n;j++) for(int i=0;i<n;i++) {
                float x=(i+.5f)/n*2-1,y=(j+.5f)/n*2-1;
                float edge;
                Color fill;
                if(loop) {
                    float ring=Mathf.Abs(Mathf.Sqrt(x*x+y*y)-.635f)-.125f;
                    if(y<0) { x=-x; y=-y; }
                    float arc=Mathf.Max(ring,Mathf.Max(.215f-y,x-.455f));
                    float head=Mathf.Max(.80f*y-.60f*x-.17f,Mathf.Max(x-.14f*y-.675f,.305f-.34f*x-y));
                    edge=Mathf.Min(arc,head);
                    fill=Controls.RGB(248,229,175);
                } else {
                    edge=Mathf.Max(y-.77f,Mathf.Abs(x)-.39f*(y+.76f));
                    fill=Controls.RGB(237,76,68);
                }
                pixels[j*n+i]=edge<0?fill:edge<.115f?Controls.Black:Color.clear;
            }
            tex.SetPixels32(pixels);tex.Apply(true,true);
            var sprite=Sprite.Create(tex,new Rect(0,0,n,n),Center,100,0,SpriteMeshType.FullRect);
            sprite.name=tex.name;sprite.hideFlags=HideFlags.HideAndDontSave;
            return sprite;
        }
    }
}
