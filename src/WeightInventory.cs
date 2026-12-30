using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace OxygenOptional {
    internal static partial class ItemWeights {
        enum InventoryColumn { Available, Total, Reserved }

        static void InstallInventory(Harmony h) {
            try {
                var pinned = AccessTools.DeclaredMethod(typeof(PinnedResourcesPanel), "CreateRow", new[] { typeof(Tag) });
                if (pinned != null && pinned.ReturnType == typeof(PinnedResourcesPanel.PinnedResourceRow))
                    h.Patch(pinned, postfix: new HarmonyMethod(typeof(ItemWeights), "PinnedRow"));
            } catch (Exception e) { Warn(e); }
            try {
                var row = AccessTools.Inner(typeof(AllResourcesScreen), "ResourceRow");
                if (row == null) return;
                var create = AccessTools.DeclaredConstructor(row, new[] { typeof(Tag), typeof(GameObject) });
                if (create != null) h.Patch(create, postfix: new HarmonyMethod(typeof(ItemWeights), "ResourceRow"));
            } catch (Exception e) { Warn(e); }
        }

        static void PinnedRow(Tag __0, PinnedResourcesPanel.PinnedResourceRow __result) {
            try {
                if (__result != null && Assets.IsTagCountable(__0))
                    BindInventory(__result.valueLabel, __0, InventoryColumn.Available);
            } catch (Exception e) { Warn(e); }
        }

        static void ResourceRow(Tag __0, GameObject __1) {
            try {
                if (__1 == null || !Assets.IsTagCountable(__0)) return;
                var refs = __1.GetComponent<HierarchyReferences>();
                if (refs == null) return;
                BindInventory(refs.GetReference<LocText>("AvailableLabel"), __0, InventoryColumn.Available);
                BindInventory(refs.GetReference<LocText>("TotalLabel"), __0, InventoryColumn.Total);
                BindInventory(refs.GetReference<LocText>("ReservedLabel"), __0, InventoryColumn.Reserved);
            } catch (Exception e) { Warn(e); }
        }

        static void BindInventory(LocText label, Tag tag, InventoryColumn column) {
            if (label == null || label.GetComponent<ToolTip>() != null) return;
            var tip = label.gameObject.AddComponent<ToolTip>();
            label.raycastTarget = true;
            tip.refreshWhileHovering = true;
            tip.OnToolTip = delegate {
                try {
                    GameUtil.MeasureUnit measure;
                    var screen = AllResourcesScreen.Instance;
                    if (screen == null || !screen.units.TryGetValue(tag, out measure)
                        || measure != GameUtil.MeasureUnit.quantity || ClusterManager.Instance == null) return "";
                    var active = ClusterManager.Instance.activeWorld;
                    if (active == null || active.worldInventory == null || !active.worldInventory.HasValidCount) return "";
                    var inventory = active.worldInventory;
                    float amount;
                    string suffix;
                    if (ProductionInventory.TryWeight(inventory, tag, column == InventoryColumn.Total,
                        column == InventoryColumn.Reserved, out amount, out suffix))
                        return ColumnText(column, amount) + suffix;
                    float all = inventory.GetTotalAmount(tag, false), free = inventory.GetAmount(tag, false);
                    // Equal counts need not refer to the same stacks or unit masses.
                    // Read just the hovered tag's existing inventory set on tip refresh.
                    return InventoryText(inventory, active.id, tag, all, free, column);
                } catch (Exception e) { Warn(e); return ""; }
            };
        }

        static string ColumnText(InventoryColumn column, float amount) {
            string scope = column == InventoryColumn.Total ? "总计" :
                column == InventoryColumn.Available ? "可用" : "已预留";
            return scope + " " + WeightReading.Number(amount) + " 件";
        }

        static string InventoryText(WorldInventory inventory, int world, Tag tag, float total,
                                    float available, InventoryColumn column) {
            float amount = column == InventoryColumn.Total ? total
                : column == InventoryColumn.Available ? available : total - available;
            string text = ColumnText(column, amount);
            if (!(amount > 0) || amount > total) return text;
            // GetPickupables(false) exposes the game's existing per-world, per-tag
            // HashSet. Use exactly WorldInventory.Update's world/private filters.
            var members = inventory.GetPickupables(tag, false) as HashSet<Pickupable>;
            if (members == null) return text;
            var value = new WeightReading();
            float observed = 0;
            foreach (var item in members) {
                if (item == null || !Grid.IsValidCell(item.cachedCell) || Grid.WorldIdx[item.cachedCell] != world) continue;
                if (item.KPrefabID == null) return text;
                if (item.KPrefabID.HasTag(GameTags.StoredPrivate)) continue;
                var pe = item.PrimaryElement;
                if (pe == null || !Assets.IsTagCountable(item.KPrefabID.PrefabTag)
                    || !value.Add(pe.Units, pe.Mass, pe.MassPerUnit)) return text;
                observed += item.TotalAmount;
            }
            return observed == total ? text + value.InventorySuffix(total, amount) : text;
        }
    }
}
