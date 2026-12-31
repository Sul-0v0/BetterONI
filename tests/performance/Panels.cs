using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using Tag=System.Int32;

namespace PanelFixtures {
    // INSERT Models

    public sealed class Panels {
        static void Require(bool ok,string reason) {
            if(!ok) throw new InvalidOperationException(reason);
        }
        static class Localization {
            internal static string Code="zh_klei";
            internal static string GetCurrentLanguageCode() { return Code; }
        }
        static class STRINGS {
            internal static class UI {
                internal static int Calls;
                internal static string StripLinkFormatting(string raw) {
                    Calls++;
                    if(raw=="throw") throw new FormatException();
                    return raw.Replace("<link>","").Replace("</link>","");
                }
            }
        }
        static class FuzzySearch { internal struct Match { internal int score; internal string token; } }
        static class SearchUtil {
            internal class BuildingDefCache { internal NameDescSearchTermsCache nameDescSearchTerms=new(); }
            internal class NameDescSearchTermsCache {
                internal NameDescSearchTermsCache nameDesc => this;
                internal NameDescSearchTermsCache name => this;
                internal string text="<link>人力发电机</link>";
                internal IReadOnlyList<string> searchTerms=new[]{"EXISTING"};
                internal int Score;
                public FuzzySearch.Match SearchTermsScore { get; private set; }
            }
        }
        static readonly System.Reflection.MethodInfo assign=typeof(SearchUtil.NameDescSearchTermsCache)
            .GetProperty("SearchTermsScore").GetSetMethod(true);
        class CountedTerms : List<string>,IReadOnlyList<string> {
            internal int Reads;
            string IReadOnlyList<string>.this[int i] { get { Reads++; return this[i]; } }
        }
        static Dictionary<string,string> english;
        static Dictionary<string,string> ReadNames() => new() {{"ManualGenerator","Exercise Wheel"}};
        // INSERT Search
        public static string CheckSearch() {
            var defs=new Dictionary<string,SearchUtil.BuildingDefCache> {{"ManualGenerator",new()}};
            var c=defs.Values.First().nameDescSearchTerms;
            Localization.Code="en";
            Extend(defs);
            Require(STRINGS.UI.Calls==0,"language guard");
            Localization.Code="zh_klei";
            Extend(defs);
            var terms=c.searchTerms;
            for(int i=0;i<500;i++) Extend(defs);
            Require(terms==c.searchTerms && terms[0]=="EXISTING" && STRINGS.UI.Calls==1,"rebuilding same index");
            Require(terms.Distinct().Count()==terms.Count,"duplicate terms");
            var reordered=new CountedTerms();
            reordered.AddRange(terms.Reverse());
            c.searchTerms=reordered;
            Extend(defs);
            reordered.Reads=0;
            Extend(defs);
            Require(c.searchTerms==reordered && reordered.Reads==terms.Count-1,"one check per stable mod token");
            foreach(string q in new[]{"rlfdj","renlifadianji","renlfdj","manual generator","跑轮","exercise wheel"}) {
                Score(c,q);
                Require(c.SearchTermsScore.score==82 && c.SearchTermsScore.token==q,"search "+q);
            }
            c.Score=79;
            Score(c,"rlfdj");
            Require(c.SearchTermsScore.token=="exercise wheel","native match overridden");
            c.Score=0;
            c.searchTerms=new[]{"CUSTOM"};
            Extend(defs);
            var edited=(List<string>)c.searchTerms;
            edited[edited.IndexOf("RLFDJ")]="REPLACED";
            Extend(defs);
            Require(c.searchTerms.Contains("RLFDJ") && c.searchTerms.Contains("REPLACED") &&
                c.searchTerms[0]=="CUSTOM" && STRINGS.UI.Calls==1,"third-party terms");
            c.text="液泵";
            c.searchTerms=null;
            Extend(defs);
            Score(c,"yebeng");
            Require(STRINGS.UI.Calls==2 && c.SearchTermsScore.token=="yebeng","renamed building");
            defs.Add("Broken",new());
            var broken=defs["Broken"].nameDescSearchTerms;
            broken.text="throw";
            try { Extend(defs); } catch(FormatException) {}
            Score(broken,"rlfdj");
            Require(!Index.TryGetValue(broken,out _),"failed build published an entry");
            var empty=new SearchUtil.BuildingDefCache();
            empty.nameDescSearchTerms.text="";
            empty.nameDescSearchTerms.searchTerms=null;
            Extend(new Dictionary<string,SearchUtil.BuildingDefCache>{{"_",empty}});
            Require(empty.nameDescSearchTerms.searchTerms.Count==0,"empty list required by native scorer");
            return "PASS search, 500 unchanged openings, language, aliases, external edits, rename and failed build";
        }

        struct Vector2 { internal float x; internal float sqrMagnitude=>x*x; }
        enum KeyCode { LeftArrow,Home }
        static class Input {
            internal static bool Drag;
            internal static Vector2 mouseScrollDelta;
            internal static bool GetMouseButton(int button)=>Drag;
            internal static bool GetMouseButtonUp(int button)=>false;
            internal static bool GetKey(KeyCode code)=>false;
        }
        static class Mathf { internal static float Clamp01(float value)=>Math.Clamp(value,0f,1f); }
        class RectTransform {
            internal RectTransform rect=>this;
            internal float xMin=>0;
            internal float width=100;
            internal Vector2 center;
            internal ScrollRect parent;
            internal Vector2 TransformPoint(Vector2 v)=>v;
            internal Vector2 InverseTransformPoint(Vector2 v)=>v;
        }
        class GameObject { internal bool activeInHierarchy=true; internal RectTransform transform=new(); }
        class ScrollRect {
            internal RectTransform content=new(){width=1100},viewport=new();
            internal RectTransform transform=>viewport;
            internal float horizontalNormalizedPosition=.5f;
            internal T GetComponent<T>() where T:class=>this as T;
        }
        class TableRow {
            internal enum RowType {Header}
            internal RowType rowType=>RowType.Header;
            internal GameObject pane=new();
            internal GameObject GetScroller(string name)=>pane;
        }
        class TableColumn { internal Dictionary<TableRow,GameObject> widgets_by_row=new(); }
        class ConsumableInfoTableColumn : TableColumn {}
        class TableScreen {
            internal List<TableRow> rows=new(){new()};
            internal ScrollRect bar=new();
            internal bool isActiveAndEnabled=true;
            internal bool IsScreenActive()=>isActiveAndEnabled;
            internal int Starts,Syncs;
            internal IEnumerator worker;
            internal void StartCoroutine(IEnumerator iter) { Starts++; worker=iter; iter.MoveNext(); }
            internal void PositionScrollers() { Syncs++; }
            internal void SetScrollersDirty(float target) {
                if(Math.Abs(target-bar.horizontalNormalizedPosition)<.001f) return;
                bar.horizontalNormalizedPosition=target;
                PositionScrollers();
            }
        }
        class ConsumablesTableScreen : TableScreen {}
        // INSERT Food
        public static string CheckScroll() {
            var s=new ConsumablesTableScreen();
            var header=s.rows[0];
            header.pane.transform.parent=s.bar;
            var columns=new Dictionary<string,TableColumn>();
            foreach(var x in new[]{45,-20,10}) {
                var col=new ConsumableInfoTableColumn();
                col.widgets_by_row[header]=new GameObject{transform=new RectTransform{center=new Vector2{x=x}}};
                columns[x.ToString()]=col;
            }
            BeforeFoodRefresh(s,columns,out var pos);
            Require(pos.First=="10" && pos.Previous=="-20" && pos.Next=="45","food order");
            for(int i=0;i<100;i++) AfterFoodRefresh(s,pos);
            for(int i=0;i<4;i++) Require(s.worker.MoveNext()==(i<3),"four layout passes");
            Require(s.Starts==1 && s.Syncs==2,"stable refresh coalescing");
            AfterFoodRefresh(s,pos);
            columns["10"].widgets_by_row[header].activeInHierarchy=false;
            s.worker.MoveNext();
            Require(s.Syncs==3 && Math.Abs(s.bar.horizontalNormalizedPosition-.535f)<.00001f,"next food and native sync");
            BeforeFoodRefresh(s,columns,out var latest);
            AfterFoodRefresh(s,latest);
            s.worker.MoveNext();
            Require(s.Starts==2 && s.Syncs==4 && s.bar.horizontalNormalizedPosition==.535f,"latest request");
            Require(!AcceptFoodScroll(s,new Vector2()),"rejected divider event");
            s.worker.MoveNext();
            Require(s.Syncs==5,"late divider sync");
            Input.Drag=true;
            Require(AcceptFoodScroll(s,new Vector2()) && !s.worker.MoveNext() && s.Syncs==5,"drag takes priority");
            Input.Drag=false;
            AfterFoodRefresh(s,latest);
            FoodVisibility(s,false);
            AfterFoodRefresh(s,latest);
            Require(s.Starts==4,"reopen after native StopAllCoroutines");
            Input.mouseScrollDelta=new Vector2{x=1};
            Require(!s.worker.MoveNext() && s.Syncs==5,"wheel takes priority");
            Input.mouseScrollDelta=default;
            columns["45"].widgets_by_row[header].activeInHierarchy=false;
            AfterFoodRefresh(s,pos);
            s.worker.MoveNext();
            Require(Math.Abs(s.bar.horizontalNormalizedPosition-.505f)<.00001f,"previous food");
            columns["-20"].widgets_by_row[header].transform.center=new Vector2{x=10.75f};
            s.worker.MoveNext();
            Require(s.Syncs==7 && Math.Abs(s.bar.horizontalNormalizedPosition-.505f)<.00001f,"native scroll dead zone");
            columns["-20"].widgets_by_row[header].transform.center=new Vector2{x=10};
            s.bar.content.width+=1;
            s.worker.MoveNext();
            Require(s.Syncs==8,"layout range change");
            return "PASS diet, 100 refreshes share 1 worker, 2 stable full syncs, neighbours, divider, drag, wheel and reopen";
        }

        class MetalFilter {
            internal HashSet<Tag> tags=new(){1,2,3};
            internal HashSet<Tag> GetTags()=>tags;
        }
        class Ingredient { internal float amount=5; internal Ingredient[] ingredients=>new[]{this}; }
        class Storage {
            internal Dictionary<int,float> delivered=new();
            internal float GetAmountAvailable(Tag tag,Tag[] forbidden)=>delivered.GetValueOrDefault(tag);
        }
        readonly WorldInventory world=new();
        WorldInventory GetMyWorld()=>world;
        readonly Ingredient[] row={new()};
        MetalFilter filter=new();
        readonly Storage inStorage=new();
        readonly Tag[] ForbiddenTags={9};
        Panels station=>this;
        Tag inputMaterial=>3;
        // INSERT Station
        public static string CheckStock() {
            var view=new Panels();
            var w=view.world;
            var tags=view.filter.tags.ToArray();
            foreach(int tag in tags) w.stock[tag]=3;
            view.inStorage.delivered[tags[0]]=2;
            view.Stock(out bool enough,false);
            Require(enough && w.Calls==1,"first metal short circuit including delivery");
            w.stock[tags[1]]=4;
            Require(view.Stock(out enough,true)==12 && enough && w.Calls==4,"same-frame change and full total");
            view.inStorage.delivered.Clear();
            Require(view.Stock(out enough,true)==10 && !enough,"unlike metals combined");
            view.filter.tags.Clear();
            Require(view.Stock(out enough,true)==0 && !enough,"empty filter");
            view.filter=null;
            Require(view.Stock(out enough,true)==w.stock[3],"single ingredient");
            return "PASS station, first sufficient metal, detailed total, same-frame availability, distinct metals, empty and null filters";
        }

        class WorldInventory {
            internal int Calls,Scans;
            internal int id=0;
            internal WorldInventory WorldContainer=>this;
            internal WorldInventory worldInventory=>this;
            internal Dictionary<int,float> stock=new();
            internal float GetAmount(Tag tag,bool related) { Calls++; return stock[tag]; }
            internal ICollection<Pickupable> items=new HashSet<Pickupable>();
            internal ICollection<Pickupable> GetPickupables(Tag tag,bool related){ Scans++; return items; }
            internal bool IsReachable(Pickupable item)=>item.reachable;
        }
        class Pickupable {
            internal Pickupable KPrefabID=>this;
            internal Tag PrefabTag=1,flag;
            internal bool reachable=true;
            internal int cachedCell;
            internal bool HasTag(Tag tag)=>flag==tag;
            internal bool HasAnyTags(Tag[] tags)=>tags.Contains(flag);
            internal float TotalAmount=10,ReservedAmount=2;
            internal Pickupable PrimaryElement=>this;
            internal float MassPerUnit=>3;
            internal float Mass=>TotalAmount*MassPerUnit;
        }
        static class PowerStationToolsConfig { internal const Tag tag=1; }
        static class Grid {
            internal static bool IsValidCell(int cell)=>cell>=0 && cell<WorldIdx.Length;
            internal static int[] WorldIdx={0,1};
        }
        static class GameTags { internal const Tag StoredPrivate=99; }
        static class Time { internal static float realtimeSinceStartup=1; }
        static bool weights=true;
        // INSERT Inventory
        public static string CheckInventory() {
            var a=new Pickupable{flag=2};
            var b=new Pickupable{flag=3};
            var w=new WorldInventory{items=new HashSet<Pickupable>{a,b,null,new(){flag=99},new(){reachable=false},
                new(){cachedCell=1},new(){cachedCell=-1},new(){PrefabTag=4}}};
            var all=Local(w,1,null);
            Require(all.Total==20 && all.Free==16 && all.FreeWeight.Suffix(false).Contains("48"),"stock filters and weight");
            for(int i=0;i<1000;i++) Local(w,1,null);
            Require(w.Scans==1,"warm reads");
            var forbidden=new[]{2};
            Require(Local(w,1,forbidden).Free==8,"exclusion");
            forbidden[0]=3;
            Require(Local(w,1,forbidden).Free==8,"in-place change");
            b.ReservedAmount=9;
            forbidden[0]=2;
            Require(Local(w,1,forbidden).Free==1 && w.Scans==4,"A-B-A live reservation");
            Time.realtimeSinceStartup=1.249f;
            Require(Local(w,1,null).Free==16 && w.Scans==4,"unfiltered cache lifetime");
            Time.realtimeSinceStartup=1.25f;
            Require(Local(w,1,null).Free==9 && w.Scans==5,"expiration");
            w.items=w.items.ToList();
            Time.realtimeSinceStartup=.5f;
            Require(Local(w,1,null).Free==9 && w.Scans==6,"clock rollback and non-native collection");
            Require(Local(w,4,null).Total==10,"different resource");
            var other=new WorldInventory{id=1,items=w.items};
            Require(Local(other,1,null).Total==10,"different world");
            return "PASS inventory, 1000 warm reads, filters A-B-A, weight, 0.25 s expiry, rollback, collection fallback and worlds";
        }
    }
}
