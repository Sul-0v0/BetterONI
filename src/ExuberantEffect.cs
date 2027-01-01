using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace OxygenOptional {
    internal static class ExuberantEffect {
        const string Original="mutate_stink_fx_kanim";
        // Stock and Amber use the vanilla clip. Only a selected custom clip is loaded.
        static readonly string[] Clips={null,null,"honey","petal","ripe","jade"};
        static ConditionalWeakTable<StandardCropPlant,SizeLink> sizes;
        static string stem;
        static KAnimFile registered;

        internal static void Install(Harmony harmony,int choice) {
            if(choice<=0 || choice>=Clips.Length)return;
            var create=AccessTools.DeclaredMethod(typeof(Klei.AI.PlantMutation),"CreateFXObject",
                new[]{typeof(MutantPlant),typeof(string),typeof(string),typeof(float)});
            if(create==null)throw new MissingMethodException("PlantMutation.CreateFXObject");
            if(Clips[choice]!=null) {
                stem="oo_ripe_"+Clips[choice];
                // Run inside Assets.LoadAnims, while ONI is accepting mod animations.
                var load=AccessTools.DeclaredMethod(typeof(KMod.Manager),"Load",new[]{typeof(KMod.Content)});
                if(load==null)throw new MissingMethodException("KMod.Manager.Load");
                harmony.Patch(load,postfix:new HarmonyMethod(typeof(ExuberantEffect),"LoadClip"));
                var refresh=AccessTools.DeclaredMethod(typeof(StandardCropPlant),"RefreshPositionPercent",Type.EmptyTypes);
                if(refresh!=null) {
                    sizes=new ConditionalWeakTable<StandardCropPlant,SizeLink>();
                    harmony.Patch(refresh,postfix:new HarmonyMethod(typeof(ExuberantEffect),"GrowthChanged"));
                }
            }
            harmony.Patch(create,prefix:new HarmonyMethod(typeof(ExuberantEffect),"Pick"),
                postfix:new HarmonyMethod(typeof(ExuberantEffect),"Finish"));
        }

        static byte[] Read(string suffix) {
            var name="OxygenOptional.Exuberant."+stem+suffix;
            using(var stream=typeof(ExuberantEffect).Assembly.GetManifestResourceStream(name)) {
                if(stream==null)throw new FileNotFoundException(name);
                using(var reader=new BinaryReader(stream))return reader.ReadBytes((int)stream.Length);
            }
        }
        static void LoadClip(KMod.Content __0) {
            if(__0!=KMod.Content.Animation || registered!=null)return;
            Entry.Attempt("exuberant animation "+stem,delegate {
                var name=stem+"_kanim";
                foreach(var other in Assets.ModLoadedKAnims)
                    if(other!=null && other.name==name)return;
                var clip=new KAnimFile.Mod {anim=Read("_anim.bytes"),build=Read("_build.bytes")};
                var texture=new Texture2D(2,2,TextureFormat.RGBA32,false);
                try {
                    if(!ImageConversion.LoadImage(texture,Read(".png"),true))throw new InvalidDataException(stem);
                    texture.name=stem;
                    texture.wrapMode=TextureWrapMode.Clamp;
                    clip.textures=new List<Texture2D>{texture};
                    registered=ModUtil.AddKAnimMod(name,clip);
                } finally {
                    if(registered==null)UnityEngine.Object.Destroy(texture);
                }
            });
        }
        // Neither the shared gas effect nor other mutations' artwork is modified.
        static void Pick(MutantPlant __0,ref string __1,string __2,out bool __state) {
            __state=false;
            if(__1!=Original || __2!="_FGFX" || __0==null || __0.MutationIDs==null ||
                !__0.MutationIDs.Contains("rottenHeaps"))return;
            if(stem==null) { __state=true; return; }
            KAnimFile file;
            if(registered!=null && Assets.TryGetAnim(registered.name,out file) && file==registered)
                __1=registered.name;
        }
        static void Finish(MutantPlant __0,string __1,string __2,bool __state) {
            if(__0==null || __2!="_FGFX")return;
            if(!__state && (registered==null || __1!=registered.name))return;
            var parent=__0.transform;
            string name=__0.name+__2;
            for(int i=parent.childCount-1;i>=0;i--) {
                var child=parent.GetChild(i);
                if(child.name!=name)continue;
                var ac=child.GetComponent<KBatchedAnimController>();
                if(ac==null || ac.AnimFiles==null || ac.AnimFiles.Length!=1 || ac.AnimFiles[0]==null)continue;
                if(__state && ac.AnimFiles[0].name==Original){
                    ac.TintColour=new Color32(108,167,133,214);
                    ac.HighlightColour=new Color32(126,48,41,255);
                    return;
                }
                if(!__state && ac.AnimFiles[0]==registered){
                    if(stem=="oo_ripe_honey" || stem=="oo_ripe_jade"){
                        // ONI turns hanging-plant effects upside down. Keep the
                        // sparkles below the attachment and let them rise too.
                        if(__0.HasTag(GameTags.Hanging))ac.Rotation=0f;
                        int cell=Grid.PosToCell(__0.gameObject);
                        if(Grid.IsValidCell(cell) && ac.CurrentAnim!=null){
                            int x,y;
                            Grid.CellToXY(cell,out x,out y);
                            ac.SetPositionPercent((Phase(x,y)+.05f)/120f);
                            // Also refresh the visible frame if the game is paused.
                            ac.UpdateAnim(0f);
                            ac.SetDirty();
                        }
                    }
                    BindSize(__0,ac);
                    return;
                }
            }
        }

        // Set the initial frame once. Neighbours peak about half a pulse apart;
        // successive groups start on different marks in the four-second loop.
        static int Phase(int x,int y){
            return (34*x+47*y+((x+y)%3))%120;
        }

        // Anchor growth at the soil or, for hanging plants, at the ceiling.
        sealed class SizeLink {
            internal Growing growth;
            internal KBatchedAnimController fx;
            internal float scale,halfHeight;
            internal Vector3 offset;
            int step=-1;
            internal void Cut(object unused){Resize(0);}
            internal void Refresh(object unused){
                if(growth!=null)Resize(growth.PercentOfCurrentHarvest());
            }
            internal void Tags(object data){
                var change=data as Boxed<TagChangedEventData>;
                if(change!=null && change.value.tag==GameTags.FullyGrown)Refresh(null);
            }
            internal void Resize(float percent){
                int n=Mathf.RoundToInt(48*Mathf.Clamp01(percent));
                if(fx==null || step==n)return;
                step=n;
                float ratio=.42f+.58f*(n/48f);
                fx.animScale=scale*ratio;
                float y=halfHeight*(1-ratio);
                if(halfHeight>0 && (stem=="oo_ripe_honey" || stem=="oo_ripe_jade"))
                    y-=1.1f*ratio;
                fx.Offset=offset+new Vector3(0,y,0);
            }
            internal void Set(KBatchedAnimController ac){
                if(fx==ac)return;
                fx=ac; scale=ac.animScale; offset=ac.Offset; step=-1;
                Refresh(null);
            }
        }
        static void GrowthChanged(StandardCropPlant __instance){
            SizeLink link;
            if(sizes.TryGetValue(__instance,out link))link.Refresh(null);
        }
        static void BindSize(MutantPlant plant,KBatchedAnimController ac){
            if(sizes==null)return;
            var crop=plant.GetComponent<StandardCropPlant>();
            var growth=plant.GetComponent<Growing>();
            var area=plant.GetComponent<OccupyArea>();
            if(crop==null || growth==null || area==null)return;
            SizeLink link;
            if(!sizes.TryGetValue(crop,out link)){
                link=new SizeLink {growth=growth,
                    halfHeight=area.GetExtents().height*(plant.HasTag(GameTags.Hanging)?.5f:-.5f)};
                sizes.Add(crop,link);
                plant.Subscribe((int)GameHashes.Harvest,link.Cut);
                plant.Subscribe((int)GameHashes.ConsumePlant,link.Refresh);
                plant.Subscribe((int)GameHashes.TagsChanged,link.Tags);
            }
            link.Set(ac);
        }
    }
}
