using System;
using System.Collections.Generic;

namespace OxygenOptional {
    // A fresh list of visible groups for each render, plus the choices made
    // by the player. Search and each category own separate instances.
    internal sealed class MenuFolds {
        readonly HashSet<string> expanded=new HashSet<string>(StringComparer.Ordinal);
        readonly List<string> bulkGroups=new List<string>();
        bool touchedData,touchedQuality;
        internal float Scroll;
        internal bool AnyBulkOpen { get; private set; }
        internal bool CanToggleAll { get { return bulkGroups.Count!=0; } }
        internal static bool Quality(string id) { return id.StartsWith("Q:",StringComparison.Ordinal); }
        internal void Begin() {
            bulkGroups.Clear();
            AnyBulkOpen=false;
        }
        internal void Register(string id,bool first,bool search,bool single) {
            bool q=Quality(id);
            bool initial=q?!touchedQuality:!touchedData;
            if(initial && (first || search)) expanded.Add(id);
            if(q) touchedQuality=true; else touchedData=true;
            // A mixed result can contain both modes. Even a stale click must
            // leave the single-open section and its current selection alone.
            if(single) return;
            bulkGroups.Add(id);
            if(expanded.Contains(id)) AnyBulkOpen=true;
        }
        internal bool IsOpen(string id) { return expanded.Contains(id); }
        internal void Toggle(string id,bool single) {
            if(expanded.Remove(id)) return;
            if(single) ForgetSection(Quality(id));
            expanded.Add(id);
        }
        void ForgetSection(bool quality) {
            expanded.RemoveWhere(id=>Quality(id)==quality);
        }
        internal void Forget(bool quality) {
            ForgetSection(quality);
            if(quality) touchedQuality=false; else touchedData=false;
        }
        internal void ToggleAll() {
            if(AnyBulkOpen) expanded.ExceptWith(bulkGroups);
            else expanded.UnionWith(bulkGroups);
        }
    }
}
