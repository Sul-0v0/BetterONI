using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace OxygenOptional {
    // Apply only during prefab construction. A pump, for example, needs no
    // patch in the simulation loop and no per-instance save data.
    internal static class MachineTuning {
        sealed class Change {
            internal Option Option;
            internal int Value;
        }
        static readonly Dictionary<MethodBase,List<Change>> changes=new Dictionary<MethodBase,List<Change>>();
        static readonly HashSet<string> unlimitedVents=new HashSet<string>(StringComparer.Ordinal);
        static readonly Dictionary<string,Change> sensorRanges=new Dictionary<string,Change>(StringComparer.Ordinal);
        internal static void Install(Harmony harmony,Settings s) {
            changes.Clear();
            unlimitedVents.Clear();
            sensorRanges.Clear();
            bool ventLabelInstalled=false,sensorHooksInstalled=false;
            foreach(Option o in Option.All) {
                int n=s.Get(o);
                if(o.Field==MachineField.None || n==o.Off) continue;
                try {
                    Type owner;
                    string method,hook;
                    Type[] args=Type.EmptyTypes;
                    Type result=typeof(void);
                    if(o.Field==MachineField.ArmRange) {
                        // Wait until the completed, in-progress and preview objects exist.
                        owner=typeof(BuildingConfigManager);
                        method="ConfigurePost"; hook="AfterBuildings";
                    } else {
                        owner=typeof(IBuildingConfig).Assembly.GetType(o.BuildingId+"Config",true);
                        if(!typeof(IBuildingConfig).IsAssignableFrom(owner)) throw new InvalidCastException(owner.Name);
                        if(o.Field==MachineField.Watts || o.Field==MachineField.TransformerHeat || o.Field==MachineField.DiffuserHeat) {
                            method="CreateBuildingDef"; hook="AfterDefinition";
                            result=typeof(BuildingDef);
                        } else {
                            method="DoPostConfigureComplete"; hook="AfterComplete";
                            args=new[]{typeof(GameObject)};
                        }
                    }
                    MethodInfo target=AccessTools.DeclaredMethod(owner,method,args);
                    if(target==null || target.IsStatic || target.IsAbstract || target.ReturnType!=result)
                        throw new MissingMethodException(owner.Name,method);
                    if(o.Unlimited(n) && !ventLabelInstalled) {
                        harmony.Patch(AccessTools.DeclaredMethod(typeof(Vent),"CollectDescriptors",
                            new[]{typeof(GameObject),typeof(List<Descriptor>)}),
                            prefix:new HarmonyMethod(typeof(MachineTuning),"DescribeVent"));
                        ventLabelInstalled=true;
                    }
                    if(o.Field==MachineField.SensorRange && !sensorHooksInstalled) {
                        sensorHooksInstalled=true;
                        harmony.Patch(AccessTools.PropertyGetter(typeof(LogicPressureSensor),"GetRanges"),
                            postfix:new HarmonyMethod(typeof(MachineTuning),"SensorRanges"));
                        Entry.Attempt("sensor input",delegate {
                            harmony.Patch(AccessTools.DeclaredMethod(typeof(ThresholdSwitchSideScreen),"SetTarget",new[]{typeof(GameObject)}),
                                postfix:new HarmonyMethod(typeof(MachineTuning),"SensorInput"));
                        });
                    }
                    List<Change> list;
                    if(!changes.TryGetValue(target,out list)) {
                        harmony.Patch(target,postfix:new HarmonyMethod(typeof(MachineTuning),hook){priority=Priority.Last});
                        changes.Add(target,list=new List<Change>());
                    }
                    list.Add(new Change{Option=o,Value=n});
                } catch(Exception e) { Skip(o.Key,e.Message); }
            }
        }

        static void Skip(string key,string reason="unexpected or modified game data") {
            Debug.LogWarning("[OxygenOptional] Skipped "+key+" ("+reason+").");
        }
        static void AfterDefinition(MethodBase __originalMethod,BuildingDef __result) {
            Apply(__originalMethod,__result,null);
        }
        static void AfterComplete(MethodBase __originalMethod,GameObject __0) {
            Apply(__originalMethod,null,__0);
        }
        static void AfterBuildings(MethodBase __originalMethod) {
            Apply(__originalMethod,null,null);
        }
        static void Apply(MethodBase method,BuildingDef def,GameObject go) {
            List<Change> list;
            if(!changes.TryGetValue(method,out list)) return;
            foreach(Change c in list) {
                Option o=c.Option;
                try {
                    bool ok;
                    if(o.Field==MachineField.ArmRange)
                        ok=ArmRange(Assets.GetBuildingDef(o.BuildingId),o.Stock,c.Value);
                    else if(def!=null)
                        ok=def.PrefabID==o.BuildingId && Definition(def,o,c.Value);
                    else {
                        var id=go==null?null:go.GetComponent<KPrefabID>();
                        ok=id!=null && id.PrefabTag.Name==o.BuildingId && ComponentValue(go,o,c.Value);
                    }
                    if(!ok) Skip(o.Key);
                } catch(Exception e) { Skip(o.Key,e.Message); }
            }
        }

        static bool Definition(BuildingDef def,Option o,int n) {
            if(o.Field==MachineField.Watts) {
                if(!def.RequiresPowerInput || def.EnergyConsumptionWhenActive!=o.Stock) return false;
                def.EnergyConsumptionWhenActive=n;
                return true;
            }
            if(def.SelfHeatKilowattsWhenActive!=1f) return false;
            if(o.Field==MachineField.TransformerHeat && def.ExhaustKilowattsWhenActive==0f) {
                def.SelfHeatKilowattsWhenActive=n/1000f;
                return true;
            }
            if(o.Field==MachineField.DiffuserHeat && def.ExhaustKilowattsWhenActive==.5f) {
                def.SelfHeatKilowattsWhenActive=n/1500f;
                def.ExhaustKilowattsWhenActive=n/3000f;
                return true;
            }
            return false;
        }

        static T Single<T>(GameObject go) where T:Component {
            var all=go.GetComponents<T>();
            return all.Length==1?all[0]:null;
        }
        static bool ComponentValue(GameObject go,Option o,int n) {
            switch(o.Field) {
                case MachineField.CoolingDelta:
                    var cooler=Single<AirConditioner>(go);
                    if(cooler==null || cooler.temperatureDelta!=-o.Stock ||
                       cooler.isLiquidConditioner!=(o.BuildingId=="LiquidConditioner")) return false;
                    cooler.temperatureDelta=-n;
                    return true;
                case MachineField.PumpRate:
                    return Pump(go,o,n);
                case MachineField.VentPressure:
                    var vent=Single<Vent>(go);
                    if(vent==null || vent.overpressureMass!=o.Stock ||
                       vent.conduitType!=(o.BuildingId=="LiquidVent"?ConduitType.Liquid:ConduitType.Gas)) return false;
                    // The vanilla check compares cell mass against this field after
                    // checking for blockages. Do not patch the simulation loop.
                    if(o.Unlimited(n)) {
                        unlimitedVents.Add(o.BuildingId);
                        vent.overpressureMass=float.PositiveInfinity;
                    } else vent.overpressureMass=n;
                    return true;
                case MachineField.SensorRange:
                    var sensor=Single<LogicPressureSensor>(go);
                    if(sensor==null || sensor.desiredState!=SensorState(o) ||
                       sensor.rangeMin!=0f || sensor.rangeMax!=o.Stock) return false;
                    sensorRanges[o.BuildingId]=new Change{Option=o,Value=n};
                    sensor.rangeMax=n;
                    return true;
                case MachineField.OxygenPressure:
                    if(o.BuildingId=="RustDeoxidizer") {
                        var rust=Single<RustDeoxidizer>(go);
                        if(rust==null || rust.maxMass!=o.Stock/1000f) return false;
                        rust.maxMass=n/1000f;
                    } else {
                        var unit=Single<Electrolyzer>(go);
                        if(unit==null || unit.maxMass!=o.Stock/1000f) return false;
                        unit.maxMass=n/1000f;
                    }
                    return true;
                case MachineField.OxygenRate:
                case MachineField.MinGasTemperature:
                    return GasOutput(Single<ElementConverter>(go),o,n);
                case MachineField.SaverWatts:
                    var controller=Single<StateMachineController>(go);
                    var fridge=controller==null?null:controller.GetDef<RefrigeratorController.Def>();
                    if(fridge==null || fridge.powerSaverEnergyUsage!=o.Stock) return false;
                    fridge.powerSaverEnergyUsage=n;
                    return true;
                case MachineField.LaunchCost:
                case MachineField.TubeCharge:
                    var tube=Single<TravelTubeEntrance>(go);
                    if(tube==null) return false;
                    if(o.Field==MachineField.LaunchCost) {
                        if(tube.joulesPerLaunch!=o.Stock*1000f || tube.jouleCapacity<n*1000f) return false;
                        tube.joulesPerLaunch=n*1000f;
                    } else {
                        if(tube.jouleCapacity!=o.Stock*1000f || tube.joulesPerLaunch>n*1000f) return false;
                        tube.jouleCapacity=n*1000f;
                    }
                    return true;
                default: return false;
            }
        }
        static bool DescribeVent(Vent __instance,List<Descriptor> __1) {
            if(!float.IsPositiveInfinity(__instance.overpressureMass)) return true;
            var id=__instance.GetComponent<KPrefabID>();
            if(id==null || !unlimitedVents.Contains(id.PrefabTag.Name)) return true;
            __1.Add(new Descriptor(STRINGS.UI.BUILDINGEFFECTS.OVER_PRESSURE_MASS.Replace("{0}",Option.UnlimitedLabel),
                "出口格质量不再限制排放。固体堵塞和自动化控制仍然有效。",Descriptor.DescriptorType.Effect,false));
            return false;
        }
        static Element.State SensorState(Option o) {
            return o.BuildingId==LogicPressureSensorGasConfig.ID?Element.State.Gas:Element.State.Liquid;
        }
        static Change ConfiguredSensor(LogicPressureSensor sensor) {
            if(sensor==null || sensor.rangeMin!=0f) return null;
            var id=sensor.GetComponent<KPrefabID>();
            Change c;
            if(id==null || !sensorRanges.TryGetValue(id.PrefabTag.Name,out c) ||
                sensor.desiredState!=SensorState(c.Option) || sensor.rangeMax!=c.Value) return null;
            return c;
        }
        // Both sliders use kg. Keep the original range on the first 70%,
        // and omit the middle stop when the new maximum is at or below it.
        static void SensorRanges(LogicPressureSensor __instance,ref NonLinearSlider.Range[] __result) {
            var c=ConfiguredSensor(__instance);
            if(c==null) return;
            int stock=c.Option.Stock,mid=stock*5;
            __result=c.Value<=mid?
                new[]{new NonLinearSlider.Range(70f,stock),new NonLinearSlider.Range(30f,c.Value)}:
                new[]{new NonLinearSlider.Range(70f,stock),new NonLinearSlider.Range(15f,mid),new NonLinearSlider.Range(15f,c.Value)};
        }
        // This field is shared by other threshold switches. Temporarily allow
        // the extra digits (gas in g, liquid in kg) plus the decimal suffix.
        sealed class InputLimit { internal int Original,Applied; }
        static readonly ConditionalWeakTable<KInputTextField,InputLimit> inputLimits=new ConditionalWeakTable<KInputTextField,InputLimit>();
        static void SensorInput(IThresholdSwitch ___thresholdSwitch,KNumberInputField ___numberInput) {
            var field=___numberInput==null?null:___numberInput.field;
            if(field==null) return;
            InputLimit old;
            if(inputLimits.TryGetValue(field,out old)) {
                if(field.characterLimit==old.Applied) field.characterLimit=old.Original;
                inputLimits.Remove(field);
            }
            if(field.characterLimit<=0 || ConfiguredSensor(___thresholdSwitch as LogicPressureSensor)==null) return;
            int needed=((int)___numberInput.maxValue).ToString(System.Globalization.CultureInfo.InvariantCulture).Length+2;
            if(field.characterLimit>=needed) return;
            inputLimits.Add(field,new InputLimit{Original=field.characterLimit,Applied=needed});
            field.characterLimit=needed;
        }
        static bool Pump(GameObject go,Option o,int n) {
            var intake=Single<ElementConsumer>(go);
            var storage=Single<Storage>(go);
            var outlet=Single<ConduitDispenser>(go);
            bool gas=o.BuildingId=="GasPump" || o.BuildingId=="GasMiniPump";
            if(intake==null || storage==null || outlet==null || !intake.storeOnConsume ||
               intake.configuration!=(gas?ElementConsumer.Configuration.AllGas:ElementConsumer.Configuration.AllLiquid) ||
               outlet.conduitType!=(gas?ConduitType.Gas:ConduitType.Liquid) ||
               intake.consumptionRate!=o.Stock/1000f || storage.capacityKg!=o.Stock/500f) return false;
            // All four stock pumps buffer two seconds. Check both values before writing either.
            storage.capacityKg=n/500f;
            intake.consumptionRate=n/1000f;
            return true;
        }
        static bool GasOutput(ElementConverter converter,Option o,int n) {
            if(converter==null) return false;
            var outputs=converter.outputElements;
            var inputs=converter.consumedElements;
            bool diffuser=o.BuildingId=="MineralDeoxidizer";
            if(inputs==null || inputs.Length!=1 || !inputs[0].IsActive ||
               inputs[0].Tag.Name!=(diffuser?"Algae":"Water") ||
               outputs==null || outputs.Length!=(diffuser?1:2) ||
               outputs[0].elementHash!=SimHashes.Oxygen ||
               (!diffuser && outputs[1].elementHash!=SimHashes.Hydrogen)) return false;
            // Clone the array of structs so a shared template cannot inherit this change.
            var copy=(ElementConverter.OutputElement[])outputs.Clone();
            if(o.Field==MachineField.OxygenRate) {
                if(!diffuser || inputs[0].MassConsumptionRate!=.55f || outputs[0].massGenerationRate!=o.Stock/1000f) return false;
                copy[0].massGenerationRate=n/1000f;
            } else {
                for(int i=0;i<copy.Length;i++) {
                    if(copy[i].useEntityTemperature || copy[i].storeOutput ||
                       copy[i].minOutputTemperature!=273.15f+o.Stock) return false;
                    copy[i].minOutputTemperature=273.15f+n;
                }
            }
            converter.outputElements=copy;
            return true;
        }
        static bool ArmRange(BuildingDef def,int stock,int n) {
            if(def==null || def.BuildingComplete==null) return false;
            var arm=Single<SolidTransferArm>(def.BuildingComplete);
            if(arm==null || arm.pickupRange!=stock) return false;
            var ranges=new List<RangeVisualizer>();
            foreach(var go in new[]{def.BuildingComplete,def.BuildingPreview,def.BuildingUnderConstruction}) {
                var range=go==null?null:Single<RangeVisualizer>(go);
                if(range==null || range.RangeMin.x!=-stock || range.RangeMin.y!=-stock ||
                   range.RangeMax.x!=stock || range.RangeMax.y!=stock) return false;
                ranges.Add(range);
            }
            foreach(var range in ranges) {
                range.RangeMin=new Vector2I(-n,-n);
                range.RangeMax=new Vector2I(n,n);
            }
            arm.pickupRange=n;
            return true;
        }
    }
}
