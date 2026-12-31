using System;
using System.Collections.Generic;
using KSerialization;
using UnityEngine;

namespace OxygenOptional {
    // The stock picker reads Storage.showInUI and storageFilters. The info panel
    // instead queries IStorage. Never advertise this zero-capacity source as a bin.
    public sealed class OOSensorFilterStorage : Storage,IStorage {
        bool IStorage.ShouldShowInUI() { return false; }
    }

    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class OOCountSpecies : KMonoBehaviour {
        // Old saves store adult IDs in chosen. Until edited, keep matching those
        // families even when a hatchling or egg is discovered later.
        [Serialize] List<string> chosen=new List<string>();
        [Serialize] bool selectAll=true;
        TreeFilterable tree;
        DiscoveredResources discoveries;
        Dictionary<Tag,bool> legacy;
        static readonly Tag[] groups={GameTags.BagableCreature,GameTags.SwimmingCreature,GameTags.Egg};
        // Only restricted sensors need an entry. Never cache room contents:
        // an egg can hatch or be replaced without changing the list length.
        static readonly Dictionary<LogicCritterCountSensor,OOCountSpecies> filtered=
            new Dictionary<LogicCritterCountSensor,OOCountSpecies>();
        LogicCritterCountSensor sensor;

        internal static void Configure(GameObject prefab) {
            if(prefab.GetComponent<Storage>()!=null || prefab.GetComponent<TreeFilterable>()!=null) return;
            var store=prefab.AddOrGet<OOSensorFilterStorage>();
            store.storageFilters=new List<Tag>(groups);
            store.capacityKg=0;
            store.showInUI=true;
            store.showDescriptor=store.showCapacityStatusItem=store.showUnreachableStatus=false;
            store.allowItemRemoval=store.allowClearable=store.allowSettingOnlyFetchMarkedItems=false;
            store.showSideScreenTitleBar=false;
            var picker=prefab.AddOrGet<TreeFilterable>();
            picker.uiHeight=TreeFilterable.UISideScreenHeight.Short;
            picker.showUserMenu=true;
            picker.tintOnNoFiltersSet=picker.autoSelectStoredOnLoad=picker.dropIncorrectOnFilterChange=false;
            picker.copySettingsEnabled=picker.filterByStorageCategoriesOnSpawn=false;
            picker.preventAutoAddOnDiscovery=true;
            picker.allResourceFilterLabelString="全部小动物和蛋";
            prefab.AddOrGet<OOCountSpecies>();
        }
        protected override void OnSpawn() {
            base.OnSpawn();
            tree=GetComponent<TreeFilterable>();
            // A later prefab patch may have redirected or replaced the picker.
            if(tree==null || !(tree.GetFilterStorage() is OOSensorFilterStorage)) {
                tree=null;
                return;
            }
            discoveries=DiscoveredResources.Instance;
            tree.noDiscoveredTagsString=STRINGS.UI.UISIDESCREENS.TREEFILTERABLESIDESCREEN.NO_DISCOVERED_CRITTERS;
            if(chosen!=null && chosen.Count>0) {
                selectAll=false;
                legacy=new Dictionary<Tag,bool>();
            }
            if(selectAll || legacy!=null) {
                var tags=new HashSet<Tag>();
                foreach(Tag group in groups) {
                    HashSet<Tag> known;
                    if(discoveries.TryGetDiscoveredResourcesFromTag(group,out known))
                        foreach(Tag tag in known)
                            if(selectAll || LegacyIncludes(tag)) tags.Add(tag);
                }
                tree.UpdateFilters(tags);
            }
            sensor=GetComponent<LogicCritterCountSensor>();
            IndexSelection();
            tree.OnFilterChanged+=Changed;
            discoveries.OnDiscover+=Discovered;
            Subscribe((int)GameHashes.CopySettings,Copy);
        }
        protected override void OnCleanUp() {
            Unindex();
            if(tree!=null) tree.OnFilterChanged-=Changed;
            if(discoveries!=null) discoveries.OnDiscover-=Discovered;
            base.OnCleanUp();
        }
        protected override void OnForcedCleanUp() {
            // KMonoBehaviour skips OnCleanUp during scene changes.
            Unindex();
            base.OnForcedCleanUp();
        }
        void Unindex() {
            if(ReferenceEquals(sensor,null)) return;
            filtered.Remove(sensor);
            sensor=null;
        }
        void IndexSelection() {
            if(sensor==null) return;
            if(selectAll) filtered.Remove(sensor);
            else filtered[sensor]=this;
        }
        void Changed(HashSet<Tag> tags) {
            legacy=null;
            if(chosen!=null) chosen.Clear();
            // Empty is an explicit selection of zero. All uses the original room
            // list count, including currently undiscovered and modded critters.
            selectAll=tags.Count>0;
            if(selectAll) foreach(Tag group in groups) {
                HashSet<Tag> known;
                if(discoveries.TryGetDiscoveredResourcesFromTag(group,out known) && !known.IsSubsetOf(tags)) {
                    selectAll=false;
                    break;
                }
            }
            IndexSelection();
        }
        void Discovered(Tag group,Tag tag) {
            if(Array.IndexOf(groups,group)<0 || (!selectAll && (legacy==null || !LegacyIncludes(tag)))) return;
            tree.OnFilterChanged-=Changed;
            try { tree.AddTagToFilter(tag); }
            finally { tree.OnFilterChanged+=Changed; }
        }
        void Copy(object data) {
            var source=data as GameObject;
            var other=source==null?null:source.GetComponent<OOCountSpecies>();
            if(other==null || other==this || other.tree==null) return;
            tree.UpdateFilters(other.tree.AcceptedTags);
            selectAll=other.selectAll;
            if(other.legacy!=null) {
                chosen=new List<string>(other.chosen);
                legacy=new Dictionary<Tag,bool>();
            }
            IndexSelection();
        }
        bool LegacyIncludes(Tag tag) {
            bool match;
            if(legacy.TryGetValue(tag,out match)) return match;
            var id=tag;
            var prefab=Assets.TryGetPrefab(id);
            var controller=prefab==null?null:prefab.GetComponent<StateMachineController>();
            var egg=controller==null?null:controller.GetDef<IncubationMonitor.Def>();
            if(egg!=null && egg.spawnedCreature.IsValid) {
                id=egg.spawnedCreature;
                prefab=Assets.TryGetPrefab(id);
                controller=prefab==null?null:prefab.GetComponent<StateMachineController>();
            }
            var baby=controller==null?null:controller.GetDef<BabyMonitor.Def>();
            if(baby!=null && baby.adultPrefab.IsValid) id=baby.adultPrefab;
            return legacy[tag]=chosen.Contains(id.Name);
        }
        internal static int Read(List<KPrefabID> items,LogicCritterCountSensor owner) {
            OOCountSpecies filter;
            if(items.Count==0 || filtered.Count==0 || !filtered.TryGetValue(owner,out filter)) return items.Count;
            return filter.Count(items);
        }
        internal int Count(List<KPrefabID> items) {
            if(selectAll || tree==null) return items.Count;
            int total=0;
            var tags=tree.AcceptedTags;
            if(tags.Count==0 && legacy==null) return 0;
            // A typical selection is just an adult, its baby and/or egg. Read
            // these tags anew even if another mod edited the set in place.
            if(tags.Count<=3 && legacy==null && ReferenceEquals(tags.Comparer,EqualityComparer<Tag>.Default)) {
                var it=tags.GetEnumerator();
                it.MoveNext();
                Tag a=it.Current,b=tags.Count>1 && it.MoveNext()?it.Current:a;
                Tag c=tags.Count>2 && it.MoveNext()?it.Current:a;
                for(int i=0;i<items.Count;i++) {
                    var item=items[i];
                    if(item==null) continue;
                    var tag=item.PrefabTag;
                    if(tag==a || tag==b || tag==c) total++;
                }
                return total;
            }
            for(int i=0;i<items.Count;i++) {
                var item=items[i];
                if(item!=null && (tags.Contains(item.PrefabTag) || (legacy!=null && LegacyIncludes(item.PrefabTag)))) total++;
            }
            return total;
        }
    }
}
