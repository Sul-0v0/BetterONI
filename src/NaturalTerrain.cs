using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace OxygenOptional {
    // Only construction sites are persistent. The finished cell has no mod
    // components, building renderer or update loop.
    public sealed class NaturalTerrainTileConfig : IBuildingConfig {
        public override bool ForbidFromLoading(){ return !NaturalTerrain.Registered; }
        public override string[] GetForbiddenDlcIds(){ return NaturalTerrain.Registered?null:new[]{DlcManager.VANILLA_ID}; }
        public override BuildingDef CreateBuildingDef(){ return NaturalTerrain.Definition(false); }
        public override void DoPostConfigurePreview(BuildingDef def,GameObject go){ NaturalTerrainArt.Setup(go,false,true); }
        public override void DoPostConfigureUnderConstruction(GameObject go){ NaturalTerrain.Site(go,false); }
        public override void DoPostConfigureComplete(GameObject go){}
    }

    public sealed class NaturalTerrainWallConfig : IBuildingConfig {
        public override bool ForbidFromLoading(){ return !NaturalTerrain.Registered; }
        public override string[] GetForbiddenDlcIds(){ return NaturalTerrain.Registered?null:new[]{DlcManager.VANILLA_ID}; }
        public override BuildingDef CreateBuildingDef(){ return NaturalTerrain.Definition(true); }
        public override void DoPostConfigurePreview(BuildingDef def,GameObject go){ NaturalTerrainArt.Setup(go,true,true); }
        public override void DoPostConfigureUnderConstruction(GameObject go){ NaturalTerrain.Site(go,true); }
        public override void DoPostConfigureComplete(GameObject go){}
    }

    internal static class NaturalTerrain {
        internal const string TileID="OONaturalTile",WallID="OONaturalWall";
        const string Category="OONaturalTerrainMaterial";
        static readonly Tag category=new Tag(Category);
        static readonly List<Tag> materials=new List<Tag>();
        static int prefabCount=-1,elementCount=-1;
        static System.Action<Constructable> unmark;
        internal static bool Registered;
        static bool tileEnabled,wallEnabled,sharedMenu;
        static bool Own(string id){ return id==TileID || id==WallID; }
        static bool Enabled(bool wall){ return wall?wallEnabled:tileEnabled; }
        static bool Chinese(){
            var code=Localization.GetCurrentLanguageCode();
            return code!=null && code.StartsWith("zh",StringComparison.OrdinalIgnoreCase);
        }
        static HarmonyMethod Hook(string name){ return new HarmonyMethod(typeof(NaturalTerrain),name){priority=Priority.Last}; }
        internal static void Install(Harmony h,bool tile,bool wall){
            h.Patch(AccessTools.DeclaredMethod(typeof(Constructable),"OnSpawn"),prefix:Hook("Prepare"));
            Registered=true;
            if(!tile && !wall) return;
            NaturalTerrainMass.Install(h);
            var method=AccessTools.DeclaredMethod(typeof(Constructable),"UnmarkArea",Type.EmptyTypes);
            if(method==null) throw new MissingMethodException("Constructable.UnmarkArea");
            unmark=(System.Action<Constructable>)Delegate.CreateDelegate(typeof(System.Action<Constructable>),method);
            h.Patch(AccessTools.DeclaredMethod(typeof(Constructable),"FinishConstruction"),prefix:Hook("Finish"));
            h.Patch(AccessTools.DeclaredMethod(typeof(Constructable),"OnCancel"),prefix:Hook("Cancel"));
            h.Patch(AccessTools.DeclaredMethod(typeof(GeneratedBuildings),"LoadGeneratedBuildings"),prefix:Hook("Menu"));
            h.Patch(AccessTools.DeclaredMethod(typeof(MaterialSelector),"GetValidMaterials"),postfix:Hook("Materials"));
            h.Patch(AccessTools.DeclaredMethod(typeof(MaterialSelectionPanel),"Filter"),postfix:Hook("Stock"));
            h.Patch(AccessTools.DeclaredMethod(typeof(BuildingDef),"IsValidPlaceLocation",new[]{typeof(GameObject),typeof(int),
                typeof(Orientation),typeof(bool),typeof(string).MakeByRefType(),typeof(bool)}),postfix:Hook("Location"));
            h.Patch(AccessTools.DeclaredMethod(typeof(BuildTool),"TryBuild"),prefix:Hook("Instant"));
            foreach(var assembly in AppDomain.CurrentDomain.GetAssemblies())
                if(assembly.GetName().Name=="NaturalConstruction"){ sharedMenu=true; break; }
            tileEnabled=tile;
            wallEnabled=wall;
            Entry.Attempt("terrain material slider",delegate{ TerrainMassUI.Install(h); });
        }
        internal static BuildingDef Definition(bool wall){
            string id=wall?WallID:TileID;
            string prefix="STRINGS.BUILDINGS.PREFABS."+id.ToUpperInvariant()+".";
            bool zh=Chinese();
            string name=wall?(zh?"自然背景墙":"Natural Backwall"):(zh?"自然土块":"Natural Tile");
            if(sharedMenu) name+=zh?"（"+Entry.DisplayName+"）":" (BetterONI)";
            Strings.Add(prefix+"NAME","<link=\""+id.ToUpperInvariant()+"\">"+name+"</link>");
            Strings.Add(prefix+"EFFECT",wall?
                (zh?"用所选材料修复一格天然背景墙。建成后可用挖掘工具移除。":"Fills a gap in the natural backwall with the selected material. Can be removed with the Dig tool."):
                (zh?"用所选材料堆出一格可挖掘的自然地形。":"Packs the selected material into a natural tile that can be dug out."));
            Strings.Add(prefix+"DESC",wall?(zh?"给小行星补上一块缺失的岩壁。":"Even an asteroid needs a little patching up."):
                (zh?"有时候，复制人也会把挖出的东西填回去。":"Sometimes Duplicants put things back where they found them."));
            if(Enabled(wall)){
                Strings.Add("STRINGS.MISC.TAGS.OONATURALTERRAINMATERIAL",zh?"固体材料":"Solid Material");
                Strings.Add("STRINGS.MISC.TAGS.OONATURALTERRAINMATERIAL_DESC",zh?"可搬运并堆成自然地形的固体。":"Haulable solids for forming natural terrain.");
            }
            var def=BuildingTemplates.CreateBuildingDef(id,1,1,wall?"walls_kanim":"floor_basic_kanim",10,30f,
                new[]{(float)NaturalTerrainMass.Default(wall)},new[]{Enabled(wall)?Category:"Dirt"},1600f,BuildLocationRule.Anywhere,
                TUNING.BUILDINGS.DECOR.NONE,TUNING.NOISE_POLLUTION.NONE);
            def.Floodable=false;
            def.Entombable=false;
            def.Overheatable=false;
            def.CanMove=false;
            def.DragBuild=true;
            def.ShowInBuildMenu=Enabled(wall);
            def.PreventBuildOverPlants=!wall;
            if(wall){
                def.DefaultAnimState="off";
                def.ObjectLayer=ObjectLayer.Backwall;
                def.SceneLayer=Grid.SceneLayer.Backwall;
            }
            return def;
        }
        internal static void Site(GameObject go,bool wall){
            go.GetComponent<Constructable>().isDiggingRequired=false;
            go.AddOrGet<NaturalTerrainOrder>();
            NaturalTerrainArt.Setup(go,wall,false);
        }
        static void Menu(){
            if(tileEnabled) Add(TileID,TileConfig.ID);
            if(wallEnabled) Add(WallID,ExteriorWallConfig.ID);
        }
        static void Add(string id,string after){
            var list=TUNING.BUILDINGS.PLANORDER.Find(p=>p.category==new HashedString("Base")).buildingAndSubcategoryData;
            if(list==null || list.Exists(item=>item.Key==id)) return;
            var sorting=TUNING.BUILDINGS.PLANSUBCATEGORYSORTING;
            string group;
            if(!sorting.TryGetValue(after,out group)) group="tiles";
            if(!sorting.ContainsKey(id)) sorting.Add(id,group);
            ModUtil.AddBuildingToPlanScreen("Base",id,group,list.Exists(item=>item.Key==after)?after:null,ModUtil.BuildingOrdering.After);
        }
        static bool Suitable(Element e){
            if(e==null || e.disabled || !e.IsSolid || e.id==SimHashes.Creature || e.hardness>=150 || e.substance==null) return false;
            var go=Assets.TryGetPrefab(e.tag);
            if(go==null || go.GetComponent<Pickupable>()==null) return false;
            var primary=go.GetComponent<PrimaryElement>();
            return primary!=null && primary.MassPerUnit==1f;
        }
        // Keep our selector local. Never add construction tags to elements or
        // alter a material list used by stock buildings or another mod.
        static void Catalog(){
            if(prefabCount==Assets.Prefabs.Count && elementCount==ElementLoader.elements.Count) return;
            materials.Clear();
            foreach(var e in ElementLoader.elements) if(Suitable(e)) materials.Add(e.tag);
            elementCount=ElementLoader.elements.Count;
            prefabCount=Assets.Prefabs.Count;
        }
        static void Materials(Tag __0,List<Tag> __result){
            if(__0!=category || __result==null) return;
            Catalog();
            if(__result.Count==0) __result.AddRange(materials);
            else foreach(var tag in materials) if(!__result.Contains(tag)) __result.Add(tag);
        }
        static void Stock(Tag __0,ref MaterialSelectionPanel.SelectedElemInfo __result){
            if(__0!=category || ClusterManager.Instance==null || ClusterManager.Instance.activeWorld==null) return;
            var inventory=ClusterManager.Instance.activeWorld.worldInventory;
            if(inventory==null) return;
            Catalog();
            foreach(var tag in materials){
                float amount=inventory.GetAmount(tag,true);
                if(amount<=__result.kgAvailable) continue;
                __result.element=tag;
                __result.kgAvailable=amount;
            }
        }
        static bool Vacant(int cell,bool wall){
            if(!Grid.IsValidCell(cell) || Grid.Solid[cell] || Grid.Foundation[cell]) return false;
            if(Grid.Objects[cell,(int)(wall?ObjectLayer.Backwall:ObjectLayer.Building)]!=null) return false;
            return wall?!BackwallManager.HasBackwall(cell) && Grid.Objects[cell,(int)ObjectLayer.ReplacementBackwall]==null:
                Grid.Objects[cell,(int)ObjectLayer.FoundationTile]==null && Grid.Objects[cell,(int)ObjectLayer.Plants]==null;
        }
        static void Location(BuildingDef __instance,int __1,ref string __4,ref bool __result){
            if(!__result || !Own(__instance.PrefabID)) return;
            bool wall=__instance.PrefabID==WallID;
            if(Enabled(wall) && Vacant(__1,wall)) return;
            __result=false;
            __4=wall?(Chinese()?"需要空缺的背景墙":"Requires a gap in the backwall"):
                (Chinese()?"需要空闲的地形格":"Requires open space");
        }
        static void Place(int cell,bool wall,Element e,float mass,float temperature,Klei.SimUtil.DiseaseInfo germs){
            if(wall) SimMessages.SetBackwallData(cell,e.idx,mass,temperature);
            else SimMessages.ReplaceAndDisplaceElement(cell,e.id,CellEventLogger.Instance.SimCellOccupierOnSpawn,
                mass,temperature,germs.idx,germs.count);
        }
        static bool Instant(BuildTool __instance,int __0,BuildingDef ___def,IList<Tag> ___selectedElements){
            if(___def==null || !Own(___def.PrefabID)) return true;
            if(!DebugHandler.InstantBuildMode && !(Game.Instance.SandboxModeActive && SandboxToolParameterMenu.instance!=null &&
                SandboxToolParameterMenu.instance.settings.InstantBuild)) return true;
            bool wall=___def.PrefabID==WallID;
            string reason;
            if(!Enabled(wall) || ___selectedElements==null || ___selectedElements.Count!=1 || !Vacant(__0,wall) ||
                Grid.WorldIdx[__0]!=ClusterManager.Instance.activeWorldId ||
                !___def.IsValidPlaceLocation(__instance.visualizer,__0,Orientation.Neutral,false,out reason)) return false;
            var e=ElementLoader.GetElement(___selectedElements[0]);
            if(Suitable(e)) Place(__0,wall,e,NaturalTerrainMass.Get(wall),e.defaultValues.temperature,Klei.SimUtil.DiseaseInfo.Invalid);
            return false;
        }
        static bool Prepare(Constructable __instance,global::Building ___building,ref bool ___materialNeedsCleared){
            if(___building==null || ___building.Def==null || !Own(___building.Def.PrefabID)) return true;
            var tags=__instance.SelectedElementsTags;
            bool wall=___building.Def.PrefabID==WallID;
            if(Enabled(wall) && tags!=null && tags.Count==1 &&
                Suitable(ElementLoader.GetElement(tags[0])) && NaturalTerrainMass.Bind(__instance,wall,tags)) return true;
            // Storage deserializes after the site on some saves.
            ___materialNeedsCleared=true;
            GameScheduler.Instance.ScheduleNextGameTick("OO.ReturnTerrain",Refund,__instance);
            return false;
        }
        static void ReturnStored(Storage storage){
            if(storage!=null && storage.items.Count>0) storage.DropAll();
        }
        static void Refund(object data){
            var order=data as Constructable;
            if(order==null) return;
            ReturnStored(order.GetComponent<Storage>());
            order.DeleteObject();
        }
        static void Cancel(global::Building ___building,Storage ___storage){
            if(___building!=null && ___building.Def!=null && Own(___building.Def.PrefabID)) ReturnStored(___storage);
        }
        static bool Finish(Constructable __instance,global::Building ___building,Storage ___storage,ref bool ___finished){
            if(___building==null || ___building.Def==null || !Own(___building.Def.PrefabID)) return true;
            if(___finished) return false;
            ___finished=true;
            try {
                bool wall=___building.Def.PrefabID==WallID;
                var tags=__instance.SelectedElementsTags;
                int cell=Grid.PosToCell(__instance);
                unmark(__instance);
                if(!Enabled(wall) || !Vacant(cell,wall) || tags==null || tags.Count!=1 || ___storage==null) return false;
                var e=ElementLoader.GetElement(tags[0]);
                float mass=NaturalTerrainMass.RequestedMass(__instance,tags);
                if(mass<=0 || !Suitable(e) || ___storage.GetAmountAvailable(e.tag)<mass) return false;
                // Preserve the delivered material's actual temperature, including
                // hot rocks and ice. Stock building temperature is clamped.
                double heat=0;
                float left=mass;
                var germs=Klei.SimUtil.DiseaseInfo.Invalid;
                foreach(var item in ___storage.items){
                    if(item==null || !item.HasTag(e.tag)) continue;
                    var p=item.GetComponent<PrimaryElement>();
                    if(p==null || p.Element!=e || p.MassPerUnit!=1f || !(p.Mass>0)) return false;
                    float used=Math.Min(left,p.Mass);
                    heat+=used*(double)p.Temperature;
                    if(!wall) germs=Klei.SimUtil.CalculateFinalDiseaseInfo(germs,Klei.SimUtil.GetPercentOfDisease(p,used/p.Mass));
                    left-=used;
                    if(left<=0) break;
                }
                if(left>0) return false;
                Place(cell,wall,e,mass,(float)(heat/mass),germs);
                ___storage.ConsumeIgnoringDisease(e.tag,mass);
            } catch(Exception e){
                UnityEngine.Debug.LogWarning("[OxygenOptional] Terrain construction cancelled: "+e);
            } finally {
                ReturnStored(___storage);
                __instance.DeleteObject();
            }
            return false;
        }
    }
}
