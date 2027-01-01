using System;
using System.Collections.Generic;

namespace OxygenOptional {
    // Search results share one list even when they mix switches and numeric settings.
    internal static class OptionLayout {
        internal const int HeaderBottom=54, CategoryTop=HeaderBottom+20;
        internal const int FirstRow=CategoryTop+66, TabLeft=16, TabGap=8;
        internal const int PagerWidth=128, ArrowWidth=36, PagerX=TabLeft+712-PagerWidth;
        // The pager stays on the right. Divide the remaining width among
        // actual buttons, even when the last page has fewer than five.
        internal static float TabStride(CategoryNavigation nav) {
            int end=nav.StripCount>1?PagerX-12:TabLeft+712;
            return (end-TabLeft+TabGap)/(float)nav.VisibleTabCount;
        }
        internal const int BuildingHeader=52, BuildingRow=102;
        internal const int DataHeight=BuildingHeader+BuildingRow, FeatureHeight=71;
        const int DataGap=10;
        // Reserve three complete single-parameter cards in both sections. Shared
        // headers save space, and longer result lists scroll inside this viewport.
        internal const int ListHeight=(DataHeight+DataGap)*CategoryNavigation.RowsPerPage-DataGap;
        internal const int SearchHeight=32, SearchGap=12, FooterHeight=63;
        internal static int Height(bool compact) { return compact?FeatureHeight:DataHeight; }
        internal static int Gap(bool compact) { return compact?8:DataGap; }
        internal static int RowHeight(string id) { return id=="MegaBrainTank"?150:RanchCatalog.Contains(id)?93:BuildingRow; }
        internal static int BuildingHeight(int count,string id=null) { return BuildingHeader+RowHeight(id)*count; }
        // Collapse matching child keys into their editor even if the search
        // returned just the switch or just the element type.
        internal static List<int> DisplayRows(IList<int> indices) { return DisplayRows(indices,false); }
        internal static List<int> DisplayRows(IList<int> indices,bool search) {
            var rows=new List<int>(indices.Count);
            var grouped=new HashSet<Option>();
            foreach(int index in indices) {
                Option o=Option.All[index], row=o.Parent??o;
                // Editing a matching egg also changes its siblings. Show the
                // entire distribution even when only one egg matched a query.
                if(search && o.BirthGroup!=null) {
                    if(grouped.Add(o.BirthGroup[0]))
                        foreach(var chance in o.BirthGroup) rows.Add(Array.IndexOf(Option.All,chance));
                    continue;
                }
                if(row.Children!=null && !grouped.Add(row)) continue;
                rows.Add(row==o?index:Array.IndexOf(Option.All,row));
            }
            return rows;
        }
        // Only reorder visible indices. The catalog, save keys, search results
        // and other categories retain their own order.
        internal static List<int> Order(IList<int> items,Func<int,string> groupId) {
            var ordered=new List<int>(items.Count);
            var groups=new Dictionary<string,List<int>>(StringComparer.Ordinal);
            foreach(int index in items) {
                string id=groupId(index);
                if(id==null) continue;
                List<int> rows;
                if(!groups.TryGetValue(id,out rows)) groups.Add(id,rows=new List<int>());
                rows.Add(index);
            }
            foreach(int index in items) {
                string id=groupId(index);
                if(id==null) ordered.Add(index);
                else if(groups[id][0]==index) ordered.AddRange(groups[id]);
            }
            return ordered;
        }
        internal static int BuildingCount(IList<int> items,int start,Func<int,string> groupId) {
            string id=groupId==null?null:groupId(items[start]);
            if(id==null) return 0;
            int end=start+1;
            while(end<items.Count && groupId(items[end])==id) end++;
            return end-start;
        }
        internal static int ContentHeight(IList<int> items,Func<int,bool> compact,Func<int,string> groupId=null) {
            return OrderedHeight(groupId==null?items:Order(items,groupId),compact,groupId);
        }
        internal static int OrderedHeight(IList<int> items,Func<int,bool> compact,Func<int,string> groupId,CardFolds folds=null) {
            return VisibleHeight(items,compact,groupId,folds==null?null:(Func<string,bool>)folds.Closed);
        }
        internal static int VisibleHeight(IList<int> items,Func<int,bool> compact,Func<int,string> groupId,Func<string,bool> closed) {
            int height=0;
            for(int i=0;i<items.Count;i++) {
                bool small=compact(items[i]);
                int count=BuildingCount(items,i,groupId);
                height+=count==0?Height(small):BuildingHeight(
                    closed!=null && closed(groupId(items[i]))?0:count,groupId(items[i]));
                if(count>0) i+=count-1;
                if(i+1<items.Count) height+=Gap(small);
            }
            return height;
        }
        internal static int WindowHeight(int firstRow) {
            return firstRow+ListHeight+2*SearchGap+SearchHeight+FooterHeight;
        }
    }

    // Each category keeps its own view state for the lifetime of the window.
    // Search always shows its matches, without changing this state.
    internal sealed class CardFolds {
        readonly List<string> cards=new List<string>();
        readonly HashSet<string> closed=new HashSet<string>(StringComparer.Ordinal);
        internal bool Multiple { get { return cards.Count>1; } }
        internal bool AllClosed { get { return closed.Count==cards.Count; } }

        internal CardFolds(IList<int> ordered,Func<int,string> groupId,int fullHeight) {
            foreach(int index in ordered) {
                string id=groupId(index);
                if(id==null || (cards.Count>0 && cards[cards.Count-1]==id)) continue;
                closed.Add(id);
                cards.Add(id);
            }
        }
        internal bool Closed(string id) { return closed.Contains(id); }
        internal void Toggle(string id) {
            if(!closed.Remove(id)) closed.Add(id);
        }
        internal void ToggleAll() {
            if(AllClosed) closed.Clear();
            else closed.UnionWith(cards);
        }
    }

    // Reserve the requested tab order, then append new categories on first use.
    internal sealed class CategoryNavigation {
        internal const int TabsPerStrip=5, RowsPerPage=3;
        internal sealed class Group {
            internal readonly string Name;
            internal readonly List<int> Items=new List<int>();
            // ScrollRect.verticalNormalizedPosition: top = 1, bottom = 0.
            internal float Scroll=1f;
            internal CardFolds Folds { get; set; }
            internal Group(string name) { Name=name; }
        }
        internal readonly List<Group> Groups=new List<Group>();
        // Each strip owns a disjoint block of groups and remembers one absolute index.
        readonly int[] selectionByStrip;
        internal int StripCount { get { return (Groups.Count+TabsPerStrip-1)/TabsPerStrip; } }
        internal int StripIndex { get; private set; }
        internal int Selected { get { return selectionByStrip[StripIndex]; } }
        internal int FirstTab { get { return StripIndex*TabsPerStrip; } }
        internal int TabCount { get { return Math.Min(Groups.Count,TabsPerStrip); } }
        internal int VisibleTabCount { get { return Math.Min(TabCount,Groups.Count-FirstTab); } }
        internal Group Active { get { return Groups[Selected]; } }
        internal bool HasPrevious { get { return StripIndex>0; } }
        internal bool HasNext { get { return StripIndex+1<StripCount; } }

        internal static CategoryNavigation ForSection(bool quality,Predicate<Option> visible=null) {
            return new CategoryNavigation(Array.ConvertAll(Option.All,o=>o.IsQuality==quality && (visible==null || visible(o))?o.Category:null),
                quality?Categories.QualityOrder:Categories.DataOrder);
        }

        internal CategoryNavigation(IEnumerable<string> names,IEnumerable<string> order=null) {
            var byName=new Dictionary<string,Group>(StringComparer.Ordinal);
            if(order!=null) foreach(string name in order) {
                var group=new Group(name);
                byName.Add(name,group);
                Groups.Add(group);
            }
            int i=0;
            foreach(string name in names) {
                // A section can omit an item without renumbering its position in the shared catalog.
                if(name==null) { i++; continue; }
                Group group;
                if(!byName.TryGetValue(name,out group)) {
                    group=new Group(name);
                    Groups.Add(group);
                    byName.Add(name,group);
                }
                group.Items.Add(i++);
            }
            Groups.RemoveAll(g=>g.Items.Count==0);
            if(Groups.Count==0) throw new ArgumentException("No options registered.");
            selectionByStrip=new int[StripCount];
            for(int strip=0;strip<StripCount;strip++) selectionByStrip[strip]=strip*TabsPerStrip;
        }
        internal void Select(int index) {
            if(index<0 || index>=Groups.Count) return;
            StripIndex=index/TabsPerStrip;
            selectionByStrip[StripIndex]=index;
        }
        internal void GoToStrip(int stripIndex) {
            if(stripIndex>=0 && stripIndex<StripCount) StripIndex=stripIndex;
        }
        internal void ShiftStrip(int direction) {
            GoToStrip(StripIndex+Math.Sign(direction));
        }
    }
}

