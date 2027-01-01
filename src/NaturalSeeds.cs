using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace OxygenOptional {
    public sealed class NaturalSeedConfig : IBuildingConfig {
        public const string ID="OONaturalSeed";
        internal const string Category="OONaturalSeedMaterial";
        // Keep a hidden construction-site definition for pending orders in
        // saves when planting is disabled. No plant prefab is registered here.
        public override bool ForbidFromLoading(){return !NaturalSeeds.Registered;}
        public override string[] GetForbiddenDlcIds(){
            return NaturalSeeds.Registered?null:new[]{DlcManager.VANILLA_ID};
        }
        public override BuildingDef CreateBuildingDef(){
            NaturalSeeds.RegisterNames();
            var def=BuildingTemplates.CreateBuildingDef(ID,1,1,"bristleblossom_kanim",10,0f,
                new[]{1f},new[]{NaturalSeeds.Enabled?Category:"Dirt"},1600f,BuildLocationRule.Anywhere,
                TUNING.BUILDINGS.DECOR.NONE,TUNING.NOISE_POLLUTION.NONE);
            def.DefaultAnimState="place";
            def.Floodable=false;
            def.Entombable=false;
            def.Overheatable=false;
            def.CanMove=false;
            def.DragBuild=true;
            def.ShowInBuildMenu=NaturalSeeds.Enabled;
            return def;
        }
        static void SeedIcon(GameObject go){
            var anim=go.GetComponent<KBatchedAnimController>();
            if(anim!=null) anim.initialAnim="place";
        }
        public override void DoPostConfigurePreview(BuildingDef def,GameObject go){SeedIcon(go);}
        public override void DoPostConfigureUnderConstruction(GameObject go){
            SeedIcon(go);
            if(!NaturalSeeds.Enabled) RetiredBlueprint.Attach(go);
            var order=go.GetComponent<Constructable>();
            order.isDiggingRequired=false;
            // Workable.GetPercentComplete divides by workTime, even for a
            // delivery-only order. No worker or build chore uses this value.
            order.SetWorkTime(1f);
        }
        public override void DoPostConfigureComplete(GameObject go){SeedIcon(go);}
    }

    internal static class NaturalSeeds {
        const string ID=NaturalSeedConfig.ID;
        static readonly Tag category=new Tag(NaturalSeedConfig.Category);
        internal static bool Registered,Enabled;
        static bool incompatibleSite;
        sealed class Plant {
            internal GameObject prefab;
            internal PlantableSeed seed;
            internal bool wall,hanging;
            internal int cost;
            internal KBatchedAnimController art;
            internal string pose;
            internal CellOffset[] cells;
            internal void ReadPreview(){
                art=null;
                pose=null;
                if(prefab==null) return;
                hanging=seed==null?prefab.HasTag(GameTags.Hanging):
                    seed.Direction==SingleEntityReceptacle.ReceptacleDirection.Bottom;
                var area=prefab.GetComponent<OccupyArea>();
                if(area!=null) cells=area.OccupiedCellsOffsets;
                // Validate optional art before changing any live controller.
                // A broken preview must not interrupt the rest of the catalog.
                try {
                    var preview=seed!=null && seed.PreviewID.IsValid?Assets.TryGetPrefab(seed.PreviewID):null;
                    if(!TryArt(preview)) TryArt(prefab);
                } catch(Exception e) {
                    art=null;
                    UnityEngine.Debug.LogWarning("[OxygenOptional] Generic plant preview for "+prefab.name+": "+e.Message);
                }
            }
            bool TryArt(GameObject candidate){
                var source=candidate==null?null:candidate.GetComponent<KBatchedAnimController>();
                if(source==null || !Ready(source.AnimFiles)) return false;
                string initial=source.initialAnim;
                bool hasPlace=false,hasIdle=false,hasInitial=false;
                foreach(var file in source.AnimFiles){
                    var data=file.GetData();
                    if(data==null || data.animCount<=0 || data.firstAnimIndex<0) return false;
                    var group=KAnimBatchManager.Instance().GetBatchGroupData(data.animBatchTag);
                    if(group==null || group.anims==null || data.firstAnimIndex>group.anims.Count-data.animCount) return false;
                    for(int i=0;i<data.animCount;i++){
                        var clip=group.anims[data.firstAnimIndex+i];
                        if(clip==null || clip.numFrames<=0 || String.IsNullOrEmpty(clip.name)) continue;
                        if(clip.name=="place") hasPlace=true;
                        if(clip.name=="idle") hasIdle=true;
                        if(clip.name==initial) hasInitial=true;
                    }
                }
                pose=hasPlace && (seed==null || !hasInitial)?"place":hasInitial?initial:hasIdle?"idle":null;
                if(pose==null) return false;
                art=source;
                return true;
            }
        }
        static bool Ready(KAnimFile[] files){
            if(files==null || files.Length==0) return false;
            foreach(var file in files)
                if(file==null || !file.IsBuildLoaded || !file.IsAnimLoaded) return false;
            return true;
        }
        static readonly Dictionary<Tag,Plant> plants=new Dictionary<Tag,Plant>();
        // Only the root occupies Klei's building layer. Protect the other
        // cells of tall/wide blueprints without writing into the world grid.
        static readonly Dictionary<int,Constructable> reserved=new Dictionary<int,Constructable>();
        static int prefabCount=-1;
        static System.Action<Constructable> unmark;
        static readonly System.Action<object> plantDelivered=Finish;
        static HarmonyMethod Hook(string name){return new HarmonyMethod(typeof(NaturalSeeds),name);}
        internal static void Install(Harmony h,bool enabled) {
            if(!enabled) { Registered=true; return; }
            var material=new HarmonyMethod(typeof(NaturalSeeds),"SiteMaterial"){priority=Priority.Last};
            h.Patch(AccessTools.DeclaredMethod(typeof(Constructable),"OnSpawn"),prefix:Hook("PrepareOrder"),
                transpiler:material,postfix:Hook("SiteTitle"));
            Registered=true;
            if(incompatibleSite) return;
            h.Patch(AccessTools.DeclaredMethod(typeof(BuildingDef),"Instantiate"),transpiler:material);
            if(incompatibleSite) return;
            var method=AccessTools.DeclaredMethod(typeof(Constructable),"UnmarkArea",Type.EmptyTypes);
            if(method==null) throw new MissingMethodException("Constructable.UnmarkArea");
            unmark=(System.Action<Constructable>)Delegate.CreateDelegate(typeof(System.Action<Constructable>),method);
            h.Patch(AccessTools.DeclaredMethod(typeof(GeneratedBuildings),"LoadGeneratedBuildings"),
                prefix:new HarmonyMethod(typeof(NaturalSeeds),"Menu"){priority=Priority.Last});
            h.Patch(AccessTools.DeclaredMethod(typeof(MaterialSelector),"GetValidMaterials"),postfix:Hook("Materials"));
            h.Patch(AccessTools.DeclaredMethod(typeof(MaterialSelectionPanel),"Filter"),postfix:Hook("Stock"));
            h.Patch(AccessTools.DeclaredMethod(typeof(Recipe),"GetAllIngredients",new[]{typeof(IList<Tag>)}),postfix:Hook("Quantity"));
            h.Patch(AccessTools.DeclaredMethod(typeof(Constructable),"OnCancel"),prefix:Hook("Cancel"));
            h.Patch(AccessTools.DeclaredMethod(typeof(BuildingDef),"IsValidPlaceLocation",new[]{typeof(GameObject),typeof(int),
                typeof(Orientation),typeof(bool),typeof(string).MakeByRefType(),typeof(bool)}),postfix:Hook("Location"));
            h.Patch(AccessTools.DeclaredMethod(typeof(BuildTool),"TryBuild"),prefix:Hook("Instant"));
            h.Patch(AccessTools.DeclaredMethod(typeof(BuildTool),"OnActivateTool"),postfix:Hook("Preview"));
            h.Patch(AccessTools.DeclaredMethod(typeof(Constructable),"PlaceDiggables"),prefix:Hook("DeliveryOnly"));
            h.Patch(AccessTools.DeclaredMethod(typeof(Constructable),"OnCleanUp"),prefix:Hook("Release"));
            // OnDestroy runs for both ordinary teardown and switching saves.
            h.Patch(AccessTools.DeclaredMethod(typeof(Game),"OnDestroy"),prefix:Hook("ClearPlans"));
            Enabled=true;
            Entry.Attempt("seed quantities in material picker",delegate{
                foreach(var name in new[]{"RefreshToggleContents","IsEnoughMass","SetToggleBGImage","AutoSelectAvailableMaterialInternal"})
                    h.Patch(AccessTools.DeclaredMethod(typeof(MaterialSelector),name),
                        transpiler:new HarmonyMethod(typeof(NaturalSeeds),"PickerCost"){priority=Priority.Last});
            });
        }
        internal static void RegisterNames(){
            const string prefix="STRINGS.BUILDINGS.PREFABS.OONATURALSEED.";
            Strings.Add(prefix+"NAME","<link=\"OONATURALSEED\">自然植株</link>");
            Strings.Add(prefix+"EFFECT","选择一颗种子将他种植到世界中的任何角落！\n后挡后挡，假如是壁挂植物或者挂顶植物可得遵循物理法则哦。");
            Strings.Add(prefix+"DESC","若是你想，你甚至可以消耗对应的质量将六角根放回你的世界。");
            if(!Enabled) return;
            Strings.Add("STRINGS.MISC.TAGS.OONATURALSEEDMATERIAL","种子或野生果实");
            Strings.Add("STRINGS.MISC.TAGS.OONATURALSEEDMATERIAL_DESC","通常需要一颗种子，一次性植物按每株挖掘产量消耗。");
        }
        static void Menu(){
            if(!Enabled) return;
            var categories=TUNING.BUILDINGS.PLANSUBCATEGORYSORTING;
            if(!categories.ContainsKey(ID)) categories.Add(ID,"farming");
            var farm=TUNING.BUILDINGS.PLANORDER.Find(plan=>plan.category==new HashedString("Farm"));
            var list=farm.buildingAndSubcategoryData;
            if(list!=null && !list.Exists(item=>item.Key==ID))
                ModUtil.AddBuildingToPlanScreen("Farm",ID,"farming",list.Count==0?null:list[0].Key,ModUtil.BuildingOrdering.Before);
        }
        static void Catalog(){
            if(Assets.Prefabs==null || prefabCount==Assets.Prefabs.Count) return;
            plants.Clear();
            foreach(var item in Assets.Prefabs){
                if(item==null || String.IsNullOrEmpty(item.PrefabTag.Name)) continue;
                var seed=item.GetComponent<PlantableSeed>();
                if(seed!=null && seed.PlantID.IsValid && item.GetComponent<Pickupable>()!=null){
                    var crop=Assets.TryGetPrefab(seed.PlantID);
                    if(crop!=null && crop.GetComponent<UprootedMonitor>()!=null)
                        plants[item.PrefabTag]=new Plant{prefab=crop,seed=seed,cost=1,
                            wall=seed.requireBackWallPlantable || item.HasTag(GameTags.BackwallSeed)};
                    continue;
                }
                // The seed producer is the game's source of both the item tag
                // and the number of units returned by uprooting a forage plant.
                if(!item.PrefabTag.Name.EndsWith("ForagePlantPlanted",StringComparison.Ordinal)) continue;
                var producer=item.GetComponent<SeedProducer>();
                if(!UsableFruit(producer)) continue;
                Tag tag=new Tag(producer.seedInfo.seedId);
                var fruit=Assets.TryGetPrefab(tag);
                if(fruit!=null && fruit.GetComponent<Pickupable>()!=null)
                    plants[tag]=new Plant{prefab=item.gameObject,cost=producer.seedInfo.newSeedsProduced};
            }
            foreach(var plant in plants.Values) plant.ReadPreview();
            prefabCount=Assets.Prefabs.Count;
        }
        static bool UsableFruit(SeedProducer producer){
            return producer!=null && producer.seedInfo.productionType==SeedProducer.ProductionType.DigOnly &&
                producer.seedInfo.newSeedsProduced>0 && !String.IsNullOrEmpty(producer.seedInfo.seedId) &&
                producer.GetComponent<UprootedMonitor>()!=null;
        }
        static void ClearPlans(){
            HexalentPlan.Clear();
            reserved.Clear();
            plants.Clear();
            prefabCount=-1;
        }
        static void Materials(Tag __0,List<Tag> __result){
            if(__0!=category || !Enabled || __result==null) return;
            Catalog();
            foreach(var tag in plants.Keys) if(!__result.Contains(tag)) __result.Add(tag);
        }
        static void Stock(Tag __0,ref MaterialSelectionPanel.SelectedElemInfo __result){
            if(__0!=category || ClusterManager.Instance==null || ClusterManager.Instance.activeWorld==null) return;
            Catalog();
            var inventory=ClusterManager.Instance.activeWorld.worldInventory;
            if(inventory==null) return;
            foreach(var pair in plants) {
                float quantity=inventory.GetAmount(pair.Key,true);
                if(quantity>=pair.Value.cost && quantity>__result.kgAvailable) {
                    __result.element=pair.Key;
                    __result.kgAvailable=quantity;
                }
            }
        }
        static void Quantity(Recipe __instance,Recipe.Ingredient[] __result){
            if(__instance.Result!=ID || __result==null || __result.Length!=1) return;
            Catalog();
            Plant selected;
            if(plants.TryGetValue(__result[0].tag,out selected)) __result[0].amount=selected.cost;
        }
        // Klei uses one activeMass for all alternatives in a material slot.
        // Use the tag being queried by GetAmount, without writing to the
        // selector, other mods' material sliders or the shared recipe.
        static float Amount(float original,Recipe.Ingredient slot,Tag tag){
            Plant p;
            return slot!=null && slot.tag==category && plants.TryGetValue(tag,out p)?p.cost:original;
        }
        static IEnumerable<CodeInstruction> PickerCost(IEnumerable<CodeInstruction> instructions,MethodBase __originalMethod){
            var body=new List<CodeInstruction>(instructions);
            var get=AccessTools.Method(typeof(WorldInventory),"GetAmount",new[]{typeof(Tag),typeof(bool)});
            var mass=AccessTools.Field(typeof(MaterialSelector),"activeMass");
            var slot=AccessTools.Field(typeof(MaterialSelector),"activeIngredient");
            var cost=AccessTools.Method(typeof(NaturalSeeds),"Amount");
            if(get==null || mass==null || slot==null || cost==null)
                return Entry.Keep(body,"Material selector "+__originalMethod.Name);
            // Each stock GetAmount starts a new tag scope. In particular the
            // auto-selector reads one mass for the first tag, two for the next.
            int[] expected=__originalMethod.Name=="AutoSelectAvailableMaterialInternal"?new[]{1,2}:
                __originalMethod.Name=="RefreshToggleContents"?new[]{3}:new[]{1};
            int group=-1,remaining=0;
            CodeInstruction tag=null;
            var result=new List<CodeInstruction>();
            for(int i=0;i<body.Count;i++){
                var op=body[i];
                result.Add(op);
                if(op.Calls(get)){
                    if(i<2 || remaining!=0 || ++group>=expected.Length)
                        return Entry.Keep(body,"Material selector "+__originalMethod.Name);
                    remaining=expected[group];
                    var load=body[i-2];
                    tag=(load.IsLdloc() || load.IsLdarg()) && body[i-1].LoadsConstant(1)?load:null;
                }
                if(!op.LoadsField(mass)) continue;
                if(tag==null || remaining--<=0) return Entry.Keep(body,"Material selector "+__originalMethod.Name);
                result.Add(new CodeInstruction(OpCodes.Ldarg_0));
                result.Add(new CodeInstruction(OpCodes.Ldfld,slot));
                result.Add(new CodeInstruction(tag.opcode,tag.operand));
                result.Add(new CodeInstruction(OpCodes.Call,cost));
            }
            return remaining==0 && group+1==expected.Length?result:Entry.Keep(body,"Material selector "+__originalMethod.Name);
        }
        // Reuse the game's plant drawing, keeping the construction shader,
        // validity tint and layer of this particular ghost. Never change a
        // shared prefab or animate an actual crop just to draw a blueprint.
        static void Draw(GameObject ghost,Plant plant){
            if(ghost==null || plant==null || plant.prefab==null || String.IsNullOrEmpty(plant.pose)) return;
            var source=plant.art;
            if(source==null || !Ready(source.AnimFiles)) return;
            var anim=ghost.GetComponent<KBatchedAnimController>();
            if(anim==null || !Ready(anim.AnimFiles)) return;
            var original=anim.AnimFiles;
            var previous=anim.initialAnim;
            try {
                ApplyArt(anim,plant,source);
            } catch(Exception e) {
                // Disable just this drawing until the next catalog rebuild.
                plant.art=null;
                UnityEngine.Debug.LogWarning("[OxygenOptional] Plant drawing skipped: "+e.Message);
                try {
                    if(anim!=null && Ready(original)){
                        anim.SwapAnims(original);
                        anim.initialAnim=previous;
                        if(anim.HasAnimation(previous)) anim.Play(previous,KAnim.PlayMode.Paused);
                    }
                } catch(Exception restoreError){
                    UnityEngine.Debug.LogWarning("[OxygenOptional] Plant preview reset: "+restoreError.Message);
                }
            }
        }
        static void ApplyArt(KBatchedAnimController anim,Plant plant,KBatchedAnimController source){
            if(anim.AnimFiles.Length!=1 || source.AnimFiles.Length!=1 || anim.AnimFiles[0]!=source.AnimFiles[0])
                anim.SwapAnims(source.AnimFiles);
            var state=plant.pose;
            if(!anim.HasAnimation(state)) throw new InvalidOperationException("Missing pose "+state);
            anim.animScale=source.animScale;
            anim.Offset=source.Offset;
            anim.FlipX=source.FlipX;
            anim.FlipY=source.FlipY;
            anim.initialAnim=state;
            anim.initialMode=KAnim.PlayMode.Paused;
            anim.Play(state,KAnim.PlayMode.Paused);
            if(state!="place" && plant.seed==null && plant.prefab.PrefabID()=="ForestForagePlantPlanted" &&
                anim.AnimFiles[0].name=="podmelon_kanim" && HexalentPlan.Draw(anim)) return;
            if(state!="place" && anim.GetComponent<Constructable>()!=null)
                anim.TintColour=new Color32(160,221,255,140);
        }
        static void Preview(BuildTool __instance,BuildingDef ___def,IList<Tag> ___selectedElements){
            if(___def==null || ___def.PrefabID!=ID || ___selectedElements==null || ___selectedElements.Count!=1) return;
            Catalog();
            Plant plant;
            if(plants.TryGetValue(___selectedElements[0],out plant)) Draw(__instance.visualizer,plant);
        }
        static void SiteTitle(Constructable __instance,global::Building ___building){
            if(___building==null || ___building.Def.PrefabID!=ID) return;
            var tags=__instance.SelectedElementsTags;
            Plant plant;
            if(!Enabled || tags==null || tags.Count!=1 || !plants.TryGetValue(tags[0],out plant) || plant.prefab==null) return;
            Footprint(__instance,plant,true);
            var selectable=__instance.GetComponent<KSelectable>();
            if(selectable!=null) selectable.SetName("自然植株 · "+plant.prefab.PrefabID().ProperNameStripLink());
            Draw(__instance.gameObject,plant);
        }
        static void Footprint(Constructable order,Plant plant,bool claim){
            if(plant.cells==null) return;
            int root=Grid.PosToCell(order);
            foreach(var offset in plant.cells){
                if(!Grid.IsCellOffsetValid(root,offset)) continue;
                int cell=Grid.OffsetCell(root,offset);
                if(cell==root) continue;
                Constructable current;
                reserved.TryGetValue(cell,out current);
                if(claim && current==null) reserved[cell]=order;
                if(!claim && current==order) reserved.Remove(cell);
            }
        }
        static void Release(Constructable __instance,global::Building ___building){
            if(reserved.Count==0 || ___building==null || ___building.Def==null || ___building.Def.PrefabID!=ID) return;
            var tags=__instance.SelectedElementsTags;
            Plant plant;
            if(tags!=null && tags.Count==1 && plants.TryGetValue(tags[0],out plant)) Footprint(__instance,plant,false);
        }
        static bool PrepareOrder(Constructable __instance,global::Building ___building,ref bool ___materialNeedsCleared){
            if(___building==null || ___building.Def==null || ___building.Def.PrefabID!=ID) return true;
            if(Enabled){
                Catalog();
                var tags=__instance.SelectedElementsTags;
                if(tags!=null && tags.Count==1 && plants.ContainsKey(tags[0])) return true;
            }
            // Disable / missing seed on reload: do not create a new FetchList
            // or reservation. Wait for the serialized Storage to finish loading.
            ___materialNeedsCleared=true;
            GameScheduler.Instance.ScheduleNextGameTick("OO.ReturnSeed",Refund,__instance);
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
            if(___building!=null && ___building.Def!=null && ___building.Def.PrefabID==ID)
                ReturnStored(___storage);
        }
        // A seed tag is not a chemical element. Adapt only the two primary-element
        // lookups used by a construction site, preserving the real seed tag for
        // the order, delivery, reservations, save file and cancellation.
        static IEnumerable<CodeInstruction> SiteMaterial(IEnumerable<CodeInstruction> instructions,MethodBase __originalMethod){
            var get=AccessTools.Method(typeof(ElementLoader),"GetElement",new[]{typeof(Tag)});
            var target=AccessTools.Method(typeof(NaturalSeeds),__originalMethod.DeclaringType==typeof(BuildingDef)?"DefinitionElement":"OrderElement");
            var fetch=AccessTools.Field(typeof(Database.ChoreTypes),"BuildFetch");
            var building=AccessTools.Field(typeof(Constructable),"building");
            var code=new List<CodeInstruction>(instructions);
            bool order=__originalMethod.DeclaringType==typeof(Constructable);
            if(get==null || target==null || code.FindAll(i=>i.Calls(get)).Count!=1 ||
                (order && (fetch==null || building==null || code.FindAll(i=>i.LoadsField(fetch)).Count!=1))) {
                // Keep the hidden prefab and the refund path for saved orders.
                incompatibleSite=true;
                Enabled=false;
                return Entry.Keep(code,"Seed construction "+__originalMethod.Name);
            }
            var result=new List<CodeInstruction>(code.Count+4);
            foreach(var instruction in code){
                if(instruction.Calls(get)){
                    var replacement=new CodeInstruction(instruction){operand=target};
                    result.Add(new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(replacement));
                    result.Add(replacement);
                } else result.Add(instruction);
                if(order && instruction.LoadsField(fetch)){
                    result.Add(new CodeInstruction(OpCodes.Ldarg_0));
                    result.Add(new CodeInstruction(OpCodes.Ldfld,building));
                    result.Add(new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(NaturalSeeds),"SeedDelivery")));
                }
            }
            return result;
        }
        static ChoreType SeedDelivery(ChoreType original,global::Building site){
            return site.Def.PrefabID==ID?Db.Get().ChoreTypes.FarmFetch:original;
        }
        static Element OrderElement(Tag tag,Constructable order){
            var normal=ElementLoader.GetElement(tag);
            if(normal!=null) return normal;
            var building=order.GetComponent<global::Building>();
            return DefinitionElement(tag,building==null?null:building.Def);
        }
        static Element DefinitionElement(Tag tag,BuildingDef def){
            if(def==null || def.PrefabID!=ID) return ElementLoader.GetElement(tag);
            var item=Assets.TryGetPrefab(tag);
            var primary=item==null?null:item.GetComponent<PrimaryElement>();
            return primary!=null && primary.Element!=null?primary.Element:ElementLoader.FindElementByHash(SimHashes.Dirt);
        }
        static bool Suitable(int cell,Plant plant){
            if(!Grid.IsValidCell(cell) || Grid.Solid[cell] || reserved.ContainsKey(cell) || Grid.Objects[cell,(int)ObjectLayer.Building]!=null ||
                Grid.Objects[cell,(int)ObjectLayer.Plants]!=null || plant.prefab==null) return false;
            if(plant.cells!=null) foreach(var offset in plant.cells){
                if(!Grid.IsCellOffsetValid(cell,offset)) return false;
                int c=Grid.OffsetCell(cell,offset);
                if(Grid.WorldIdx[c]!=Grid.WorldIdx[cell] || Grid.Solid[c] || reserved.ContainsKey(c) || Grid.Objects[c,(int)ObjectLayer.Building]!=null ||
                    Grid.Objects[c,(int)ObjectLayer.Plants]!=null) return false;
            }
            if(plant.wall && (!BackwallManager.HasBackwall(cell) || Grid.Objects[cell,(int)ObjectLayer.Backwall]!=null)) return false;
            if(plant.seed!=null) return plant.seed.TestSuitableGround(cell);
            int support=plant.hanging?Grid.CellAbove(cell):Grid.CellBelow(cell);
            if(!Grid.IsValidCell(support) || Grid.WorldIdx[support]!=Grid.WorldIdx[cell] || !Grid.Solid[support] ||
                Grid.Foundation[support] || Grid.Element[support].hardness>=150) return false;
            var foundation=plant.prefab.GetComponent<UprootedMonitor>();
            var water=plant.prefab.GetComponent<DrowningMonitor>();
            return foundation!=null && foundation.IsSuitableFoundation(cell) && (water==null || water.IsCellSafe(cell));
        }
        static void Location(BuildingDef __instance,int __1,ref string __4,ref bool __result){
            if(!__result || __instance.PrefabID!=ID) return;
            if(!Enabled) { __result=false; __4="自然植株与当前建造规则不兼容"; return; }
            if(PlanScreen.Instance==null) return;
            var screen=PlanScreen.Instance.ProductInfoScreen;
            var panel=screen==null?null:screen.materialSelectionPanel;
            if(panel==null || !panel.isActiveAndEnabled || !panel.AllSelectorsSelected()) return;
            Catalog();
            Plant plant;
            if(!plants.TryGetValue(panel.CurrentSelectedElement,out plant) || Suitable(__1,plant)) return;
            __result=false;
            __4=plant.wall?"需要合适的天然背景墙和生长空间":
                plant.hanging?
                "需要合适的天然顶壁和向下生长的空间":"需要合适的天然地面和生长空间";
        }
        static bool Instant(int __0,BuildingDef ___def,IList<Tag> ___selectedElements){
            if(___def==null || ___def.PrefabID!=ID) return true;
            if(!Enabled || ___selectedElements==null || ___selectedElements.Count!=1) return false;
            Catalog();
            Plant plant;
            if(!plants.TryGetValue(___selectedElements[0],out plant) || !Suitable(__0,plant)) return false;
            if(!DebugHandler.InstantBuildMode && !(Game.Instance.SandboxModeActive && SandboxToolParameterMenu.instance!=null &&
                SandboxToolParameterMenu.instance.settings.InstantBuild)) return true;
            if(Grid.WorldIdx[__0]==ClusterManager.Instance.activeWorldId)
                Spawn(plant,__0).SetActive(true);
            return false;
        }
        // Sandbox instant placement and dig-only fruits have no PlantableSeed.
        static GameObject Spawn(Plant plant,int cell){
            var pos=Grid.CellToPosCBC(cell,Grid.SceneLayer.BuildingFront);
            return GameUtil.KInstantiate(plant.prefab,pos,Grid.SceneLayer.BuildingFront);
        }
        // Both OnSpawn and OnFetchListComplete call PlaceDiggables. Skip its
        // dig/uproot subscriptions and Build chore. A full order loaded from
        // a save can visit both paths synchronously, so queue it only once.
        static bool DeliveryOnly(Constructable __instance,global::Building ___building,FetchList2 ___fetchList,ref bool ___finished){
            if(___building==null || ___building.Def==null || ___building.Def.PrefabID!=ID) return true;
            if(___fetchList==null && !___finished){
                ___finished=true;
                GameScheduler.Instance.ScheduleNextGameTick("OO.Plant",plantDelivered,__instance);
            }
            return false;
        }
        static void Finish(object data){
            var order=data as Constructable;
            if(order==null) return;
            var storage=order.GetComponent<Storage>();
            try {
                var tags=order.SelectedElementsTags;
                Plant plant;
                if(tags==null || tags.Count!=1 || !plants.TryGetValue(tags[0],out plant) ||
                    storage==null || storage.GetAmountAvailable(tags[0])<plant.cost) return;
                int cell=Grid.PosToCell(order);
                Footprint(order,plant,false);
                unmark(order);
                if(!Suitable(cell,plant)) return;
                if(plant.seed!=null){
                    // TryPlant uses the delivered item, copies its mutation and
                    // takes exactly one unit. Any refused seed is returned below.
                    var item=storage.FindFirst(tags[0]);
                    var seed=item==null?null:item.GetComponent<PlantableSeed>();
                    if(seed!=null && seed.PlantID==plant.seed.PlantID && Grid.PosToCell(item)==cell &&
                        item.GetComponent<PrimaryElement>().Units>=1f) seed.TryPlant(true);
                } else {
                    var crop=Spawn(plant,cell);
                    storage.ConsumeIgnoringDisease(tags[0],plant.cost);
                    crop.SetActive(true);
                }
            } catch(Exception e){
                UnityEngine.Debug.LogWarning("[OxygenOptional] Plant order cancelled: "+e);
            } finally {
                ReturnStored(storage);
                order.DeleteObject();
            }
        }
    }
}
