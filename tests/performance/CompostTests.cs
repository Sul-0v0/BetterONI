// Standalone fixtures for CompostTests.ps1. Only the Unity/ONI boundary is simulated.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using OxygenOptional;
using UnityEngine;

namespace KSerialization {
    public enum MemberSerialization { OptIn }
    public class SerializationConfigAttribute:Attribute { public SerializationConfigAttribute(MemberSerialization value){} }
    public class SerializeAttribute:Attribute {}
}
namespace UnityEngine {
    public static class Time { public static int frameCount; }
    public class WaitForSecondsRealtime { public WaitForSecondsRealtime(float seconds){} }
    public static class Debug { public static int warnings; public static void LogWarning(string text){ ++warnings; } }
    public class GameObject {
        public bool activeInHierarchy=true;
        public int world;
        readonly Dictionary<Type,object> parts=new Dictionary<Type,object>();
        public T GetComponent<T>() where T:class { object obj; return parts.TryGetValue(typeof(T),out obj)?(T)obj:null; }
        public T AddOrGet<T>() where T:KMonoBehaviour,new() {
            var part=GetComponent<T>()??new T{gameObject=this};
            parts[typeof(T)]=part;
            return part;
        }
    }
}
public class KMonoBehaviour {
    public GameObject gameObject;
    public bool isSpawned;
    readonly Dictionary<int,Action<object>> handlers=new Dictionary<int,Action<object>>();
    protected virtual void OnPrefabInit() {}
    protected virtual void OnSpawn() {}
    protected virtual void OnForcedCleanUp() {}
    public void Spawn() { OnPrefabInit(); isSpawned=true; OnSpawn(); }
    public void Destroy() { OnForcedCleanUp(); }
    public void Subscribe(int key,Action<object> action) { handlers.Add(key,action); }
    public void Send(GameHashes key,object value) { handlers[(int)key](value); }
    public T GetComponent<T>() where T:class { return gameObject.GetComponent<T>(); }
    public int GetMyWorldId() { return gameObject.world; }
    public void StartCoroutine(IEnumerator e){ Game.Instance.StartCoroutine(e); }
}
public enum GameHashes { SplitFromChunk,OnStore,RefreshUserMenu }
public enum GameTags { Stored,StoredPrivate,MarkedForMove,Compostable }
public class Tag {
    public string Name;
    public static explicit operator Tag(string id){return new Tag{Name=id};}
    public static bool operator ==(Tag a,Tag b){return a.Name==b.Name;}
    public static bool operator !=(Tag a,Tag b){return a.Name!=b.Name;}
    public override bool Equals(object other){return other is Tag && this==(Tag)other;}
    public override int GetHashCode(){return Name.GetHashCode();}
}
public class KPrefabID:KMonoBehaviour { public Tag PrefabTag; public bool pendingDestruction; }
public class Storage {}
public class Compost:KMonoBehaviour {}
public class Compostable:KMonoBehaviour { public bool isMarkedForCompost; public GameObject compostPrefab=new GameObject(); }
public class Pickupable:KMonoBehaviour {
    public Storage storage;
    public float ReservedAmount,TotalAmount=1;
    public int cachedCell=1;
    public KPrefabID KPrefabID;
    public GameTags? tag;
    public bool HasTag(GameTags test) { return test==tag; }
    public SupplyCompostItem Item { get { return GetComponent<SupplyCompostItem>(); } }
}
public static class Grid {
    public static bool IsValidCell(int id){return id>=0;}
    public static bool IsVisible(int id){return id>0;}
}
public class ClusterManager {
    public static ClusterManager Instance=new ClusterManager();
    public World[] worlds={new World(),new World()};
    public World GetWorld(int id){return worlds[id];}
}
public class World {
    public World worldInventory {get { return this; }}
    public readonly Dictionary<string,HashSet<Pickupable>> inventory=new Dictionary<string,HashSet<Pickupable>>();
    public int scans;
    public ICollection<Pickupable> GetPickupables(Tag tag,bool related) {
        if(related) throw new Exception("Cross-world inventory read");
        ++scans;
        HashSet<Pickupable> set;
        return inventory.TryGetValue(tag.Name,out set)?set:null;
    }
}
public static class EntitySplitter {
    public static int count;
    public static Action<Pickupable> onSplit;
    public static Pickupable Split(Pickupable p,float amount,GameObject prefab) {
        ++count;
        p.TotalAmount-=amount;
        var world=ClusterManager.Instance.GetWorld(p.GetMyWorldId());
        world.inventory[p.KPrefabID.PrefabTag.Name].Remove(p);
        if(onSplit!=null) onSplit(p);
        return p;
    }
}
public class Game {
    public static Game Instance=new Game();
    public Game userMenu {get { return this; }}
    public void Refresh(GameObject go){}
    public int starts;
    readonly List<IEnumerator> workers=new List<IEnumerator>();
    public void StartCoroutine(IEnumerator e){ ++starts; if(e.MoveNext())workers.Add(e); }
    public void Tick(){
        ++Time.frameCount;
        int before=EntitySplitter.count, scans=Tests.Scans();
        foreach(var worker in workers.ToArray()) if(!worker.MoveNext()) workers.Remove(worker);
        Tests.Assert(EntitySplitter.count-before<=16 && Tests.Scans()-scans<=4,"game-wide budget");
    }
    public void Finish(){
        for(int i=0;i<2000 && workers.Count>0;++i) Tick();
        Tests.Assert(workers.Count==0,"worker stopped");
    }
}

static class Tests {
    public static void Assert(bool ok,string message){if(!ok)throw new Exception(message);}
    static World World(int id){return ClusterManager.Instance.GetWorld(id);}
    public static int Scans(){return World(0).scans+World(1).scans;}
    static Game Runner {get{return Game.Instance;}}
    static SupplyCompost Pile(int world,params string[] saved){
        var pile=new GameObject{world=world}.AddOrGet<SupplyCompost>();
        typeof(SupplyCompost).GetField("chosen",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(pile,new List<string>(saved));
        pile.Spawn();
        return pile;
    }
    static Pickupable New(int world=0,string id="seed",bool stored=false){
        var go=new GameObject{world=world};
        var p=go.AddOrGet<Pickupable>();
        p.KPrefabID=go.AddOrGet<KPrefabID>();
        p.KPrefabID.PrefabTag=(Tag)id;
        if(stored) p.storage=new Storage();
        go.AddOrGet<Compostable>();
        p.Spawn();
        HashSet<Pickupable> set;
        if(!World(world).inventory.TryGetValue(id,out set)) World(world).inventory[id]=set=new HashSet<Pickupable>();
        set.Add(p);
        go.AddOrGet<SupplyCompostItem>().Spawn();
        return p;
    }
    static void Load(){
        for(int i=0;i<2048;i++) New(i%2);
        var unselected=New(0,"nut");
        Assert(Runner.starts==0,"idle before selection");
        var piles=new List<SupplyCompost>();
        for(int i=0;i<60;i++) piles.Add(Pile(i%2,"seed","missing"));
        Runner.Tick();
        Assert(EntitySplitter.count==0,"load delay");
        Runner.Finish();
        Assert(EntitySplitter.count==2048 && unselected.TotalAmount==1,"correct load selection");
        Assert(Scans()==4 && Runner.starts==1,"coalesced scans and worker");
        Console.WriteLine("Load fixture: 60 piles, 2 worlds, 2048 items, {0} inventory reads, {1} worker, {2} frames",Scans(),Runner.starts,Time.frameCount);
        for(int i=0;i<piles.Count-1;i++) piles[i].Destroy();
        var first=New(0); var second=New(1);
        Runner.Tick();
        Assert(first.TotalAmount==1 && second.TotalAmount==0,"last owner by world");
        piles[piles.Count-1].Destroy();
    }
    static void Filters(){
        var pile=Pile(0);
        var reserve=New(); reserve.ReservedAmount=1;
        var hidden=New(); hidden.cachedCell=0;
        var marked=New(); marked.tag=GameTags.MarkedForMove;
        var stored=New(); stored.storage=new Storage();
        var priv=New(); priv.tag=GameTags.StoredPrivate;
        var doomed=New(); doomed.KPrefabID.pendingDestruction=true;
        var good=New();
        pile.Apply(new List<string>{"seed"});
        var pending=New();
        pending.storage=new Storage();
        pending.Item.Send(GameHashes.OnStore,pending.storage);
        var gone=New(); gone.KPrefabID.pendingDestruction=true;
        var reservedLate=New(); reservedLate.ReservedAmount=1;
        var moved=New(); moved.gameObject.world=1;
        Runner.Tick();
        Assert(good.TotalAmount==0 && reserve.TotalAmount==1 && hidden.TotalAmount==1 && marked.TotalAmount==1 &&
            stored.TotalAmount==1 && priv.TotalAmount==1 && doomed.TotalAmount==1 && pending.TotalAmount==1 &&
            gone.TotalAmount==1 && reservedLate.TotalAmount==1 && moved.TotalAmount==1,"revalidate before marking");
        int starts=Runner.starts;
        var storedSpawn=New(0,"seed",true);
        pending.Item.Send(GameHashes.OnStore,pending.storage);
        Assert(starts==Runner.starts && storedSpawn.TotalAmount==1,"no work on storage entry or stored spawn");
        for(int i=0;i<100;i++) pending.Item.Send(GameHashes.OnStore,null);
        pending.storage=null;
        Runner.Tick();
        Assert(Runner.starts==starts+1 && pending.TotalAmount==0,"coalesced release before storage callback");
        reserve.ReservedAmount=0;
        pile.Apply(new List<string>{"seed"});
        Runner.Finish();
        Assert(reserve.TotalAmount==1,"no repeat scan for unchanged choices");
        var other=Pile(0);
        other.Apply(new List<string>{"seed"});
        Runner.Finish();
        Assert(reserve.TotalAmount==0,"explicit retry after reservation");
        other.Destroy();
        var undo=New(); var source=New(); source.tag=GameTags.Compostable;
        undo.Item.Send(GameHashes.SplitFromChunk,source);
        var child=New(); child.Item.Send(GameHashes.SplitFromChunk,undo);
        Runner.Finish();
        Assert(undo.TotalAmount==1 && child.TotalAmount==1,"manual undo inherited after enqueue");
        var canceled=New();
        pile.Apply(new List<string>());
        Runner.Finish();
        Assert(canceled.TotalAmount==1,"cancel pending before marking");
        pile.Destroy();
    }
    static void Mutations(){
        ClusterManager.Instance=new ClusterManager();
        var pile=Pile(0);
        for(int i=0;i<500;i++) New();
        int before=EntitySplitter.count;
        pile.Apply(new List<string>{"seed"});
        Pickupable nested=null;
        EntitySplitter.onSplit=delegate {
            if(nested==null) nested=New();
        };
        Runner.Tick();
        EntitySplitter.onSplit=null;
        Assert(nested!=null && nested.TotalAmount==1,"drop created during split deferred");
        Runner.Tick();
        Assert(nested.TotalAmount==0,"new drop served during backlog");
        pile.Apply(new List<string>{"nut"});
        Runner.Finish();
        Assert(EntitySplitter.count-before==32,"canceled snapshot stopped");
        var stale=New(0,"nut");
        var old=Runner;
        Game.Instance=new Game();
        ClusterManager.Instance=new ClusterManager();
        var untouched=New(0,"nut");
        var next=Pile(0,"seed");
        var fresh=New();
        pile.Destroy();
        old.Finish();
        Runner.Finish();
        Assert(untouched.TotalAmount==1 && stale.TotalAmount==1 && fresh.TotalAmount==0,"reload isolation");
        next.Destroy();
        var late=Pile(-1,"nut");
        Runner.Tick();Runner.Tick();Runner.Tick();
        late.gameObject.world=0;
        Runner.Finish();
        Assert(untouched.TotalAmount==0,"late world assignment");
        late.Destroy();
        var lost=Pile(-1,"seed");
        Runner.Tick();
        lost.Destroy();
        lost.gameObject.world=0;
        var spared=New();
        Runner.Finish();
        Assert(spared.TotalAmount==1,"destroyed pile waiting for assignment");
    }
    static void Backlog(){
        ClusterManager.Instance=new ClusterManager();
        for(int i=0;i<4096;i++) New().ReservedAmount=1;
        var pile=Pile(0,"seed");
        Runner.Finish();
        var queue=typeof(SupplyCompost).GetField("queue",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(pile);
        var snapshot=(List<Pickupable>)queue.GetType().GetField("snapshot",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(queue);
        Assert(snapshot.Count==0 && snapshot.Capacity==0,"release large inventory buffer");
        for(int i=0;i<2048;i++) New();
        var reserve=New(); var stored=New(); var manual=New(); var released=New();
        var source=New(); source.tag=GameTags.Compostable;
        Runner.Tick();
        reserve.ReservedAmount=1;
        stored.storage=new Storage();
        stored.Item.Send(GameHashes.OnStore,stored.storage);
        manual.Item.Send(GameHashes.SplitFromChunk,source);
        released.storage=new Storage();
        released.Item.Send(GameHashes.OnStore,released.storage);
        for(int i=0;i<125;i++) Runner.Tick();
        released.Item.Send(GameHashes.OnStore,null);
        released.storage=null;
        Runner.Finish();
        Assert(reserve.TotalAmount==1 && stored.TotalAmount==1 && manual.TotalAmount==1 && released.TotalAmount==0,
            "changes near the end of a large drop backlog");
        New();
        var again=New();
        EntitySplitter.onSplit=delegate {again.Item.Send(GameHashes.OnStore,null);};
        Runner.Tick();
        Assert(again.TotalAmount==1,"late release postponed until next frame");
        EntitySplitter.onSplit=null;
        Runner.Finish();
        Assert(again.TotalAmount==0,"late release not lost");
        var tail=New();
        pile.Destroy();
        Runner.Finish();
        Assert(tail.TotalAmount==1,"last owner destruction cancels pending work");
    }
    static void Faults(){
        ClusterManager.Instance=new ClusterManager();
        var pile=Pile(0,"seed");
        Runner.Finish();
        for(int i=0;i<40;i++) New();
        var ok=New();
        EntitySplitter.onSplit=delegate(Pickupable p){if(p!=ok) throw new Exception("broken add-on");};
        Runner.Finish();
        EntitySplitter.onSplit=null;
        Assert(ok.TotalAmount==0 && Debug.warnings==1,"bounded faults, one warning, remaining items still processed");
        pile.Destroy();
    }
    public static void Main(){
        Load(); Filters(); Mutations(); Backlog();
        Assert(Debug.warnings==0,"no worker errors");
        Faults();
        Console.WriteLine("PASS compost queue: load, live inventory mutation, manual undo, filters, cancellation, multiple worlds and reload.");
    }
}
