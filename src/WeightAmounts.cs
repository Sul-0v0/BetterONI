using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace OxygenOptional {
    internal static partial class ItemWeights {
        static void InstallAmounts(Harmony h) {
            Hook(h, typeof(SelectedRecipeQueueScreen), "GetResultDescriptions", "RecipeAmount");
            Hook(h, typeof(SelectedRecipeQueueScreen), "GetIngredientDescription", "RecipeAmount");
            Hook(h, typeof(MaterialSelector), "ConfigureMaterialTooltips", "MaterialTip");
            // Build 766861: the two status resolvers call GetRemainingMinimum and
            // GetRemaining respectively. Check both the call and its data source.
            var callbacks = AccessTools.Inner(typeof(Database.BuildingStatusItems), "<>c");
            if (callbacks == null) return;
            Hook(h, callbacks, "<CreateStatusItems>b__353_12", "MissingAmount");
            Hook(h, callbacks, "<CreateStatusItems>b__353_23", "MissingAmount");
        }

        static float UnitMass(GameObject prefab) {
            if (prefab == null) return 0;
            var id = prefab.GetComponent<KPrefabID>();
            if (id == null || !Assets.IsTagCountable(id.PrefabTag)) return 0;
            var element = prefab.GetComponent<PrimaryElement>();
            return element != null && element.MassPerUnit > 0 && !float.IsInfinity(element.MassPerUnit)
                ? element.MassPerUnit : 0;
        }

        // A category such as BuildingGasket only has a meaningful unit mass if
        // every candidate is countable and has the same known unit mass.
        static float UnitMass(Tag tag) {
            if (!Assets.IsTagCountable(tag)) return 0;
            var exact = Assets.TryGetPrefab(tag);
            if (exact != null) return UnitMass(exact);
            float common = 0;
            foreach (var prefab in Assets.GetPrefabsWithTag(tag)) {
                float current = UnitMass(prefab);
                if (current == 0 || (common > 0 && common != current)) return 0;
                common = current;
            }
            return common;
        }

        static string FormatRecipe(Tag tag, float units, GameUtil.TimeSlice slice, string prefix) {
            string text = GameUtil.GetFormattedByTag(tag, units, slice);
            try {
                if (slice != GameUtil.TimeSlice.None || GameTags.DisplayAsCalories.Contains(tag)
                    || !GameTags.DisplayAsUnits.Contains(tag)) return text;
                float per = UnitMass(tag);
                var value = new WeightReading();
                if (value.Add(units, (double)units * per, per)) return text + value.Suffix(false, prefix);
            } catch (Exception e) { Warn(e); }
            return text;
        }

        static IEnumerable<CodeInstruction> RecipeAmount(IEnumerable<CodeInstruction> instructions, MethodBase original) {
            var code = new List<CodeInstruction>(instructions);
            var format = AccessTools.DeclaredMethod(typeof(GameUtil), "GetFormattedByTag",
                new[] {typeof(Tag), typeof(float), typeof(GameUtil.TimeSlice)});
            int at = code.FindIndex(i => i.Calls(format));
            // The ingredient description also formats available inventory. Only
            // extend RecipeElement.amount; that second number has a different scope.
            bool output = original.Name == "GetResultDescriptions";
            if (at < 2 || code[at].labels.Count > 0 || code.FindAll(i => i.Calls(format)).Count != (output ? 1 : 2)
                || !code[at-2].Calls(AccessTools.PropertyGetter(typeof(ComplexRecipe.RecipeElement), "amount"))
                || code[at-1].opcode != OpCodes.Ldc_I4_0) return Unchanged(code, original);
            code[at] = new CodeInstruction(code[at]) { operand = AccessTools.DeclaredMethod(typeof(ItemWeights), "FormatRecipe") };
            code.Insert(at, new CodeInstruction(OpCodes.Ldstr, output ? "本批" : "需"));
            return code;
        }

        static string FormatMaterial(Tag tag, Recipe.Ingredient ingredient) {
            string text = GameUtil.GetMaterialTooltips(tag);
            try {
                if (ingredient == null) return text;
                var value = new WeightReading();
                float per = UnitMass(tag);
                if (per == 0) return text;
                // Constructable passes the recipe amount to FetchList2 as kg.
                double units = (double)ingredient.amount / per;
                if (!value.Add(units, ingredient.amount, per)) return text;
                return text + "\n需 " + WeightReading.Number(units) + " 件" + value.Suffix(false);
            } catch (Exception e) { Warn(e); return text; }
        }

        static IEnumerable<CodeInstruction> MaterialTip(IEnumerable<CodeInstruction> instructions, MethodBase original) {
            var code = new List<CodeInstruction>(instructions);
            var format = AccessTools.DeclaredMethod(typeof(GameUtil), "GetMaterialTooltips", new[] {typeof(Tag)});
            var active = AccessTools.Field(typeof(MaterialSelector), "activeIngredient");
            int at = code.FindIndex(i => i.Calls(format));
            if (at < 0 || code[at].labels.Count > 0 || at != code.FindLastIndex(i => i.Calls(format)) || active == null
                || active.FieldType != typeof(Recipe.Ingredient)) return Unchanged(code, original);
            code[at] = new CodeInstruction(code[at]) { operand = AccessTools.DeclaredMethod(typeof(ItemWeights), "FormatMaterial") };
            code.InsertRange(at, new[] { new CodeInstruction(OpCodes.Ldarg_0), new CodeInstruction(OpCodes.Ldfld, active) });
            return code;
        }

        static string FormatMissing(string text, KeyValuePair<Tag,float> pair, object data) {
            try {
                float per = UnitMass(pair.Key);
                // GetRemainingMinimum subtracts FetchTotalAmount (kg), not Units.
                // For an arbitrary dictionary we cannot infer the unit unless 1:1.
                if (per == 0 || (per != 1 && !(data is FetchList2))) return text;
                var value = new WeightReading();
                if (value.Add((double)pair.Value / per, pair.Value, per)) return text + value.Suffix(false, "还缺");
            } catch (Exception e) { Warn(e); }
            return text;
        }

        static IEnumerable<CodeInstruction> MissingAmount(IEnumerable<CodeInstruction> instructions, MethodBase original) {
            var code = new List<CodeInstruction>(instructions);
            var format = AccessTools.DeclaredMethod(typeof(GameUtil), "GetUnitFormattedName",
                new[] {typeof(string), typeof(float), typeof(bool)});
            int at = code.FindIndex(i => i.Calls(format));
            var args = original.GetParameters();
            var pair = typeof(KeyValuePair<Tag,float>);
            string source = original.Name.EndsWith("_12", StringComparison.Ordinal) ? "GetRemainingMinimum" : "GetRemaining";
            var remaining = AccessTools.DeclaredMethod(typeof(IFetchList), source);
            if (original.IsStatic || args.Length != 2 || args[1].ParameterType != typeof(object)
                || at < 3 || at != code.FindLastIndex(i => i.Calls(format))
                || !code.Exists(i => i.Calls(remaining))
                || !code[at-2].Calls(AccessTools.PropertyGetter(pair, "Value"))
                || code[at-3].opcode != OpCodes.Ldloca_S) return Unchanged(code, original);
            var local = code[at-3].operand as LocalBuilder;
            if (local == null || local.LocalType != pair) return Unchanged(code, original);
            code.InsertRange(at+1, new[] {
                new CodeInstruction(OpCodes.Ldloc, local), new CodeInstruction(OpCodes.Ldarg_2),
                CodeInstruction.Call(typeof(ItemWeights), "FormatMissing")
            });
            return code;
        }
    }
}
