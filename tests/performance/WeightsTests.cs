// Compile the actual aggregation, field binding and tooltip code against tiny
// in-memory objects. No Unity runtime or saved colony is involved.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using BetterInfoCards;

namespace UnityEngine {
    public class GameObject {
        public int Id, Reads;
        public Action WhileReading;
        public KPrefabID Prefab;
        public PrimaryElement Element;
        public int GetInstanceID() { return Id; }
        public T GetComponent<T>() where T: class {
            Reads++;
            if (WhileReading != null) {
                var callback = WhileReading;
                WhileReading = null;
                callback();
            }
            return typeof(T) == typeof(KPrefabID) ? Prefab as T : Element as T;
        }
    }
    public class Component {
        public GameObject gameObject;
        public T GetComponent<T>() where T: class { return gameObject.GetComponent<T>(); }
    }
    public static class Debug {
        public static void Log(string value) {}
        public static void LogWarning(string value) {}
    }
}
public class KPrefabID : Component { public bool PrefabTag = true; }
public class PrimaryElement : Component {
    public float Units, Mass, MassPerUnit;
}
public class KSelectable : Component { public bool HasStatusItem(object item) { return false; } }
public class Assets { public static bool IsTagCountable(bool tag) { return tag; } }
public class Db {
    public static Db Get() { return new Db(); }
    public Db MiscStatusItems { get { return this; } }
    public Db OreMass { get { return this; } }
    public string Id = "OreMass";
}
public class SelectTool : Component { public static SelectTool Instance = null; }
public class HoverTextConfiguration {
    public HoverTextConfiguration Styles_BodyText { get { return this; } }
    public object Standard;
}
public class HoverTextDrawer {
    public void NewLine(int size) {}
    public void DrawText(string text, object style) {}
}
public class SimpleInfoScreen {}
public class SelectToolHoverTextCard {}
public class CollapsibleDetailContentPanel { public void SetLabel(string key, string text, string tip) {} }
public class GameUtil { public static string GetUnitFormattedName(GameObject go, bool upper) { return ""; } }
namespace BetterInfoCards {
    public class InfoCard {
        public KSelectable selectable;
        public Dictionary<string,object> textInfos = new Dictionary<string,object>();
        public void Draw(List<InfoCard> group, int index) {}
    }
    public class DrawActions {
        public class NewLine : DrawActions {}
        public void Draw(List<InfoCard> group) {}
    }
    public class InterceptHoverDrawer { public static HoverTextDrawer drawerInstance; }
}

namespace OxygenOptional {
    internal static partial class ItemWeights {
        static void InstallAmounts(HarmonyLib.Harmony h) {}
        static void InstallInventory(HarmonyLib.Harmony h) {}
        static Func<IList,bool,string> weight;
        const BindingFlags Hidden = BindingFlags.Static | BindingFlags.NonPublic;
        static void Check(bool ok, string test) { if (!ok) throw new Exception(test); }
        static InfoCard Card(int id, float units, float mass, float per) {
            var go = new GameObject { Id = id };
            go.Prefab = new KPrefabID { gameObject = go };
            go.Element = new PrimaryElement { gameObject = go, Units = units, Mass = mass, MassPerUnit = per };
            return new InfoCard { selectable = new KSelectable { gameObject = go } };
        }
        class BrokenKey {
            public override int GetHashCode() { throw new InvalidOperationException("injected failure"); }
        }

#if !BASELINE
        static void Storage(GameObject a, GameObject b) {
            object key = new object();
            WeightRows outer = null, inner = null;
            Collect(ref outer, key, a.Element, a.Prefab);
            Collect(ref outer, key, b.Element, b.Prefab);
            Collect(ref inner, key, b.Element, b.Prefab);
            Collect(ref inner, key, a.Element, a.Prefab);
            Check(outer != inner && GroupTip("", inner, key) == "5 件（共 190.25 千克，单重不一）", "nested group");
            WeightRows.Release(inner);
            Collect(ref outer, key, b.Element, b.Prefab);
            Check(GroupTip("old", outer, key) == "old\n5 件（共 190.25 千克，单重不一）", "outer dedup");
            Check(SingleTip(a.Prefab, a.Element) == "\n（共 160.25 千克，每件 80 千克）", "real mass");
            Check(a.Reads == 0 && b.Reads == 0, "stock components reread");
            WeightRows.Release(outer);
            Check(outer.Count == 0 && inner.Count == 0, "released keys");
            outer = null;
            Collect(ref outer, key, a.Element, null);
            Check(outer == inner && a.Reads == 1, "fallback lookup and reuse");
            Collect(ref outer, new BrokenKey(), b.Element, b.Prefab);
            Collect(ref outer, key, b.Element, b.Prefab);
            Check(GroupTip("old", outer, key) == "old", "partial group after error");
            WeightRows.Release(outer);
            outer = null;
            Collect(ref outer, key, b.Element, b.Prefab);
            Check(GroupTip("", outer, key) == "（共 30 千克，每件 10 千克）", "refresh after error");
            for (int i = 0; i < 300; i++) Collect(ref outer, new object(), a.Element, a.Prefab);
            WeightRows.Release(outer);
            var next = WeightRows.Take();
            Check(next != outer, "retained oversized dictionary");
            WeightRows.Release(next);
            Console.WriteLine("PASS storage IL arguments, duplicate IDs, nested groups, fallback, exceptions and capacity");
        }
#endif

        static long Measure(List<InfoCard> cards, bool storage) {
            var key = new object();
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (int n = 0; n < 250; n++) {
                if (!storage) {
                    Check(weight(cards, false) == "（共 1000 千克，每件 1 千克）", "card output");
                    continue;
                }
#if BASELINE
                Dictionary<object,WeightReading> rows = null;
                foreach (var card in cards) Collect(ref rows, key, card.selectable.gameObject.Element);
#else
                WeightRows rows = null;
                foreach (var card in cards) {
                    var go = card.selectable.gameObject;
                    Collect(ref rows, key, go.Element, go.Prefab);
                }
                WeightRows.Release(rows);
#endif
            }
            return GC.GetAllocatedBytesForCurrentThread() - before;
        }
        static void Main(string[] args) {
            Assembly.LoadFrom(args[0]);
            var adapter = typeof(InfoCardWeights);
            adapter.GetMethod("Bind", Hidden).Invoke(null, new object[] { typeof(InfoCard).Assembly });
            weight = (Func<IList,bool,string>)Delegate.CreateDelegate(typeof(Func<IList,bool,string>),
                adapter.GetMethod("Weight", Hidden));
#if !BASELINE
            var a = Card(0, 2, 160.25f, 80);
            var b = Card(-4, 3, 30, 10);
            var first = a.selectable.gameObject;
            var second = b.selectable.gameObject;
            Storage(first, second);
            var cards = new List<InfoCard> { a, b, b, a };
            var c = Card(7, 1, 1, 1);
            c.selectable.gameObject.WhileReading = delegate {
                Check(weight(cards, false) == "（共 190.25 千克，单重不一）", "nested card");
            };
            Check(weight(new[] { a, b, c, b }, false) == "（共 191.25 千克，单重不一）", "outer card dedup");
            var moving = new List<InfoCard> { a, b, c };
            c.selectable.gameObject.WhileReading = delegate { moving.Add(Card(8, 1, 1, 1)); };
            Check(string.IsNullOrEmpty(weight(moving, false)), "group changed while reading");
            Check(weight(cards, false) == "（共 190.25 千克，单重不一）", "merged card");
            Check(weight(cards, true) == "（单重不一）", "existing sum");
            second.Element.MassPerUnit = 80;
            second.Element.Mass = 240;
            Check(weight(cards, false) == "（共 400.25 千克，每件 80 千克）", "changed mass");
            first.Prefab.PrefabTag = false;
            int reads = second.Reads;
            Check(string.IsNullOrEmpty(weight(cards, false)) && second.Reads == reads, "non-countable early exit");
            Check(string.IsNullOrEmpty(weight(new object[] { a, new object() }, false)), "read past first uncountable");
            first.Prefab.PrefabTag = true;
            cards.Add(null);
            Check(string.IsNullOrEmpty(weight(cards, false)), "removed object");
            try { weight(new object[] { a, b, new object() }, false); throw new Exception("expected bad card"); }
            catch (InvalidCastException) {}
            cards.RemoveAt(cards.Count-1);
            Check(weight(cards, false) == "（共 400.25 千克，每件 80 千克）", "reuse after exception");
            Console.WriteLine("PASS BIC groups, existing total, mass changes, early exit, deleted and invalid cards");
#endif
            var one = new List<InfoCard> { Card(1, 1000, 1000, 1) };
            var many = new List<InfoCard>();
            for (int i = 0; i < 1000; i++) many.Add(Card(i, 1, 1, 1));
            Measure(one, false); Measure(many, false); Measure(many, true);
            long single = Measure(one, false), merged = Measure(many, false), grouped = Measure(many, true);
            Console.WriteLine("250 warmed calls, managed bytes. Single card {0}, 1000-member card {1}, storage aggregation {2}", single, merged, grouped);
#if !BASELINE
            Check(merged <= single + 512 && grouped <= 512, "per-frame scratch allocations");
#endif
        }
    }
}
