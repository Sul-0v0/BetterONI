using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace OxygenOptional {
    // Query the same coolant batch as the selected recipe, without reserving any liquid.
    internal static class RefineryForecast {
        internal static void Install(Harmony h) {
            h.Patch(AccessTools.DeclaredMethod(typeof(LiquidCooledRefinery),"AdditionalEffectsForRecipe"),
                postfix:new HarmonyMethod(typeof(RefineryForecast),"Describe"));
            h.Patch(AccessTools.DeclaredMethod(typeof(SelectedRecipeQueueScreen),"RefreshResultDescriptors"),
                postfix:new HarmonyMethod(typeof(RefineryForecast),"Bind"));
        }
        // Klei creates this list only when the recipe changes. Update just the
        // displayed forecast while the same recipe stays open and coolant arrives.
        static void Bind(SelectedRecipeQueueScreen __instance,ComplexFabricator ___target,
                         System.Collections.IDictionary ___recipeEffectsDescriptorRows) {
            var r=___target as LiquidCooledRefinery;
            if(r==null || ___recipeEffectsDescriptorRows==null ||
                !r.HasTag(new Tag(MetalRefineryConfig.ID))) return;
            foreach(GameObject row in ___recipeEffectsDescriptorRows.Values) {
                var refs=row==null?null:row.GetComponent<HierarchyReferences>();
                if(refs==null) continue;
                var label=refs.GetReference<LocText>("Label");
                if(label==null || string.IsNullOrEmpty(label.text) ||
                    !(label.text.StartsWith("预计出液：",StringComparison.Ordinal) ||
                      label.text.StartsWith("出液预估：",StringComparison.Ordinal))) continue;
                var recipes=(List<ComplexRecipe>)AccessTools.PropertyGetter(typeof(SelectedRecipeQueueScreen),
                    "selectedRecipes").Invoke(__instance,null);
                if(recipes==null || recipes.Count==0) return;
                var live=row.AddOrGet<RefineryReading>();
                live.Refinery=r;
                live.Recipe=recipes[0];
                live.Label=label;
                live.Tip=refs.GetReference<ToolTip>("Tooltip");
                return;
            }
        }
        struct Portion {
            internal Element Liquid;
            internal float Kg, Kelvin;
        }
        static string Temp(float kelvin) { return GameUtil.GetFormattedTemperature(kelvin); }
        internal static void Describe(LiquidCooledRefinery __instance,ComplexRecipe __0,List<Descriptor> __result) {
            var r=__instance;
            if(__result==null || r==null || r.inStorage==null || __0==null || __0.results==null || __0.results.Length==0) return;
            var id=r.GetComponent<KPrefabID>();
            if(id==null || id.PrefabTag!=new Tag(MetalRefineryConfig.ID)) return;
            var product=Assets.TryGetPrefab(__0.results[0].material);
            var primary=product==null?null:product.GetComponent<PrimaryElement>();
            if(primary==null || primary.Element==null || !(r.minCoolantMass>0)) return;
            var metal=primary.Element;
            float heat=-GameUtil.CalculateEnergyDeltaForElementChange(metal.specificHeatCapacity,
                __0.results[0].amount,metal.highTemp,r.outputTemperature)*r.thermalFudge;
            if(float.IsNaN(heat) || float.IsInfinity(heat)) return;
            bool started=r.buildStorage!=null && r.CurrentWorkingOrder==__0 &&
                r.buildStorage.GetAmountAvailable(r.coolantTag)>0;
            var source=started?r.buildStorage:r.inStorage;
            var batch=new List<Portion>(2);
            float mass=0,capacity=0;
            // Storage.Transfer takes the first matching item and may split the last one.
            // In buildStorage the whole reserved batch is heated, even if it is oversize.
            foreach(var item in source.items) {
                if(item==null || !item.HasTag(r.coolantTag)) continue;
                var p=item.GetComponent<PrimaryElement>();
                if(p==null || !(p.Mass>0) || p.Element==null || !p.Element.IsLiquid) continue;
                float take=started?p.Mass:Math.Min(p.Mass,r.minCoolantMass-mass);
                if(!(take>0)) break;
                batch.Add(new Portion{Liquid=p.Element,Kg=take,Kelvin=p.Temperature});
                mass+=take;
                capacity+=take*p.Element.specificHeatCapacity;
                if(!started && mass>=r.minCoolantMass) break;
            }
            if(mass+.001f<r.minCoolantMass || !(capacity>0)) {
                __result.Add(new Descriptor("出液预估：冷却液不足",
                    "当前可用 "+GameUtil.GetFormattedMass(mass)+"，此配方需要 "+GameUtil.GetFormattedMass(r.minCoolantMass)+"。",
                    Descriptor.DescriptorType.Effect,false));
                return;
            }
            // Energy is apportioned by thermal capacity in SpawnOrderProduct.
            float delta=heat/capacity;
            float low=float.PositiveInfinity,high=float.NegativeInfinity;
            bool risk=false;
            var note=new StringBuilder(started?"按本批已装入的冷却液估算":"按当前进液顺序估算下一批");
            foreach(var part in batch) {
                var e=part.Liquid;
                float t=part.Kelvin+delta;
                if(float.IsNaN(t) || float.IsInfinity(t)) return;
                low=Math.Min(low,t); high=Math.Max(high,t);
                note.Append("\n").Append(e.name).Append(" ").Append(GameUtil.GetFormattedMass(part.Kg))
                    .Append("　").Append(Temp(part.Kelvin)).Append(" → ").Append(Temp(t));
                if(e.highTemp>0 && t>=e.highTemp) {
                    risk=true;
                    note.Append("　达到相变温度 ").Append(Temp(e.highTemp));
                }
            }
            if(risk) note.Append("\n冷却液可能在管道中发生相变，建议先降温或更换冷却液。");
            note.Append("\n未计入排液后的混合及沿途换热。");
            string text="预计出液："+Temp(low)+(high-low>.05f?"～"+Temp(high):"");
            if(risk) text+="  <color=#E67D65>相变风险</color>";
            __result.Add(new Descriptor(text,note.ToString(),Descriptor.DescriptorType.Effect,false));
        }
    }
    internal sealed class RefineryReading : MonoBehaviour {
        internal LiquidCooledRefinery Refinery;
        internal ComplexRecipe Recipe;
        internal LocText Label;
        internal ToolTip Tip;
        readonly List<Descriptor> reading=new List<Descriptor>(1);
        string previous;
        float next;
        void Update() {
            if(Time.unscaledTime<next || Refinery==null || Label==null) return;
            next=Time.unscaledTime+.5f;
            reading.Clear();
            RefineryForecast.Describe(Refinery,Recipe,reading);
            if(reading.Count!=1) return;
            var result=reading[0];
            if(Label.text!=result.text) Label.SetText(result.text);
            if(Tip!=null && previous!=result.tooltipText) {
                previous=result.tooltipText;
                Tip.SetSimpleTooltip(previous);
            }
        }
    }
}
