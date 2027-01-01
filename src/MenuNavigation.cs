using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace OxygenOptional {
    public sealed partial class OptionsWindow {
        int filter;
        bool Filtering { get { return filter!=0; } }
        bool Reviewing { get { return filter==2; } }
        bool InResults { get { return Filtering || matches!=null; } }
        Button adjustedFilter,pendingFilter;
        TextMeshProUGUI adjustedLabel,returnLabel;
        // Opening the pending list temporarily leaves the current search and
        // section, so a change elsewhere is never hidden by the old scope.
        sealed class ReviewOrigin {
            internal int Filter;
            internal string Query,Category;
            internal List<int> Matches;
            internal CategoryNavigation Section;
            internal MenuFolds Results;
        }
        ReviewOrigin origin;
        readonly Dictionary<string,Button> categoryButtons=new Dictionary<string,Button>();
        readonly Dictionary<string,Image> categoryMarks=new Dictionary<string,Image>();
        readonly Dictionary<CategoryNavigation.Group,MenuFolds> localViews=new Dictionary<CategoryNavigation.Group,MenuFolds>();
        MenuFolds resultsView=new MenuFolds(),view;
        string resultCategory;
        Button clearResults;
        Option invalidInput;
        string invalidTip;
        int lastAdjusted=-1;
        readonly HashSet<string> visibleCategories=new HashSet<string>(StringComparer.Ordinal);
        readonly List<string> order=new List<string>();
        readonly List<int> filteredItems=new List<int>();
        readonly List<Option> unavailableRows=new List<Option>();

        string PendingMessage() {
            int count=PendingCount(),hidden=0;
            // A global reset also restores preferences exclusive to the other DLC mode.
            foreach(var o in unavailableRows) if(Differs(o)) hidden++;
            if(MenuText.English) {
                string label=count==1?"1 change":count+" changes";
                return label+(hidden!=0?", "+hidden+" unavailable in this mode.":Reviewing?". Click again to return.":". Click to review.");
            }
            if(hidden!=0) return count+" 项修改，其中 "+hidden+" 项不适用于当前游戏模式。";
            return count+" 项修改"+(Reviewing?"，再次点击返回。":"，点击查看。");
        }

        void BuildFilters() {
            adjustedFilter=ui.Button(panel,"AdjustedFilter","",758,67,148,42,Controls.Tab,delegate { SetFilter(1); });
            SectionView.Mark(Controls.Box(adjustedFilter.transform,"Status",14,14,15,15,Controls.White),false);
            adjustedLabel=FitLabel(ui.Text(adjustedFilter.transform,"",32,0,108,42,16,Controls.Title,true,TextAlignmentOptions.Center));
            adjustedFilter.gameObject.AddComponent<ToolTip>().SetSimpleTooltip(MenuText.T(
                "只看与默认值不同的设置，包括已保存的调整。再次点击取消筛选。"));
        }
        void BuildPendingLink() {
            var link=Controls.Rect(panel,"PendingFilter",151,716,64,41);
            Controls.Paint(link,Color.clear,false,true).raycastTarget=true;
            var label=ui.Text(link,"未保存",0,0,64,41,16,Controls.Tip,true,TextAlignmentOptions.Center);
            Controls.Line(link,32,32,49,1.5f,0,Controls.Tip);
            pendingFilter=link.gameObject.AddComponent<Button>();
            Controls.FocusStyle(pendingFilter,label);
            NativeUI.Click(pendingFilter);
            pendingFilter.onClick.AddListener(delegate { SetFilter(2); });
            link.gameObject.AddComponent<ToolTip>().SetSimpleTooltip(MenuText.T(
                "查看两个板块中尚未保存的修改。再次点击返回之前的位置。"));
            link.gameObject.SetActive(false);
        }
        void RestoreOrigin() {
            filter=origin.Filter;
            matches=origin.Matches;
            search.SetTextWithoutNotify(origin.Query);
            clearSearch.SetActive(origin.Query.Length>0);
            resultSection=origin.Section;
            resultCategory=origin.Category;
            resultsView=origin.Results;
            origin=null;
        }
        void SetFilter(int k) {
            Commit();
            if(Reviewing && k!=1) {
                RestoreOrigin();
                ShowPage();
                return;
            }
            if(k==2) {
                if(!session.Dirty) return;
                origin=new ReviewOrigin { Filter=filter,Query=search.text,Matches=matches,
                    Section=resultSection,Category=resultCategory,Results=resultsView };
                search.SetTextWithoutNotify("");
                clearSearch.SetActive(false);
                matches=null;
            } else origin=null;
            filter=k==filter?0:k;
            NewResults(null,null);
        }
        void NewResults(CategoryNavigation section,string category) {
            resultSection=section; resultCategory=category;
            resultsView=new MenuFolds();
            ShowPage();
        }
        void ExitResults() {
            if(Reviewing) { SetFilter(0); return; }
            Commit();
            search.SetTextWithoutNotify("");
            clearSearch.SetActive(false);
            matches=null; filter=0;
            NewResults(null,null);
        }
        void SwitchTo(CategoryNavigation section) {
            Commit();
            if(InResults) NewResults(resultSection==section?null:section,null);
            else { nav=section; ShowPage(); }
        }
        void ChooseCategory(string name) {
            Commit();
            if(InResults) { NewResults(resultSection,name=="全部"?null:name); return; }
            int index=nav.Groups.FindIndex(g=>g.Name==name);
            if(index>=0) { nav.Select(index); ShowPage(); }
        }
        void BuildNavigation() {
            Controls.Box(panel,"CategoryRail",3,123,Column-3,582,Controls.Dialog);
            Controls.Line(panel,Column,414,2,582,0,Controls.Black);
            var names=new List<string>{"全部"};
            foreach(var section in new[]{quality,data})
                foreach(var group in section.Groups) if(!names.Contains(group.Name)) names.Add(group.Name);
            tabs=new Button[names.Count];
            foreach(string item in names) {
                string name=item;
                var button=ui.Button(panel,"Tab"+categoryButtons.Count,"",16,140,146,46,Controls.Tab,delegate { ChooseCategory(name); });
                categoryButtons.Add(name,button);
                MenuGlyphs.Icon(button.transform,name,12,12,22);
                var glyph=(RectTransform)button.transform.GetChild(button.transform.childCount-1);
                glyph.anchorMin=glyph.anchorMax=new Vector2(0,.5f);
                glyph.anchoredPosition=new Vector2(12,11);
                var label=ui.Text(button.transform,name=="全部"?"全部分类":name,45,0,80,46,17,Controls.Label,true);
                label.rectTransform.anchorMin=label.rectTransform.anchorMax=new Vector2(0,.5f);
                label.rectTransform.anchoredPosition=new Vector2(45,23);
                categoryMarks[name]=SectionView.AdjustmentMark(button).GetComponent<Image>();
                button.gameObject.SetActive(false);
            }
            listTitle=FitLabel(ui.Text(panel,"",191,124,401,46,17,Controls.Title,true));
            clearResults=ui.Button(panel,"ExitResults","返回原分类",0,130,112,33,Controls.Neutral,ExitResults,14);
            returnLabel=clearResults.GetComponentInChildren<TextMeshProUGUI>(true);
            foldAll=ui.Button(panel,"FoldAll","展开全部选项组",742,130,161,33,Controls.Neutral,ToggleAll,15);
            foldAllText=foldAll.GetComponentInChildren<TextMeshProUGUI>(true);
            foldAll.gameObject.AddComponent<ToolTip>().SetSimpleTooltip(MenuText.T("仅操作当前列表中允许同时展开多组的板块。"));
        }
        bool Adjusted(Option o) {
            if(o.Key=="StationOrders" || o.Key=="StationInventory")
                return draft.Get("StationOrders")==1 || draft.Get("StationInventory")==1;
            return draft.Changed(o);
        }
        // Badge counts, row text and filtering must agree for default-on and paired switches.
        bool ChangedInView(Option o) { return Reviewing?Differs(o):Adjusted(o); }
        bool Included(Option o) { return !Filtering || ChangedInView(o); }
        // Track changes relative to disk separately from deviations from stock.
        bool Differs(Option o) {
            var saved=Store.Saved;
            if(draft.Get(o)!=saved.Get(o)) return true;
            if(o.Children!=null) foreach(var child in o.Children)
                if(draft.Get(child)!=saved.Get(child)) return true;
            if(o.Key=="StationOrders") return draft.Get("StationInventory")!=saved.Get("StationInventory");
            if(o.Key=="StationInventory") return draft.Get("StationOrders")!=saved.Get("StationOrders");
            if(o.Key!="LiquidAppearance") return false;
            if(draft.LiquidStyles.Count!=saved.LiquidStyles.Count) return true;
            foreach(var p in draft.LiquidStyles) {
                int value;
                if(!saved.LiquidStyles.TryGetValue(p.Key,out value) || value!=p.Value) return true;
            }
            return false;
        }
        int PendingCount() {
            int count=0;
            foreach(var o in Option.All)
                if(o.Parent==null && o.Key!="StationInventory" && Differs(o)) count++;
            return count;
        }
        void UpdateCounts() {
            int count=0;
            foreach(int i in allRows) {
                var o=Option.All[i];
                if(o.Key!="StationInventory" && Adjusted(o)) count++;
            }
            if(count!=lastAdjusted) {
                adjustedLabel.text=MenuText.English?"Changed: "+count:"已调整 "+count+" 项";
                lastAdjusted=count;
            }
        }
        // Section buttons narrow a global search. Clicking a selected section
        // again restores both sections without discarding the search text.
        List<int> SelectItems() {
            var scope=InResults?resultSection:nav;
            dataSwitch.targetGraphic.color=scope==data?Controls.Rose:Controls.Tab;
            qualitySwitch.targetGraphic.color=scope==quality?Controls.Rose:Controls.Tab;
            adjustedFilter.targetGraphic.color=filter==1?Controls.Rose:Controls.Tab;
            clearResults.gameObject.SetActive(InResults);
            returnLabel.text=MenuText.T(Reviewing?"返回上一页":"返回原分类");
            ((TMP_Text)search.placeholder).text=MenuText.T(Reviewing?"搜索未保存的修改":filter==1?
                "搜索已调整的设置":"搜索全部设置 · 支持拼音");
            visibleCategories.Clear();
            order.Clear();
            List<int> items;
            if(InResults) {
                view=resultsView;
                filteredItems.Clear();
                foreach(int index in matches??allRows) {
                    var o=Option.All[index];
                    if(scope!=null && o.IsQuality!=(scope==quality) || !Included(o)) continue;
                    filteredItems.Add(index);
                    visibleCategories.Add(o.Category);
                }
                order.Add("全部");
                foreach(var section in new[]{quality,data}) foreach(var g in section.Groups)
                    if(visibleCategories.Contains(g.Name) && !order.Contains(g.Name)) order.Add(g.Name);
                if(resultCategory!=null && !visibleCategories.Contains(resultCategory)) order.Add(resultCategory);
                if(resultCategory!=null) filteredItems.RemoveAll(i=>Option.All[i].Category!=resultCategory);
                items=filteredItems;
                string title=Reviewing?"未保存的修改":filter==1?"已调整":"搜索结果";
                listTitle.text=MenuText.T(title+(scope==null?"":" · "+(scope==quality?Option.QualityTitle:Option.DataTitle))+
                    (resultCategory==null?"":" · "+resultCategory)+ItemCount(items));
            } else {
                if(!localViews.TryGetValue(nav.Active,out view))
                    localViews.Add(nav.Active,view=new MenuFolds());
                foreach(var g in nav.Groups) order.Add(g.Name);
                items=OptionLayout.DisplayRows(nav.Active.Items);
                if(nav.Active.Name=="畜牧") {
                    var animals=new HashSet<string>();
                    foreach(int i in items) animals.Add(Option.All[i].GroupId);
                    listTitle.text=MenuText.T(nav.Active.Name)+"　"+animals.Count+
                        (MenuText.English?" groups ·":" 组 ·")+ItemCount(items);
                } else listTitle.text=MenuText.T(nav.Active.Name+ItemCount(items));
            }
            int gap=order.Count>11?4:7;
            int h=Math.Min(48,(556+gap)/order.Count-gap);
            string selected=InResults?resultCategory??"全部":nav.Active.Name;
            foreach(var pair in categoryButtons) {
                // Badges belong to the active filter, never to ordinary browsing or a plain search.
                var mark=categoryMarks[pair.Key];
                bool show=Filtering && pair.Key!="全部" && visibleCategories.Contains(pair.Key);
                if(show) mark.color=Reviewing?Controls.Tip:Controls.Adjusted;
                if(mark.gameObject.activeSelf!=show) mark.gameObject.SetActive(show);
                pair.Value.gameObject.SetActive(order.Contains(pair.Key));
            }
            for(int i=0;i<tabs.Length;i++) {
                if(i>=order.Count) { tabs[i]=null; continue; }
                var b=tabs[i]=categoryButtons[order[i]];
                var rt=(RectTransform)b.transform;
                rt.anchoredPosition=new Vector2(16,-(138+i*(h+gap)));
                rt.sizeDelta=new Vector2(146,h);
                b.targetGraphic.color=selected==order[i]?Controls.Rose:Controls.Tab;
            }
            return items;
        }
        // Pin groups in the category view without changing save keys or search ranking.
        void OrderGroups(string category,params string[] orderIds) {
            var group=data.Groups.Find(g=>g.Name==category);
            if(group==null) return;
            var ordered=new List<int>(group.Items.Count);
            foreach(var id in orderIds)
                foreach(int i in group.Items) if(GroupId(i)==id) ordered.Add(i);
            foreach(int i in group.Items) if(!ordered.Contains(i)) ordered.Add(i);
            group.Items.Clear();
            group.Items.AddRange(ordered);
        }
        RectTransform related;
        readonly TextMeshProUGUI[] relatedValues=new TextMeshProUGUI[2];
        readonly string[] productionKeys={"PowerControlStationSeconds","FarmStationSeconds"};
        int ShowRelated(int top) {
            if(InResults || nav!=quality || nav.Active.Name!="生产") {
                if(related!=null) related.gameObject.SetActive(false);
                return 0;
            }
            if(related==null) {
                related=Controls.Rect(list.content,"Related",16,top,712,186);
                ui.Text(related,"相关数值",0,13,120,33,16,Controls.Light,true);
                Controls.Line(related,396,30,630,1,0,Controls.Divider);
                for(int i=0;i<productionKeys.Length;i++) {
                    var o=Option.ByKey(productionKeys[i]);
                    var link=ui.Button(related,"GoTo"+o.Key,"",0,52+66*i,712,59,Controls.Tab,delegate { JumpTo(o); });
                    Row.Icon(link.transform,o.Icon,14,8,42);
                    ui.Text(link.transform,o.BuildingTitle+" · "+o.Parameter,72,4,380,27,17,Controls.Title,true);
                    ui.Text(link.transform,Option.DataTitle+" / "+o.Category,72,29,385,23,14,Controls.Light);
                    relatedValues[i]=ui.Text(link.transform,"",470,0,180,59,16,Controls.Label,true,TextAlignmentOptions.Right);
                    var pivot=Controls.Rect(link.transform,"Next",680,30,0,0);
                    MenuGlyphs.Chevron(pivot);
                    pivot.localRotation=Quaternion.Euler(0,0,90);
                }
            }
            related.gameObject.SetActive(true);
            related.anchoredPosition=new Vector2(16,-top);
            for(int i=0;i<productionKeys.Length;i++) {
                var o=Option.ByKey(productionKeys[i]);
                relatedValues[i].text=MenuText.T(o.Format(draft.GetOrStock(o),false)+" "+o.Unit);
                relatedValues[i].color=draft.Changed(o)?Controls.Success:Controls.Label;
            }
            return 186;
        }
        void JumpTo(Option option) {
            Commit();
            nav=data;
            data.Select(data.Groups.FindIndex(g=>g.Name==option.Category));
            ShowPage();
            if(!FoldOpen(option.GroupId)) ToggleFold(option.GroupId,false);
            PositionList(Top(option.GroupId));
        }
        void RegisterFold(string id) {
            var mode=preferences.For(MenuFolds.Quality(id));
            view.Register(id,mode.First,matches!=null,mode.Single);
        }
        void RefreshBulkButton() {
            foldAll.gameObject.SetActive(view.CanToggleAll);
            // Keep the actions together at the right edge, even in single-open mode.
            const float gap=8;
            var bulk=(RectTransform)foldAll.transform;
            float right=bulk.anchoredPosition.x+(view.CanToggleAll?-gap:bulk.sizeDelta.x);
            if(InResults) {
                var back=(RectTransform)clearResults.transform;
                back.anchoredPosition=new Vector2(right-back.sizeDelta.x,bulk.anchoredPosition.y);
                right=back.anchoredPosition.x-gap;
            }
            var title=listTitle.rectTransform;
            title.sizeDelta=new Vector2(right-title.anchoredPosition.x,title.sizeDelta.y);
            if(!view.CanToggleAll) return;
            string target="全部选项组";
            if(InResults && resultSection==null && preferences.Quality.Single!=preferences.Data.Single)
                target="「"+(preferences.Quality.Single?Option.DataTitle:Option.QualityTitle)+"」各组";
            foldAllText.text=MenuText.T((view.AnyBulkOpen?"收起":"展开")+target);
        }
        bool FoldOpen(string id) { return view.IsOpen(id); }
        void PositionList(float y) {
            view.Scroll=Mathf.Clamp(y,0,Mathf.Max(0,list.content.sizeDelta.y-ListHeight));
            list.content.anchoredPosition=new Vector2(0,view.Scroll);
        }
        string ItemCount(List<int> items) {
            int count=QualityMatchCount(items);
            return "　"+count+(MenuText.English?(count==1?" item":" items"):" 项");
        }
        void ToggleAll() {
            if(!view.CanToggleAll) return;
            Commit();
            bool animate=preferences.Quality.Animate || preferences.Data.Animate;
            if(animate) CaptureFolds();
            view.ToggleAll();
            ShowPage(0);
            if(animate) StartReveal();
        }
        float Top(string id) {
            return MenuFolds.Quality(id)?QualityTop(id):-buildings[id].Root.anchoredPosition.y;
        }
        void ToggleFold(string id,bool transition=true) {
            Commit();
            bool q=MenuFolds.Quality(id);
            var mode=preferences.For(q);
            float relative=Top(id)-view.Scroll;
            bool animate=transition && mode.Animate;
            if(animate) CaptureFolds();
            view.Toggle(id,mode.Single);
            ShowPage();
            float top=Top(id),height=q?QualitySize(id):buildings[id].Root.sizeDelta.y;
            PositionList(Mathf.Clamp(top-relative,top+Mathf.Min(height,ListHeight)-ListHeight,top));
            if(animate) StartReveal();
        }
    }
}
