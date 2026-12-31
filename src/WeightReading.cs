using System;
using System.Collections.Generic;
using System.Globalization;

namespace OxygenOptional {
    // Preserve the instance mass. Multiplying a representative item's weight by the
    // group count is wrong for stacks with different MassPerUnit values.
    internal struct WeightReading {
        double count, mass;
        float first;
        bool mixed, invalid;
        int firstId;
        HashSet<int> additionalIds;
        [ThreadStatic] static Stack<HashSet<int>> spareIds;

        static bool Valid(double value) {
            return value > 0 && !double.IsInfinity(value);
        }

        internal bool Add(double units, double total, float perUnit) {
            if (invalid || !Valid(units) || !Valid(total) || !Valid(perUnit)) {
                invalid = true;
                return false;
            }
            if (count == 0) first = perUnit;
            else if (first != perUnit) mixed = true;
            count += units;
            mass += total;
            return true;
        }

        internal bool AddMember(int id, float units, float total, float perUnit) {
            if (invalid) return false;
            // Most storage rows contain one stack. Borrow a set only when a
            // second distinct instance belongs to the same group.
            if (count == 0) firstId = id;
            else {
                if (firstId == id) return true;
                if (additionalIds == null)
                    additionalIds = spareIds != null && spareIds.Count != 0 ? spareIds.Pop() : new HashSet<int>();
                if (!additionalIds.Add(id)) return true;
            }
            return Add(units, total, perUnit);
        }

        // Only the owner of a completed group may release its set. Bound both
        // group size and pool depth so a huge storage panel cannot pin its peak.
        internal void ReleaseMembers() {
            var ids = additionalIds;
            this = default(WeightReading);
            if (ids == null || ids.Count > 4096) return;
            if (spareIds == null) spareIds = new Stack<HashSet<int>>(16);
            if (spareIds.Count >= 16) return;
            ids.Clear();
            spareIds.Push(ids);
        }

        // Seven significant digits match the precision of the game's single-precision
        // values. Keep small non-zero weights readable, including sub-milligram items.
        internal static string Number(double value) {
            if (value >= 0 && value <= int.MaxValue && value == (int)value)
                return ((int)value).ToString(CultureInfo.InvariantCulture);
            if (value >= 0.0000001 && value < 10000000) {
                int places = Math.Max(0, 6 - (int)Math.Floor(Math.Log10(value)));
                return Math.Round(value, places).ToString("0.#############", CultureInfo.InvariantCulture);
            }
            return value.ToString("G7", CultureInfo.InvariantCulture);
        }

        internal string Suffix(bool hasTotal, string prefix = "共") {
            if (invalid || !Valid(count) || !Valid(mass)) return "";
            return "（" + (hasTotal ? "" : prefix + " " + Number(mass) + " 千克，")
                + (mixed ? "单重不一" : "每件 " + Number(first) + " 千克") + "）";
        }

        internal string StorageTip(string text) {
            // BuildDisplayStrings and ItemCategory.usingUnits both display mass if
            // the first item's MassPerUnit is <= 1. In that case supply the count.
            string suffix = Suffix(first <= 1);
            if (suffix.Length == 0) return text;
            string units = first <= 1 || mixed ? Number(count) + " 件" : "";
            return (string.IsNullOrEmpty(text) ? "" : text + "\n") + units + suffix;
        }

        internal string InventorySuffix(float total, float amount) {
            // Reservations are a count only. They do not tell us which of two
            // differently weighted stacks was reserved.
            if (invalid || !(amount > 0) || amount > total || !Valid(total)) return "";
            if (amount == total) return Suffix(false);
            if (mixed) return "";
            var portion = new WeightReading();
            return portion.Add(amount, (double)amount * first, first) ? portion.Suffix(false) : "";
        }
    }
}
