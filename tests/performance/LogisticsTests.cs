// Real OOCountSpecies and CountForSensor, with only the ONI/Unity boundary simulated.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using OxygenOptional;
using UnityEngine;

namespace KSerialization {
    public enum MemberSerialization { OptIn }
    public class SerializationConfigAttribute:Attribute { public SerializationConfigAttribute(MemberSerialization mode){} }
    public class SerializeAttribute:Attribute {}
}
namespace UnityEngine {
    public class GameObject {
        public static int reads;
        readonly List<object> parts=new List<object>();
        public T GetComponent<T>() where T:class {
            reads++;
            for(int i=0;i<parts.Count;i++) if(parts[i] is T) return (T)parts[i];
            return null;
        }
        public T AddOrGet<T>() where T:KMonoBehaviour,new() {
            T part=GetComponent<T>();
            if(part==null) { part=new T{go=this}; parts.Add(part); }
            return part;
        }
    }
}
public class KMonoBehaviour {
    public GameObject go;
    Action<object> copy;
    public T GetComponent<T>() where T:class { return go.GetComponent<T>(); }
    protected virtual void OnSpawn() {}
    protected virtual void OnCleanUp() {}
    protected virtual void OnForcedCleanUp() {}
    public void Spawn(){ OnSpawn(); }
    public void Dispose(bool scene){ OnForcedCleanUp(); if(!scene) OnCleanUp(); }
    public void Subscribe(int key,Action<object> callback){ copy=callback; }
    public void CopyFrom(KMonoBehaviour other){ copy(other.go); }
}
public enum GameHashes { CopySettings }
public struct Tag:IEquatable<Tag> {
    public static int hashes;
    readonly int id;
    public Tag(int id){ this.id=id; }
    public bool IsValid {get{return id!=0;}}
    public string Name {get{return id.ToString();}}
    public static bool operator ==(Tag a,Tag b){return a.id==b.id;}
    public static bool operator !=(Tag a,Tag b){return a.id!=b.id;}
    public bool Equals(Tag other){return this==other;}
    public override bool Equals(object other){return other is Tag && this==(Tag)other;}
    public override int GetHashCode(){hashes++;return id;}
}
public static class GameTags {
    public static Tag BagableCreature=new Tag(-1),SwimmingCreature=new Tag(-2),Egg=new Tag(-3);
}
public interface IStorage { bool ShouldShowInUI(); }
public class Storage:KMonoBehaviour {
    public List<Tag> storageFilters;
    public float capacityKg;
    public bool showInUI,showDescriptor,showCapacityStatusItem,showUnreachableStatus,
        allowItemRemoval,allowClearable,allowSettingOnlyFetchMarkedItems,showSideScreenTitleBar;
}
public class LogicCritterCountSensor:KMonoBehaviour {}
public class KPrefabID {
    public Tag PrefabTag;
    public bool destroyed;
    public KPrefabID(int id){PrefabTag=new Tag(id);}
    public static bool operator ==(KPrefabID a,KPrefabID b){
        return ReferenceEquals(a,b) || (ReferenceEquals(b,null) && a.destroyed);
    }
    public static bool operator !=(KPrefabID a,KPrefabID b){return !(a==b);}
    public override bool Equals(object b){return ReferenceEquals(this,b);}
    public override int GetHashCode(){return base.GetHashCode();}
}
public class TreeFilterable:KMonoBehaviour {
    public enum UISideScreenHeight { Short }
    public UISideScreenHeight uiHeight;
    public bool showUserMenu,tintOnNoFiltersSet,autoSelectStoredOnLoad,dropIncorrectOnFilterChange,
        copySettingsEnabled,filterByStorageCategoriesOnSpawn,preventAutoAddOnDiscovery;
    public string allResourceFilterLabelString,noDiscoveredTagsString;
    public Action<HashSet<Tag>> OnFilterChanged;
    public HashSet<Tag> AcceptedTags=new HashSet<Tag>();
    public Storage redirected;
    public Storage GetFilterStorage(){return redirected??GetComponent<Storage>();}
    public void UpdateFilters(HashSet<Tag> tags){
        AcceptedTags.Clear();
        AcceptedTags.UnionWith(tags);
        if(OnFilterChanged!=null) OnFilterChanged(AcceptedTags);
    }
    public void AddTagToFilter(Tag tag){
        if(AcceptedTags.Add(tag) && OnFilterChanged!=null) OnFilterChanged(AcceptedTags);
    }
}
namespace STRINGS.UI.UISIDESCREENS {
    public static class TREEFILTERABLESIDESCREEN { public const string NO_DISCOVERED_CRITTERS=""; }
}
public class DiscoveredResources {
    public static DiscoveredResources Instance=new DiscoveredResources();
    public event Action<Tag,Tag> OnDiscover;
    readonly Dictionary<Tag,HashSet<Tag>> groups=new Dictionary<Tag,HashSet<Tag>>();
    public bool TryGetDiscoveredResourcesFromTag(Tag group,out HashSet<Tag> found){
        return groups.TryGetValue(group,out found);
    }
    public void Add(Tag group,int value){
        HashSet<Tag> found;
        if(!groups.TryGetValue(group,out found)) groups[group]=found=new HashSet<Tag>();
        var tag=new Tag(value);
        if(found.Add(tag) && OnDiscover!=null) OnDiscover(group,tag);
    }
}
public static class Assets {
    public static GameObject TryGetPrefab(Tag tag){
        var go=new GameObject();
        var state=go.AddOrGet<StateMachineController>();
        if(tag==new Tag(2)) state.def=new BabyMonitor.Def{adultPrefab=new Tag(1)};
        if(tag==new Tag(3)) state.def=new IncubationMonitor.Def{spawnedCreature=new Tag(2)};
        return go;
    }
}
public class StateMachineController:KMonoBehaviour {
    public object def;
    public T GetDef<T>() where T:class {return def as T;}
}
public class BabyMonitor { public class Def { public Tag adultPrefab; } }
public class IncubationMonitor { public class Def { public Tag spawnedCreature; } }

namespace OxygenOptional {
    static partial class ColonyLogistics {
        sealed class FamilyComparer:IEqualityComparer<Tag> {
            public bool Equals(Tag a,Tag b){return Normal(a)==Normal(b);}
            public int GetHashCode(Tag tag){return Normal(tag).GetHashCode();}
            static Tag Normal(Tag tag){return tag==new Tag(2)?new Tag(1):tag;}
        }
        sealed class Sensor {
            internal LogicCritterCountSensor owner=new GameObject().AddOrGet<LogicCritterCountSensor>();
            internal TreeFilterable tree;
            internal OOCountSpecies filter;
            internal Sensor(string family=null,bool cleared=false) {
                OOCountSpecies.Configure(owner.go);
                tree=owner.GetComponent<TreeFilterable>();
                filter=owner.GetComponent<OOCountSpecies>();
                const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
                if(family!=null) typeof(OOCountSpecies).GetField("chosen",flags).SetValue(filter,new List<string>{family});
                if(cleared) typeof(OOCountSpecies).GetField("selectAll",flags).SetValue(filter,false);
                filter.Spawn();
            }
            internal void Select(params int[] ids) {
                var tags=new HashSet<Tag>();
                foreach(int id in ids) tags.Add(new Tag(id));
                tree.UpdateFilters(tags);
            }
            internal int Count(List<KPrefabID> list){return CountForSensor(list,owner);}
        }
        static void Require(bool ok,string message) {if(!ok) throw new Exception(message);}
        static void Exercise(){
            var db=DiscoveredResources.Instance;
            db.Add(GameTags.BagableCreature,4);
            var list=new List<KPrefabID>{new KPrefabID(1),new KPrefabID(2),new KPrefabID(3),new KPrefabID(4),
                new KPrefabID(1){destroyed=true},null,new KPrefabID(1001)};
            var vanilla=new Sensor();
            var old=new Sensor("1");
            var other=new Sensor(null,true);
            Require(vanilla.Count(list)==7 && other.Count(list)==0,"default vs saved empty selection");
            Require(old.tree.AcceptedTags.Count==0 && old.Count(list)==3,"undiscovered legacy family");
            db.Add(GameTags.BagableCreature,1);
            db.Add(GameTags.BagableCreature,2);
            db.Add(GameTags.Egg,3);
            Require(old.tree.AcceptedTags.Count==3 && old.Count(list)==3,"legacy family discovery");
            other.filter.CopyFrom(old.filter);
            old.Select(3);
            Require(other.Count(list)==3 && old.Count(list)==1,"copy and edit");
            list[2]=new KPrefabID(4);
            Require(other.Count(list)==2 && old.Count(list)==0,"same length replacement");
            list[2].PrefabTag=new Tag(3);
            Require(old.Count(list)==1,"in-place tag change");
            other.filter.CopyFrom(old.filter);
            old.Select();
            Require(other.Count(list)==1 && old.Count(list)==0,"precise copy, empty selection");
            other.filter.CopyFrom(vanilla.filter);
            Require(other.Count(list)==7,"restore all by copying");
            old.Select(1,2,3,4);
            Require(old.Count(list)==7,"all includes unknown modded species");
            db.Add(GameTags.SwimmingCreature,5);
            old.Select(1,2,3);
            Require(old.Count(list)==3,"precise adult, baby and egg");
            old.tree.AcceptedTags.Remove(new Tag(1));
            old.tree.AcceptedTags.Add(new Tag(5));
            Require(old.Count(list)==2,"in-place filter change with same count");
            old.tree.AcceptedTags.Remove(new Tag(2));
            Require(old.Count(list)==1,"in-place filter removal");
            old.Select(1,2,3,4);
            Require(old.Count(list)==4,"new species not selected");
            old.tree.AcceptedTags=new HashSet<Tag>(new FamilyComparer()){new Tag(1)};
            Require(old.Count(list)==2,"preserve a modded tag comparer");
            var g=new GameObject();
            g.AddOrGet<Storage>();
            OOCountSpecies.Configure(g);
            var foreign=g.AddOrGet<LogicCritterCountSensor>();
            Require(g.GetComponent<OOCountSpecies>()==null && CountForSensor(list,foreign)==7,"third-party storage");
#if CURRENT
            var redirected=new GameObject();
            OOCountSpecies.Configure(redirected);
            var picker=redirected.GetComponent<TreeFilterable>();
            picker.redirected=new Storage();
            redirected.GetComponent<OOCountSpecies>().Spawn();
            Require(picker.AcceptedTags.Count==0 && picker.OnFilterChanged==null,"picker redirected by late prefab patch");
#endif
            other.Select();
            old.filter.Dispose(false);
            other.filter.Dispose(true);
#if CURRENT
            Require(old.Count(list)==7 && other.Count(list)==7,"remove index on destruction or scene change");
#endif
            vanilla.filter.Dispose(false);
            DiscoveredResources.Instance=new DiscoveredResources();
            Console.WriteLine("PASS legacy, discovery, copy, live mutation, foreign storage, default and empty");
        }
        static void Bench(string name,Sensor[] sensors,List<KPrefabID> room,int expected,int maxHashes){
            const int loops=500;
            foreach(var sensor in sensors) Require(sensor.Count(room)==expected,name);
            int calls=loops*sensors.Length;
            Tag.hashes=GameObject.reads=0;
            long start=Stopwatch.GetTimestamp(),before=GC.GetAllocatedBytesForCurrentThread();
            int total=0;
            for(int pass=0;pass<loops;pass++) foreach(var sensor in sensors) total+=sensor.Count(room);
            long allocated=GC.GetAllocatedBytesForCurrentThread()-before;
            double ms=1000d*(Stopwatch.GetTimestamp()-start)/Stopwatch.Frequency;
            Require(total==calls*expected && allocated==0,name+" totals or allocation");
#if CURRENT
            Require(GameObject.reads==0 && Tag.hashes<=calls*maxHashes,name+" lookups");
#endif
            Console.WriteLine("{0}: {1} reads x {2} occupants, GetComponent={3}, tag hashes={4}, bytes={5}, {6:F2} ms",
                name,calls,room.Count,GameObject.reads,Tag.hashes,allocated,ms);
        }
        public static void Main(){
#if BASELINE
            Console.WriteLine("Baseline");
#else
            Console.WriteLine("Current");
#endif
            Exercise();
            var db=DiscoveredResources.Instance;
            db.Add(GameTags.BagableCreature,1);
            db.Add(GameTags.BagableCreature,2);
            db.Add(GameTags.BagableCreature,3);
            db.Add(GameTags.BagableCreature,4);
            db.Add(GameTags.BagableCreature,5);
            var sensors=new Sensor[128];
            for(int i=0;i<sensors.Length;i++) sensors[i]=new Sensor();
            var room=new List<KPrefabID>();
            for(int i=0;i<128;i++) room.Add(new KPrefabID(i<64?1:2));
            Bench("all",sensors,room,128,0);
            foreach(var sensor in sensors) sensor.Select();
            Bench("empty",sensors,room,0,0);
            foreach(var sensor in sensors) sensor.Select(1);
            Bench("single, grouped",sensors,room,64,0);
            foreach(var sensor in sensors) sensor.Select(1,3);
            Bench("multi, grouped",sensors,room,64,0);
            for(int i=0;i<room.Count;i++) room[i].PrefabTag=new Tag(1+i%2);
            Bench("multi, alternating",sensors,room,64,0);
            foreach(var sensor in sensors) sensor.Select(1);
            Bench("single, alternating",sensors,room,64,0);
            foreach(var sensor in sensors) sensor.Select(1,3,4);
            Bench("three, alternating",sensors,room,64,0);
            foreach(var sensor in sensors) sensor.Select(1,3,4,5);
            Bench("four, alternating",sensors,room,64,128);
            foreach(var sensor in sensors) sensor.filter.Dispose(true);
        }
    }
}
