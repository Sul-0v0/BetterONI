using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace OxygenOptional {
    internal static class MutantSeeds {
        delegate GameObject Produce(SeedProducer plant,string id,int units,bool canMutate);
        static Produce produce;
        static float baseChance;
        static bool agriculture;
        static Descriptor description;

        internal static void Install(Harmony harmony,Settings settings) {
            var option=Option.ByKey("MutantSeedChancePercent");
            int chance=settings.Get(option);
            if(chance==option.Off) chance=option.Stock;
            baseChance=chance/10000f;
            agriculture=settings.Get("MutantSeedAgriculture")==1;
            string percent=option.Format(chance,false)+"%";
            description=new Descriptor("额外变异种子  "+percent+(agriculture?" + 农业加成":""),
                "收获时有 "+percent+" 的基础几率额外获得 1 粒与母株变异相同的种子。"+
                (agriculture?"按收获者的农业属性增加几率，最高 100%。":"不受收获者的农业属性影响。"),
                Descriptor.DescriptorType.Effect,false);

            var type=typeof(SeedProducer);
            var method=AccessTools.DeclaredMethod(type,"ProduceSeed",new[]{typeof(string),typeof(int),typeof(bool)});
            var picked=AccessTools.DeclaredMethod(type,"CropPicked",new[]{typeof(object)});
            if(method==null || picked==null || AccessTools.Field(type,"droppedSeedAlready")==null)
                throw new MissingMemberException("SeedProducer harvest API changed");
            produce=(Produce)Delegate.CreateDelegate(typeof(Produce),method);
            harmony.Patch(picked,postfix:new HarmonyMethod(typeof(MutantSeeds),"AfterPick"));
            var details=AccessTools.DeclaredMethod(type,"CollectDescriptors",new[]{typeof(GameObject),typeof(List<Descriptor>)});
            if(details!=null) harmony.Patch(details,postfix:new HarmonyMethod(typeof(MutantSeeds),"Describe"));
        }

        static bool Eligible(SeedProducer plant) {
            // Mutations turn Harvest into Sterile. Grain and beans retain Crop:
            // their edible stack must stay separate from this one extra seed.
            var info=plant.seedInfo;
            if(info.productionType!=SeedProducer.ProductionType.Sterile &&
               info.productionType!=SeedProducer.ProductionType.Crop) return false;
            var parent=plant.GetComponent<MutantPlant>();
            if(parent==null || parent.IsOriginal || string.IsNullOrEmpty(info.seedId)) return false;
            // Blight can replace the seed with a rot pile, which cannot inherit mutations.
            var prefab=Assets.GetPrefab(info.seedId);
            var seed=prefab==null?null:prefab.GetComponent<MutantPlant>();
            return seed!=null && seed.SpeciesID==parent.SpeciesID;
        }

        static float Chance(WorkerBase worker) {
            if(!agriculture || worker==null) return baseChance;
            var converters=worker.GetComponent<Klei.AI.AttributeConverters>();
            var bonus=converters==null?null:converters.Get(Db.Get().AttributeConverters.SeedHarvestChance);
            return bonus==null?baseChance:Mathf.Clamp01(baseChance+bonus.Evaluate());
        }

        static void AfterPick(SeedProducer __instance,bool ___droppedSeedAlready) {
            // A mature uprooted plant can still emit CropPicked after returning its seed.
            if(___droppedSeedAlready || !Eligible(__instance)) return;
            var harvest=__instance.GetComponent<Harvestable>();
            var worker=harvest==null?null:harvest.completed_by;
            float chance=Chance(worker);
            if(!(chance>0f) || (chance<1f && UnityEngine.Random.Range(0f,1f)>=chance)) return;
            // The native non-reroll path copies the mother's mutations and analysis state.
            var seed=produce(__instance,__instance.seedInfo.seedId,1,false);
            if(seed!=null) seed.Trigger((int)GameHashes.WorkableEntombOffset,(object)worker);
        }

        static void Describe(SeedProducer __instance,List<Descriptor> __1) {
            if(!Eligible(__instance)) return;
            int last=__1.Count-1;
            if(last>=0 && __instance.seedInfo.productionType==SeedProducer.ProductionType.Sterile &&
               __1[last].text==(string)STRINGS.UI.GAMEOBJECTEFFECTS.MUTANT_STERILE)
                __1[last]=description;
            else __1.Add(description);
        }
    }
}
