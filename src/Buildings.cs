using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace OxygenOptional
{
    internal static class Buildings
    {
        // Cache immutable startup values. In particular, the wire query runs in the
        // power simulation and must never read options, look up a type, or allocate.
        private static float wheelWatts, exhaust, batteryJoules, lossPerSecond, tankKg;
        private static bool dreamWarning;
        // Set only after the selected gas and both state-machine checks were installed.
        internal static Tag? DreamGas { get; set; }
        internal static bool DreamGasFree { get; set; }

        private struct Rating
        {
            public float Stock, Watts;
        }
        private static Rating[] wireRatings;

        // These lookups run only while creating building prefabs. Use the original
        // config type for dispatch, never the translated display name.
        private static readonly Dictionary<string, Action<BuildingDef>> generators =
            new Dictionary<string, Action<BuildingDef>>(StringComparer.Ordinal);
        private static readonly Dictionary<string, Action<Battery>> batteries =
            new Dictionary<string, Action<Battery>>(StringComparer.Ordinal);

        internal static void Install(Harmony harmony, Settings s)
        {
            wheelWatts = s.Wheel;
            exhaust = 64f - s.Cooling;
            batteryJoules = s.Battery * 1000f;
            lossPerSecond = s.Loss / 600f;
            tankKg = s.Tank;

            if (s.Wheel > 400)
                Attach(harmony, "ManualGeneratorConfig", "CreateBuildingDef", "Wheel", typeof(BuildingDef));
            if (s.Cooling > 80)
                Attach(harmony, "MassiveHeatSinkConfig", "CreateBuildingDef", "Cooling", typeof(BuildingDef));
            if (s.Battery > 100 || (s.Loss >= 0 && s.Loss != 400))
                Attach(harmony, "BatteryModuleConfig", "DoPostConfigureComplete", "Rocket", typeof(void), typeof(GameObject));
            if (s.Tank > 5000)
                Attach(harmony, "LiquidReservoirConfig", "ConfigureBuildingTemplate", "Tank", typeof(void), typeof(GameObject), typeof(Tag));
            if (s.Dream == 1)
                Attach(harmony, "MegaBrainTank+StatesInstance", "CleanTank", "Dream", typeof(void), typeof(bool));

            InstallWires(harmony, s);
            generators.Clear();
            batteries.Clear();
            foreach (string key in new[] { "CoalGeneratorW", "WoodBurnerW", "HydrogenGeneratorW", "GasGeneratorW", "PetroleumGeneratorW" })
                InstallGenerator(harmony, s, key);
            foreach (string prefix in new[] { "SmallBattery", "JumboBattery", "SmartBattery" })
                InstallBattery(harmony, s, prefix);
        }

        private static void Attach(Harmony harmony, string type, string method, string hook, Type result, params Type[] args)
        {
            try
            {
                Type owner = typeof(BuildingDef).Assembly.GetType(type, true);
                MethodInfo original = AccessTools.DeclaredMethod(owner, method, args);
                if (original == null || original.ReturnType != result || original.IsStatic != (type == "Wire"))
                    throw new MissingMethodException(type, method);
                var patch = new HarmonyMethod(typeof(Buildings), hook) { priority = Priority.Last };
                harmony.Patch(original, postfix: patch);
            }
            catch (Exception e) { Skip(type + "." + method, e.Message); }
        }

        private static void Skip(string feature, string reason = "unexpected or modified game data")
        {
            Debug.LogWarning("[OxygenOptional] Skipped " + feature + " (" + reason + ").");
        }

        private static void Wheel(BuildingDef __result)
        {
            try { TuneGenerator(__result, "ManualGenerator", 400f, wheelWatts); }
            catch (Exception e) { Skip("ManualGenerator", e.Message); }
        }

        private static void TuneGenerator(BuildingDef def, string id, float stock, float watts)
        {
            if (def == null || def.PrefabID != id || def.GeneratorWattageRating != stock || def.GeneratorBaseCapacity != stock)
            {
                Skip(id);
                return;
            }
            // Preserve the one-second base buffer and the game's own material
            // multiplier. Fuel, exhaust, automation and tune-up remain vanilla.
            def.GeneratorWattageRating = watts;
            def.GeneratorBaseCapacity = watts;
        }

        private static void InstallGenerator(Harmony harmony, Settings s, string key)
        {
            try
            {
                Option option = Option.ByKey(key);
                int watts = s.Get(option);
                if (watts <= option.Stock) return;
                string config = option.BuildingId + "Config";
                generators.Add(config, def => TuneGenerator(def, option.BuildingId, option.Stock, watts));
                Attach(harmony, config, "CreateBuildingDef", "FuelGenerator", typeof(BuildingDef));
            }
            catch (Exception e) { Skip(key, e.Message); }
        }

        private static void FuelGenerator(MethodBase __originalMethod, BuildingDef __result)
        {
            try { generators[__originalMethod.DeclaringType.Name](__result); }
            catch (Exception e) { Skip("FuelGenerator", e.Message); }
        }

        private static void InstallBattery(Harmony harmony, Settings s, string prefix)
        {
            try
            {
                Option cap = Option.ByKey(prefix + "KJ"), loss = Option.ByKey(prefix + "LossJPerCycle");
                int kj = s.Get(cap), perCycle = s.Get(loss);
                bool changeCap = kj > cap.Stock, changeLoss = perCycle >= 0 && perCycle != loss.Stock;
                if (!changeCap && !changeLoss) return;
                string config = cap.BuildingId + "Config";
                batteries.Add(config, battery =>
                {
                    if (battery == null) { Skip(cap.BuildingId); return; }
                    if (changeCap)
                    {
                        if (battery.capacity == cap.Stock * 1000f) battery.capacity = kj * 1000f;
                        else Skip(cap.Key);
                    }
                    if (changeLoss)
                    {
                        if (battery.joulesLostPerSecond == loss.Stock / 600f) battery.joulesLostPerSecond = perCycle / 600f;
                        else Skip(loss.Key);
                    }
                });
                Attach(harmony, config, "DoPostConfigureComplete", "BaseBattery", typeof(void), typeof(GameObject));
            }
            catch (Exception e) { Skip(prefix, e.Message); }
        }

        private static void BaseBattery(MethodBase __originalMethod, GameObject __0)
        {
            try { batteries[__originalMethod.DeclaringType.Name](__0 == null ? null : __0.GetComponent<Battery>()); }
            catch (Exception e) { Skip("BaseBattery", e.Message); }
        }

        private static void Cooling(BuildingDef __result)
        {
            try
            {
                // Vanilla cooling comprises 64 kDTU/s in the building and 16 in its
                // footprint. Preserve the self-cooling and the 100 K shutdown logic.
                if (__result == null || __result.ExhaustKilowattsWhenActive != -16f || __result.SelfHeatKilowattsWhenActive != -64f)
                    Skip("MassiveHeatSink");
                else
                    __result.ExhaustKilowattsWhenActive = exhaust;
            }
            catch (Exception e) { Skip("MassiveHeatSink", e.Message); }
        }

        private static void Rocket(GameObject __0)
        {
            try
            {
                var module = __0 == null ? null : __0.GetComponent<ModuleBattery>();
                if (module == null) { Skip("BatteryModule"); return; }
                if (batteryJoules > 100000f)
                {
                    if (module.capacity == 100000f) module.capacity = batteryJoules;
                    else Skip("BatteryModule.capacity");
                }
                if (lossPerSecond >= 0f && lossPerSecond != 400f / 600f)
                {
                    if (module.joulesLostPerSecond == 400f / 600f) module.joulesLostPerSecond = lossPerSecond;
                    else Skip("BatteryModule.loss");
                }
            }
            catch (Exception e) { Skip("BatteryModule", e.Message); }
        }

        private static void Tank(GameObject __0)
        {
            try
            {
                var storage = __0 == null ? null : __0.GetComponent<Storage>();
                var port = __0 == null ? null : __0.GetComponent<ConduitConsumer>();
                if (storage == null || port == null || port.conduitType != ConduitType.Liquid
                    || storage.capacityKg != 5000f || port.capacityKG != 5000f)
                {
                    Skip("LiquidReservoir");
                    return;
                }
                storage.capacityKg = tankKg;
                port.capacityKG = tankKg;
            }
            catch (Exception e) { Skip("LiquidReservoir", e.Message); }
        }

        private static void InstallWires(Harmony harmony, Settings s)
        {
            // Resolve by enum name on the running build, so an added or reordered
            // tier cannot make another wire inherit a custom rating.
            wireRatings = new Rating[0];
            foreach (string key in new[] { "BasicWireKW", "ConductiveWireKW", "InsulatedWireKW", "HeavyWireKW", "WireKW" })
            {
                try
                {
                    Option option = Option.ByKey(key);
                    int kw = s.Get(option);
                    if (kw <= option.Stock) continue;
                    int stock = option.Stock * 1000;
                    var tier = (Wire.WattageRating)Enum.Parse(typeof(Wire.WattageRating), "Max" + stock);
                    int index = (int)tier;
                    if (index < 0 || index >= (int)Wire.WattageRating.NumRatings)
                        throw new InvalidOperationException("Unknown wire tier");
                    if (index >= wireRatings.Length) Array.Resize(ref wireRatings, index + 1);
                    wireRatings[index] = new Rating { Stock = stock, Watts = kw * 1000f };
                }
                catch (Exception e) { Skip(key, e.Message); }
            }
            if (wireRatings.Length != 0)
                Attach(harmony, "Wire", "GetMaxWattageAsFloat", "WireRating", typeof(float), typeof(Wire.WattageRating));
        }

        private static void WireRating(Wire.WattageRating __0, ref float __result)
        {
            int index = (int)__0;
            if ((uint)index >= (uint)wireRatings.Length) return;
            Rating value = wireRatings[index];
            if (value.Watts > 0 && __result == value.Stock) __result = value.Watts;
        }

        private static void Dream(MegaBrainTank.StatesInstance __instance, bool __0)
        {
            if (!__0 || __instance == null) return;
            try
            {
                // CleanTank(true) enables every input. Leave the journal rate intact
                // for hunger checks, but disable its conversion after each start.
                var converter = __instance.ElementConverter;
                var inputs = converter == null ? null : converter.consumedElements;
                if (inputs != null && inputs.Length == (DreamGasFree ? 1 : 2))
                {
                    int index = DreamGasFree || inputs[0].Tag == DreamJournalConfig.ID ? 0 : 1;
                    var journal = inputs[index];
                    bool validGas = DreamGasFree;
                    if (!DreamGasFree)
                    {
                        var gas = inputs[1 - index];
                        validGas = gas.Tag == (DreamGas ?? GameTagExtensions.CreateTag(SimHashes.Oxygen))
                            && gas.IsActive && gas.MassConsumptionRate > 0f;
                    }
                    if (validGas && journal.Tag == DreamJournalConfig.ID && journal.MassConsumptionRate == 1f / 60f)
                    {
                        if (journal.IsActive)
                            converter.SetConsumedElementActive(DreamJournalConfig.ID, false);
                        return;
                    }
                }
                if (!dreamWarning) Skip("MegaBrainTank");
            }
            catch (Exception e) { if (!dreamWarning) Skip("MegaBrainTank", e.Message); }
            dreamWarning = true;
        }
    }
}
