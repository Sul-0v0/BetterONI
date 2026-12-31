using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace OxygenOptional {
    public sealed partial class OptionsWindow : KScreen {
        const float W=744;
        const int firstRow=OptionLayout.FirstRow;
        static OptionsWindow instance;
        Controls ui;
        RectTransform panel;
        TextMeshProUGUI count, unsaved, message;
        CategoryPager categoryPager;
        Button save, foldAll, restore;
        bool adjustedOnly, refilter;
        Option[] unavailable;
        TextMeshProUGUI foldAllText;
        Button dataSwitch, qualitySwitch;
        GameObject dataMark, qualityMark;
        GameObject[] tabMarks;
        CategoryNavigation data, quality, nav;
        GameObject singleHeading;
        QualityGuide guide;
        TextMeshProUGUI singleTitle;
        Button[] tabs;
        TextMeshProUGUI[] tabTitles;
        ScrollRect list;
        TMP_InputField search;
        GameObject clearSearch, noMatches;
        List<int> matches;
        const int ListHeight=OptionLayout.ListHeight;
        readonly Row[] rows=new Row[Option.All.Length];
        readonly Dictionary<string,BuildingCard> buildings=new Dictionary<string,BuildingCard>(StringComparer.Ordinal);
        ModsScreen menu;
        OptionsSession session;
        Settings draft { get { return session.Draft; } }
        ConfirmView confirm;
        LiquidPicker liquids;
        GasPicker gases;

        internal static void Open(ModsScreen menu,TMP_FontAsset font) {
            if(instance!=null) return;
            var rt=Controls.Rect(menu.transform.parent,"OO-Window",0,0,0,0);
            rt.gameObject.SetActive(false);
            try {
                Controls.Stretch(rt);
                Controls.Paint(rt,new Color(.032f,.041f,.075f,.68f),false,true).raycastTarget=true;
                instance=rt.gameObject.AddComponent<OptionsWindow>();
                instance.menu=menu;
                instance.activateOnSpawn=false; instance.fadeIn=false; instance.ConsumeMouseScroll=true;
                instance.Create(font);
                instance.Activate();
                instance.Fit();
            } catch {
                if(instance!=null && instance.IsActive()) instance.Deactivate();
                else UnityEngine.Object.Destroy(rt.gameObject);
                instance=null;
                throw;
            }
        }
        public override bool IsModal() { return true; }
        public override float GetSortKey() { return MODAL_SCREEN_SORT_KEY+1; }
        public override void OnKeyDown(KButtonEvent e) {
            if(!e.Consumed && e.TryConsume(global::Action.Escape)) {
                if(confirm!=null && confirm.Visible) {
                    NativeUI.PlayClick();
                    confirm.Dismiss();
                    e.Consumed=true;
                    return;
                }
                if(gases!=null && gases.Visible) {
                    NativeUI.PlayClick();
                    gases.Close();
                    e.Consumed=true;
                    return;
                }
                if(liquids!=null && liquids.Visible) {
                    NativeUI.PlayClick();
                    liquids.Close();
                    e.Consumed=true;
                    return;
                }
                if(guide!=null && guide.Visible) {
                    NativeUI.PlayClick();
                    guide.Close();
                    e.Consumed=true;
                    return;
                }
                bool editing=QualityEditing();
                foreach(Row r in rows) if(r!=null && r.Editing) { editing=true; break; }
                if(!editing) {
                    if(search!=null && (search.isFocused || search.text.Length>0)) ClearSearch();
                    else { NativeUI.PlayClick(); RequestClose(); }
                }
            }
            e.Consumed=true;
        }
        public override void OnKeyUp(KButtonEvent e) { e.Consumed=true; }
        void OnRectTransformDimensionsChange() { if(panel!=null) Fit(); }
        void Fit() {
            var r=((RectTransform)transform).rect;
            if(r.width<=0 || r.height<=0) return;
            panel.localScale=Vector3.one*Mathf.Min(1,(r.width-24)/W,(r.height-30)/panel.rect.height);
        }
        void Create(TMP_FontAsset font) {
            ui=new Controls(font);
            session=new OptionsSession(Entry.Running);
            data=CategoryNavigation.ForSection(false);
            quality=CategoryNavigation.ForSection(true,Entry.Available);
            unavailable=Array.FindAll(Option.All,o=>o.IsQuality && !Entry.Available(o));
            nav=quality;
            // Both sections and all search results share the same viewport and footer.
            int height=OptionLayout.WindowHeight(firstRow);
            panel=Controls.Rect(transform,"Settings",0,0,W,height);
            panel.anchorMin=panel.anchorMax=panel.pivot=Vector2.one*.5f;
            panel.anchoredPosition=Vector2.zero;
            Controls.Box(panel,"Shadow",0,7,W,height,new Color(.035f,.045f,.075f,.75f));
            Controls.Panel(panel,"Frame",0,0,W,height,Controls.Slate,3);
            Controls.Box(panel,"Heading",3,3,W-6,50,Controls.Heading);
            Controls.Line(panel,W/2,OptionLayout.HeaderBottom,W-6,2,0,Controls.Black);
            SectionView.Brand(ui,panel);
            Controls.Line(panel,185,28,1,22,0,Controls.Light);
            qualitySwitch=SectionView.Tab(ui,panel,true,delegate { SwitchTo(quality); });
            dataSwitch=SectionView.Tab(ui,panel,false,delegate { SwitchTo(data); });
            qualityMark=SectionView.AdjustmentMark(qualitySwitch);
            dataMark=SectionView.AdjustmentMark(dataSwitch);
            count=ui.Text(panel,"",674,1,125,52,16,Controls.Label,true,TextAlignmentOptions.Right);
            count.rectTransform.pivot=Vector2.one;
            count.enableAutoSizing=true; count.fontSizeMin=13; count.fontSizeMax=16;
            // Anchor the neutral draft indicator to the left edge of the filter's text.
            unsaved=ui.Text(count.transform,"未保存·",-76,0,76,52,16,Controls.Label,true,TextAlignmentOptions.Right);
            count.raycastTarget=true;
            var filter=count.gameObject.AddComponent<Button>();
            Controls.FocusStyle(filter,count); NativeUI.Click(filter);
            filter.onClick.AddListener(delegate { Commit(); adjustedOnly=!adjustedOnly; ShowPage(); });
            var close=ui.Button(panel,"Close","",688,10,38,36,Controls.Neutral,RequestClose);
            Controls.Line(close.transform,19,18,19,3,45,Controls.Label);
            Controls.Line(close.transform,19,18,19,3,-45,Controls.Label);

            BuildNavigation();
            int bar=OptionLayout.SearchHeight+2*OptionLayout.SearchGap;
            var tools=Controls.Rect(panel,"Tools",0,0,W,bar+OptionLayout.FooterHeight);
            tools.anchorMin=tools.anchorMax=tools.pivot=Vector2.zero;
            tools.anchoredPosition=Vector2.zero;
            Controls.Box(tools,"Footer",3,bar,W-6,OptionLayout.FooterHeight-3,Controls.Footer);
            message=ui.Text(tools,"",20,0,504,bar,15,Controls.Light);
            message.enableAutoSizing=true; message.fontSizeMin=11; message.fontSizeMax=15;
            message.overflowMode=TextOverflowModes.Ellipsis;
            foldAll=ui.Button(tools,"FoldAll","全部收起",420,OptionLayout.SearchGap,104,
                OptionLayout.SearchHeight,Controls.Neutral,ToggleAll,15);
            foldAllText=foldAll.GetComponentInChildren<TextMeshProUGUI>(true);
            BuildSearch(tools);
            Controls.Line(tools,W/2,bar,W-6,2,0,Controls.Black);
            float buttonY=bar+11;
            restore=ui.Button(tools,"Restore","还原此分类",16,buttonY,116,38,Controls.Neutral,RequestReset);
            ui.Button(tools,"Reset","重置",140,buttonY,116,38,Controls.Neutral,ResetMenu);
            ui.Button(tools,"Cancel","取消",460,buttonY,102,38,Controls.Neutral,Cancel);
            save=ui.Button(tools,"Save","保存设置",570,buttonY,158,38,Controls.Rose,Save,18);
            ShowPage();
        }
        void BuildSearch(Transform tools) {
            search=ui.Search(tools,536,OptionLayout.SearchGap,192);
            var clear=Controls.Rect(tools,"ClearSearch",698,OptionLayout.SearchGap+2,28,28);
            Controls.Paint(clear,Color.clear,false,true).raycastTarget=true;
            var button=clear.gameObject.AddComponent<Button>();
            NativeUI.Click(button);
            Controls.FocusStyle(button,clear.GetComponent<Image>());
            Controls.Line(clear,14,14,13,2,45,Controls.Light);
            Controls.Line(clear,14,14,13,2,-45,Controls.Light);
            button.onClick.AddListener(ClearSearch);
            clearSearch=clear.gameObject;
            clearSearch.SetActive(false);
            noMatches=ui.Text(panel,"没有匹配的设置，试试其他关键词。",16,firstRow,712,ListHeight,18,
                Controls.Secondary,false,TextAlignmentOptions.Center).gameObject;
            search.onValueChanged.AddListener(delegate(string query) {
                Commit();
                openGroups.Remove(SearchContext);
                clearSearch.SetActive(query.Length>0);
                matches=string.IsNullOrWhiteSpace(query)?null:OptionLayout.DisplayRows(OptionSearch.Find(query));
                if(matches!=null) matches.RemoveAll(i=>!Entry.Available(Option.All[i]));
                ShowPage();
            });
        }
        void ClearSearch() {
            search.DeactivateInputField();
            search.text="";
        }
        void LeaveSearch() {
            Commit();
            if(search.text.Length==0) return;
            search.SetTextWithoutNotify("");
            clearSearch.SetActive(false);
            matches=null;
        }
        void BuildNavigation() {
            const int top=OptionLayout.CategoryTop;
            if(data.StripCount>1 || quality.StripCount>1)
                categoryPager=new CategoryPager(ui,panel,delegate(int step){ SelectStrip(nav.StripIndex+step); });
            var heading=Controls.Rect(panel,"CategoryTitle",16,top,712,40);
            singleHeading=heading.gameObject;
            singleTitle=ui.Text(heading,"",0,0,712,40,18,Controls.Light,true,TextAlignmentOptions.Center);
            Controls.Line(heading,139,20,274,1,0,Controls.Divider);
            Controls.Line(heading,573,20,274,1,0,Controls.Divider);
            tabs=new Button[Math.Max(data.TabCount,quality.TabCount)];
            tabTitles=new TextMeshProUGUI[tabs.Length];
            tabMarks=new GameObject[tabs.Length];
            for(int i=0;i<tabs.Length;i++) {
                int slot=i;
                tabs[i]=ui.Button(panel,"Tab"+i," ",0,top,100,40,Controls.Tab,
                    delegate { LeaveSearch(); nav.Select(nav.FirstTab+slot); ShowPage(); },18);
                tabMarks[i]=SectionView.AdjustmentMark(tabs[i]);
                var t=tabs[i].GetComponentInChildren<TextMeshProUGUI>(true);
                t.margin=new Vector4(6,0,6,0);
                t.enableAutoSizing=true; t.fontSizeMin=12; t.fontSizeMax=18;
                t.overflowMode=TextOverflowModes.Ellipsis;
                tabTitles[i]=t;
            }
        }
        void SwitchTo(CategoryNavigation section) {
            LeaveSearch();
            nav=section;
            ShowPage();
        }
        void SelectStrip(int strip) {
            LeaveSearch();
            nav.GoToStrip(strip);
            ShowPage();
        }
        void ViewGuide(string key) {
            Commit();
            if(guide==null) guide=new QualityGuide(ui,panel);
            guide.Show(key,draft,delegate(int night,int glare) {
                draft.Set("NightLightPercent",night);
                draft.Set("LampGlarePercent",glare);
                RefreshQuality();
                if(adjustedOnly) refilter=true;
                Info();
            });
        }
        void EditLiquids() {
            Commit();
            if(liquids==null) liquids=new LiquidPicker(ui,panel);
            liquids.Show(draft,delegate {
                RefreshQuality();
                if(adjustedOnly) refilter=true;
                Info();
            });
        }
        static bool Compact(int index) {
            var o=Option.All[index];
            return o.IsQuality && o.IsToggle;
        }
        static string GroupId(int index) { return Option.All[index].GroupId; }
        // Only longer categories need a mask, a scrollbar and wheel/drag handling.
        void BuildList() {
            var viewport=Controls.Rect(panel,"OptionsList",0,firstRow,W,ListHeight);
            Controls.Paint(viewport,Color.clear,false,true).raycastTarget=true;
            viewport.gameObject.AddComponent<RectMask2D>();
            var content=Controls.Rect(viewport,"Rows",0,0,W,ListHeight);
            var track=Controls.Rect(viewport,"ScrollTrack",728,0,13,ListHeight);
            Controls.Paint(track,Color.clear,false,true).raycastTarget=true;
            Controls.Box(track,"Channel",4,0,5,ListHeight,Controls.Inset);
            var handle=Controls.Box(track,"Handle",0,0,0,0,Controls.Edge);
            Controls.Stretch(handle.rectTransform);
            handle.rectTransform.offsetMin=new Vector2(4,0);
            handle.rectTransform.offsetMax=new Vector2(-4,0);
            var bar=track.gameObject.AddComponent<Scrollbar>();
            bar.direction=Scrollbar.Direction.BottomToTop;
            bar.handleRect=handle.rectTransform;
            Controls.FocusStyle(bar,handle);
            list=viewport.gameObject.AddComponent<ScrollRect>();
            list.content=content;
            list.horizontal=false;
            list.vertical=true;
            list.movementType=ScrollRect.MovementType.Clamped;
            list.inertia=false;
            list.verticalScrollbar=bar;
        }
        void ToggleAll() {
            Commit();
            nav.Active.Folds.ToggleAll();
            ShowPage(0);
        }
        void ToggleCard(string id) {
            Commit();
            var folds=nav.Active.Folds;
            var card=buildings[id];
            float offset=list!=null && list.isActiveAndEnabled?list.content.anchoredPosition.y:0;
            folds.Toggle(id);
            // Keep the clicked heading in place unless we need to reveal its controls.
            float top=-card.Root.anchoredPosition.y-(card.Root.parent==panel?firstRow:0);
            float height=OptionLayout.BuildingHeight(folds.Closed(id)?0:card.Count,id);
            ShowPage(Mathf.Clamp(offset,top+Mathf.Min(height,ListHeight)-ListHeight,top));
        }
        bool HasAdjustments(CategoryNavigation section,int first=0,int end=int.MaxValue) {
            if(!adjustedOnly)return false;
            for(int i=first;i<end && i<section.Groups.Count;i++)
                foreach(int index in section.Groups[i].Items)
                    if(draft.Changed(Option.All[index]))return true;
            return false;
        }
        void ShowPage(float? scrollOffset=null) {
            bool inData=nav==data;
            dataSwitch.targetGraphic.color=inData?Controls.Selected:Controls.Unselected;
            qualitySwitch.targetGraphic.color=inData?Controls.Unselected:Controls.Selected;
            qualityMark.SetActive(inData && HasAdjustments(quality));
            dataMark.SetActive(!inData && HasAdjustments(data));
            if(categoryPager!=null) categoryPager.Show(nav,HasAdjustments(nav,0,nav.FirstTab),
                HasAdjustments(nav,nav.FirstTab+nav.VisibleTabCount));
            bool single=nav.Groups.Count==1;
            singleHeading.SetActive(single);
            if(single) singleTitle.text=matches==null?nav.Active.Name:"搜索结果";
            float tabStride=OptionLayout.TabStride(nav);
            int visible=single?0:nav.VisibleTabCount;
            for(int t=0;t<tabs.Length;t++) {
                tabs[t].gameObject.SetActive(t<visible);
                if(t>=visible) continue;
                var tab=(RectTransform)tabs[t].transform;
                tab.anchoredPosition=new Vector2(OptionLayout.TabLeft+tabStride*t,-OptionLayout.CategoryTop);
                tab.sizeDelta=new Vector2(tabStride-OptionLayout.TabGap,40);
                int index=nav.FirstTab+t;
                var g=nav.Groups[index];
                tabTitles[t].text=g.Name;
                tabMarks[t].SetActive(HasAdjustments(nav,index,index+1));
                tabs[t].targetGraphic.color=matches==null && index==nav.Selected?Controls.Rose:Controls.Tab;
            }
            var group=nav.Active;
            var visibleItems=matches??OptionLayout.DisplayRows(group.Items);
            var items=OptionLayout.Order(visibleItems,GroupId);
            items.RemoveAll(i=>Option.All[i].IsQuality || (adjustedOnly && !draft.Changed(Option.All[i])));
            int qualityHeight=PrepareQuality(visibleItems);
            restore.interactable=matches==null;
            noMatches.GetComponent<TextMeshProUGUI>().text=adjustedOnly?"此处没有已调整的设置。点击右上角「已调整」可显示全部。":"没有匹配的设置，试试其他关键词。";
            noMatches.SetActive(items.Count==0 && qualityHeight==0);
            CardFolds folds=null;
            if(inData && matches==null && !adjustedOnly) {
                if(group.Folds==null)
                    group.Folds=new CardFolds(items,GroupId,OptionLayout.OrderedHeight(items,Compact,GroupId));
                folds=group.Folds;
            }
            bool bulk=folds!=null && folds.Multiple;
            foldAll.gameObject.SetActive(bulk);
            if(bulk) foldAllText.text=folds.AllClosed?"全部展开":"全部收起";
            message.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,bulk?388:504);
            int gap=items.Count>0 && qualityHeight>0?10:0;
            int height=qualityHeight+gap+OptionLayout.OrderedHeight(items,Compact,GroupId,folds);
            bool scrollable=height>ListHeight;
            if(scrollOffset.HasValue && matches==null && !adjustedOnly)
                group.Scroll=scrollable?1-Mathf.Clamp01(scrollOffset.Value/(height-ListHeight)):1;
            if(scrollable && list==null) BuildList();
            if(list!=null) list.gameObject.SetActive(scrollable);
            if(scrollable) {
                list.StopMovement();
                list.scrollSensitivity=qualityHeight>0?40:66;
                list.content.sizeDelta=new Vector2(W,height);
                list.content.anchoredPosition=new Vector2(0,scrollOffset.HasValue?Mathf.Clamp(scrollOffset.Value,0,height-ListHeight):
                    matches!=null || adjustedOnly?0:(height-ListHeight)*(1-group.Scroll));
            }
            // Reuse the same controls in search and category views, including unsaved values and units.
            foreach(Row row in rows) if(row!=null) row.Card.SetActive(false);
            foreach(var building in buildings.Values) building.Root.gameObject.SetActive(false);
            var parent=scrollable?list.content:panel;
            float y=scrollable?0:firstRow;
            ShowQuality(parent,y);
            y+=qualityHeight+gap;
            for(int slot=0;slot<items.Count;) {
                int index=items[slot];
                int count=OptionLayout.BuildingCount(items,slot,GroupId);
                if(count==0) {
                    ShowRow(parent,index,16,y);
                    bool compact=Compact(index);
                    y+=OptionLayout.Height(compact)+OptionLayout.Gap(compact);
                    slot++;
                    continue;
                }
                BuildingCard card;
                string id=GroupId(index);
                if(!buildings.TryGetValue(id,out card))
                    buildings.Add(id,card=new BuildingCard(this,parent,Option.All[index]));
                var building=card.Root;
                if(building.parent!=parent) building.SetParent(parent,false);
                int visibleRows=card.Show(items,slot,count,folds);
                int h=OptionLayout.BuildingHeight(visibleRows,id);
                building.sizeDelta=new Vector2(712,h);
                building.anchoredPosition=new Vector2(16,-y);
                building.gameObject.SetActive(true);
                for(int n=0;n<visibleRows;n++)
                    ShowRow(building,items[slot+n],0,OptionLayout.BuildingHeader+n*OptionLayout.RowHeight(id));
                y+=h+OptionLayout.Gap(false);
                slot+=count;
            }
            Info();
        }
        void ShowRow(Transform parent,int index,float x,float y) {
            if(rows[index]==null) rows[index]=new Row(this,parent,index);
            var card=(RectTransform)rows[index].Card.transform;
            if(card.parent!=parent) card.SetParent(parent,false);
            card.anchoredPosition=new Vector2(x,-y);
            rows[index].Card.SetActive(true);
        }
        void Commit() {
            CommitQuality();
            foreach(var r in rows) if(r!=null && r.Editing) r.Commit();
            if(matches==null && !adjustedOnly && list!=null && list.isActiveAndEnabled)
                nav.Active.Scroll=Mathf.Clamp01(list.verticalNormalizedPosition);
        }
        ConfirmView Confirmation {
            get { return confirm??(confirm=new ConfirmView(ui,panel)); }
        }
        void LateUpdate() {
            if(!refilter || Input.GetMouseButton(0)) return;
            refilter=false;
            if(adjustedOnly) ShowPage();
        }
        void RequestReset() {
            Commit();
            if(matches!=null || Store.Invalid) { Info("请清空搜索并检查配置文件后再还原。"); return; }
            bool section=nav==quality;
            string category=nav.Active.Name;
            Confirmation.ShowReset(category,delegate { ResetSection(section,category); });
        }
        void ResetMenu() {
            Commit();
            if(Store.Invalid) { Info("配置异常，请先检查设置文件。"); return; }
            Confirmation.Choose(delegate(bool? target) { ResetSection(target,null); });
        }
        void ResetSection(bool? section,string category) {
            try { session.Reset(section,category); }
            catch(Exception e) { Report("还原失败，请检查设置文件。",e); return; }
            for(int i=0;i<rows.Length;i++) {
                var o=Option.All[i];
                if(rows[i]!=null && (!section.HasValue || o.IsQuality==section.Value) &&
                   (category==null || o.Category==category)) rows[i].Restore(true);
            }
            ShowPage();
            string label=category??(!section.HasValue?"所有设置":section.Value?Option.QualityTitle:Option.DataTitle);
            Info("「"+label+"」已还原。"+(session.Dirty?"点「保存设置」保存全部修改。":"与上次保存的设置一致。"),true);
        }
        void Save() {
            Commit();
            try {
                session.Save();
                Info("设置已保存。"+(Entry.Conflict?"请停用 BetterOXY 并重启游戏。":draft.Same(Entry.Running)?"当前已生效。":"关闭设置后可选择重启游戏。"),true);
            } catch(Exception e) { Report("未能保存。请检查配置文件权限和游戏日志。",e); }
        }
        void Cancel() {
            Commit();
            bool changed=session.Dirty;
            session.Revert();
            RefreshQuality();
            foreach(Row row in rows) if(row!=null) row.Restore(false);
            if(adjustedOnly) ShowPage();
            if(changed) Info("已撤销本次修改，恢复到上次保存的设置。",true);
            else Info();
        }
        void RequestClose() {
            Commit();
            if(session.Dirty) Confirmation.ShowClose(FinishClose);
            else FinishClose();
        }
        void FinishClose() {
            bool prompt=session.NeedsRestartPrompt;
            var parent=menu;
            Deactivate();
            if(prompt && !NativeUI.Restart(parent))
                UnityEngine.Debug.LogWarning("[OxygenOptional] Changes saved. Restart the game to apply them.");
        }
        void Report(string tip,Exception e) {
            UnityEngine.Debug.LogWarning("[OxygenOptional] "+tip+" "+e);
            Info(tip);
        }
        void Info(string tip=null,bool success=false) {
            foreach(var card in buildings.Values) card.UpdateCount(draft);
            bool dirty=session.Dirty;
            count.color=adjustedOnly?Controls.Success:Controls.Label;
            int visibleAdjusted=draft.AdjustedCount;
            if(draft.Get("StationOrders")==1 && draft.Get("StationInventory")==1) visibleAdjusted--;
            foreach(var o in unavailable) if(draft.Changed(o)) visibleAdjusted--;
            string caption="已调整 "+visibleAdjusted+" 项";
            if(count.text!=caption) {
                count.text=caption;
                count.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                    Mathf.Min(125,Mathf.Ceil(count.preferredWidth)));
            }
            unsaved.gameObject.SetActive(dirty);
            save.interactable=dirty || Store.Invalid;
            if(tip==null) {
                if(Entry.Conflict) tip="检测到 BetterOXY 同时运行。请停用旧版并重启，数值更改和变异种子才会生效。";
                else if(Store.Invalid) tip="配置异常，已使用原版数值。重新保存会保留上一个文件的备份。";
                else if(!dirty && !draft.Same(Entry.Running)) tip="设置已保存。重启游戏后生效。";
            }
            message.color=success?Controls.Success:tip!=null?Controls.Tip:Controls.Light;
            message.text=tip??(adjustedOnly?"只看已调整项。切换分类查看，点击右上角退出筛选。":matches!=null?"找到 "+QualityMatchCount(matches)+" 项。清空搜索可返回原分类。":
                nav==quality?"切换功能后，保存并重启游戏生效。":
                "拖动或输入数值，取消勾选可停用。保存并重启生效。");
        }

        // Use the same open state in both sections. The inset is behind the
        // controls so the full header and the guide keep their own hit areas.
        sealed class FoldStyle {
            static readonly Color OpenEdge=Controls.RGB(194,112,153);
            static readonly Color OpenHeading=Controls.RGB(88,55,79);
            readonly Image border,header,button;
            readonly TextMeshProUGUI title;
            readonly RectTransform arrow;
            internal bool IsOpen { get { return header.enabled; } }
            internal FoldStyle(Image face,int height,Image button,TextMeshProUGUI title,RectTransform arrow) {
                this.button=button;
                this.title=title;
                this.arrow=arrow;
                border=face.transform.parent.GetComponent<Image>();
                header=Controls.Box(face.transform,"ExpandedHeader",0,0,708,height-2,OpenHeading);
                Controls.SettingsCorners(header,2);
            }
            internal void SetOpen(bool open) {
                header.enabled=open;
                border.color=open?OpenEdge:Controls.Black;
                title.color=open?Controls.White:Controls.Title;
                button.color=open?Controls.Rose:Controls.Neutral;
                arrow.localRotation=open?Quaternion.Euler(0,0,180):Quaternion.identity;
            }
        }

        sealed class BuildingCard {
            internal readonly RectTransform Root;
            internal int Count { get; private set; }
            readonly RectTransform fold;
            readonly FoldStyle style;
            readonly TextMeshProUGUI summary;
            IList<int> items;
            int start, lastAdjusted;

            internal BuildingCard(OptionsWindow owner,Transform parent,Option o) {
                var ui=owner.ui;
                var background=Controls.Panel(parent,"Building-"+o.GroupId,0,0,712,OptionLayout.BuildingHeader,Controls.Tile);
                Root=(RectTransform)background.transform.parent;
                int textX=Row.Icon(Root,o.Icon,16,7,38)?66:18;
                var title=ui.Text(Root,o.BuildingTitle,textX,1,375,50,20,Controls.Title,true);
                if(o.ExpansionOnly && !DlcManager.IsExpansion1Active())
                    ui.Text(Root,"需启用「眼冒金星！」扩展包",370,1,276,50,15,Controls.Secondary,false,TextAlignmentOptions.Right);
                else if(!o.IsQuality)
                    summary=ui.Text(Root,"",450,1,196,50,15,Controls.Secondary,false,TextAlignmentOptions.Right);
                if(o.IsQuality) return;

                // Make the whole title easy to hit. Only the small arrow gets a button face.
                fold=Controls.Rect(Root,"Fold",0,0,712,OptionLayout.BuildingHeader);
                Controls.Paint(fold,Color.clear,false,true).raycastTarget=true;
                var face=Controls.Panel(fold,"ArrowButton",660,9,36,34,Controls.Neutral);
                var arrow=Controls.Rect(fold,"Chevron",678,26,0,0);
                style=new FoldStyle(background,OptionLayout.BuildingHeader,face,title,arrow);
                Controls.Line(arrow,-3.5f,0,11,2,-45,Controls.Label);
                Controls.Line(arrow, 3.5f,0,11,2, 45,Controls.Label);
                var button=fold.gameObject.AddComponent<Button>();
                Controls.FocusStyle(button,face);
                NativeUI.Click(button);
                button.onClick.AddListener(delegate { owner.ToggleCard(o.GroupId); });
            }
            internal int Show(IList<int> ordered,int slot,int count,CardFolds folds) {
                Count=count;
                if(fold==null) return count;
                fold.gameObject.SetActive(folds!=null);
                if(summary!=null) summary.gameObject.SetActive(folds!=null);
                // In search and filtered views rows are always visible and
                // the heading no longer acts as a fold button.
                bool open=folds!=null && !folds.Closed(GroupId(ordered[slot]));
                style.SetOpen(open);
                if(folds==null) return count;
                items=ordered;
                start=slot;
                lastAdjusted=-1;
                return open?Count:0;
            }
            internal void UpdateCount(Settings settings) {
                if(summary==null || !summary.gameObject.activeSelf || !Root.gameObject.activeSelf) return;
                int adjusted=0;
                for(int i=start;i<start+Count;i++)
                    if(settings.Changed(Option.All[items[i]])) adjusted++;
                if(adjusted==lastAdjusted) return;
                lastAdjusted=adjusted;
                summary.color=adjusted>0?Controls.Success:style.IsOpen?Controls.Label:Controls.Secondary;
                summary.text=adjusted>0?"已调整 "+adjusted+" / "+Count+" 项":Count+" 项";
            }
        }

        sealed class Row {
            internal readonly GameObject Card;
            readonly OptionsWindow owner;
            readonly int index;
            readonly Option o;
            readonly Button check, unit;
            readonly SectionView.FeatureSwitch bypass;
            readonly Button gasChoice;
            readonly TextMeshProUGUI gasLabel;
            readonly CanvasGroup amount;
            readonly int[] rememberedChildren;
            readonly RectTransform tick;
            readonly TMP_InputField input;
            readonly TextMeshProUGUI left,right,stock,help;
            readonly OptionSlider slider;
            Coroutine glide;
            readonly Image fill;
            readonly bool inactive;
            bool updating,alt;
            int remembered;
            bool Bypassed { get { return bypass!=null && owner.draft.Get(o.Children[0])==1; } }
            int SelectedGas { get { return Math.Max(1,owner.draft.Get("DreamGasType")); } }
            internal bool Editing { get { return input!=null && input.isFocused; } }
            internal Row(OptionsWindow window,Transform parent,int i) {
                owner=window; index=i; o=Option.All[i]; var ui=owner.ui;
                inactive=o.ExpansionOnly && !DlcManager.IsExpansion1Active();
                int height=OptionLayout.RowHeight(o.GroupId);
                Transform card=Controls.Rect(parent,"Row"+i,0,0,712,height);
                Card=card.gameObject;
                // Use the same two columns for a single parameter and every child
                // of a multi-parameter card. Titles and icons live in the header.
                int center=(height-8)/2;
                Controls.Box(card,"Parameter",8,0,696,height-8,Controls.Card);
                Controls.Line(card,210,center,1,height-38,0,Controls.Divider);
                check=ui.Button(card,"Toggle","",24,center-13,26,26,Controls.Rose,Toggle,tone:ButtonTone.Toggle);
                tick=Controls.Rect(check.transform,"Tick",0,0,26,26);
                Controls.Line(tick,10,15,9,3,-51,Controls.Label); Controls.Line(tick,16,13,15,3,57,Controls.Label);
                var name=ui.Text(card,o.Parameter,62,center-29,141,31,18,Controls.Title,true);
                name.enableAutoSizing=true; name.fontSizeMin=14; name.fontSizeMax=18;
                name.overflowMode=TextOverflowModes.Ellipsis;
                stock=ui.Text(card,"",62,center+2,141,24,14,Controls.Secondary);
                stock.enableAutoSizing=true; stock.fontSizeMin=11; stock.fontSizeMax=14;
                stock.overflowMode=TextOverflowModes.Ellipsis;
                if(!o.IsQuality && !inactive) {
                    stock.raycastTarget=true;
                    var reset=stock.gameObject.AddComponent<Button>();
                    Controls.FocusStyle(reset,stock);
                    reset.onClick.AddListener(RestoreStock);
                }
                if(o.Children!=null) {
                    rememberedChildren=new int[o.Children.Length];
                    bypass=new SectionView.FeatureSwitch(ui,card,ToggleBypass,false,o.Children[0].Parameter);
                    if(o.Key=="DreamGasRateG") {
                        gasChoice=ui.Button(card,"ChooseGas"," ",279,9,181,36,Controls.Neutral,ChooseGas);
                        gasLabel=gasChoice.GetComponentInChildren<TextMeshProUGUI>(true);
                        gasLabel.margin=new Vector4(4,0,24,0);
                        Controls.Line(gasChoice.transform,158,18,10,2,-45,Controls.Label);
                        Controls.Line(gasChoice.transform,165,18,10,2,45,Controls.Label);
                    } else ui.Text(card,"启动需要 25 本",279,9,181,36,16,Controls.Light,true,TextAlignmentOptions.Center);
                    card=Controls.Rect(card,"Amount",0,height-OptionLayout.BuildingRow,712,OptionLayout.BuildingRow);
                    amount=card.gameObject.AddComponent<CanvasGroup>();
                }
                if(o.IsToggle) {
                    unit=ui.Button(card,"State","开关",326,14,254,38,Controls.Rose,Toggle,tone:ButtonTone.Toggle);
                } else {
                    const int start=279, width=348, top=6, track=43;
                    const int fieldWidth=145, plusX=start+48+fieldWidth;
                    const int unitWidth=start+width-(plusX+42);
                    var minus=ui.Button(card,"Minus","",start,top,36,36,Controls.Neutral,delegate{ Step(-1); });
                    Controls.Line(minus.transform,18,18,14,2,0,Controls.Label);
                    input=ui.Number(card,start+42,top,fieldWidth);
                    input.onValueChanged.AddListener(delegate(string value) {
                        if(!updating && owner.save!=null) owner.save.interactable=true;
                    });
                    input.onEndEdit.AddListener(delegate(string value){ if(!updating) Submit(value); });
                    var plus=ui.Button(card,"Plus","",plusX,top,36,36,Controls.Neutral,delegate{ Step(1); });
                    Controls.Line(plus.transform,18,18,14,2,0,Controls.Label);
                    Controls.Line(plus.transform,18,18,2,14,0,Controls.Label);
                    if(o.Alt!=null) {
                        unit=ui.Button(card,"Unit",o.Unit,plusX+42,top,unitWidth,36,Controls.Rose,
                            delegate { alt=!alt; Refresh(false); },15);
                    } else ui.Text(card,o.Unit,plusX+42,top,unitWidth,36,16,Controls.Light,true,TextAlignmentOptions.Center);
                    slider=Controls.Track(card,start,track,width,out fill,grayWhenDisabled:bypass!=null);
                    slider.onValueChanged.AddListener(delegate(float f) {
                        if(updating || inactive) return;
                        Set(o.At(f),true);
                    });
                    slider.Released=delegate { slider.SetValueWithoutNotify(o.Position(Value)); };
                    left=ui.Text(card,"",214,track-2,64,36,14,Controls.Secondary,true,TextAlignmentOptions.Center);
                    right=ui.Text(card,"",631,track-2,64,36,14,Controls.Secondary,true,TextAlignmentOptions.Center);
                    if(inactive) { minus.interactable=plus.interactable=slider.interactable=input.interactable=false; }
                }
                help=ui.Text(Card.transform,o.Help,218,height-OptionLayout.BuildingRow+(o.IsToggle?56:70),474,22,14,Controls.Light,false,TextAlignmentOptions.Center);
                help.enableAutoSizing=true; help.fontSizeMin=12; help.fontSizeMax=14;
                help.overflowMode=TextOverflowModes.Ellipsis;
                if(inactive) check.interactable=false;
                if(inactive && unit!=null) unit.interactable=false;
                Refresh(true);
            }
            internal static bool Icon(Transform card,string id,int x,int y,int size) {
                if(string.IsNullOrEmpty(id)) return false;
                var tile=Controls.Panel(card,"Tile",x,y,size,size,Controls.Tile).transform.parent;
                if(QualityIcons.Place(tile,id,0,0,size)) return true;
                tile.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(tile.gameObject);
                return false;
            }
            int Value { get { return owner.draft.GetOrStock(o); } }
            bool Enabled { get { return o.Children==null?Value!=o.Stock:owner.draft.Changed(o); } }
            void ChooseGas() {
                if(Bypassed) return;
                owner.Commit();
                if(owner.gases==null) owner.gases=new GasPicker(owner.ui,owner.panel);
                owner.gases.Show(SelectedGas,delegate(int n) {
                    owner.draft.Set("DreamGasType",n);
                    Set(Value,false);
                });
            }
            void ToggleBypass() {
                bool on=!Bypassed;
                owner.draft.Set(o.Children[0],on?1:0);
                Set(Value,false);
                NativeUI.PlayToggle(on);
            }
            void RestoreStock() {
                // Finish any pending edit before deciding whether to uncheck.
                // A second click must never re-enable the remembered value.
                if(inactive) return;
                if(Editing) Commit();
                if(Enabled) Toggle();
            }
            void Toggle() {
                bool enable=!Enabled;
                if(o.Children!=null) for(int i=0;i<o.Children.Length;i++)
                    owner.draft.Set(o.Children[i],enable?rememberedChildren[i]:o.Children[i].Stock);
                Set(enable?remembered:o.Stock,false);
                NativeUI.PlayToggle(o.Stock==1?!enable:enable);
            }
            void Step(int delta) {
                int n=o.Clamp(Value+delta*o.Step);
                if(n==Value) return;
                Set(n,false);
            }
            void Set(int n,bool sliding) {
                if(inactive) return;
                owner.draft.Set(index,n);
                if(Enabled) {
                    remembered=n;
                    if(o.Children!=null) for(int i=0;i<o.Children.Length;i++)
                        rememberedChildren[i]=owner.draft.Get(o.Children[i]);
                }
                Refresh(false,sliding); owner.Info();
                if(owner.adjustedOnly && !owner.draft.Changed(o)) owner.refilter=true;
            }
            internal void Commit() { if(input!=null) input.DeactivateInputField(); }
            internal void Restore(bool defaults) {
                float start=slider==null?0:slider.value;
                if(defaults) alt=false;
                Refresh(true);
                if(slider!=null && Card.activeInHierarchy && !Mathf.Approximately(start,slider.value))
                    glide=owner.StartCoroutine(GlideTo(start,slider.value));
            }
            // Move the visible handle only. Undo never generates changes or drag sounds.
            System.Collections.IEnumerator GlideTo(float start,float target) {
                float begin=Time.unscaledTime;
                while(Time.unscaledTime-begin<.22f) {
                    float t=(Time.unscaledTime-begin)/.22f;
                    slider.SetValueWithoutNotify(Mathf.Lerp(start,target,t*(2-t)));
                    yield return null;
                }
                slider.SetValueWithoutNotify(target);
                glide=null;
            }
            void Submit(string value) {
                int n;
                if(o.Parse(value,alt,out n)) { Set(n,false); return; }
                Refresh(false);
                owner.Info("请输入 "+o.Format(o.Min,alt)+" 到 "+o.Format(o.Max,alt)+" "+(alt?o.Alt:o.Unit)+" 之间的数值，已保留原值。");
            }
            internal void Refresh(bool reset,bool sliding=false) {
                if(glide!=null) { owner.StopCoroutine(glide); glide=null; }
                updating=true;
                try {
                    int n=Value; bool enabled=Enabled;
                    if(reset) {
                        remembered=enabled?n:o.Example;
                        if(o.Children!=null) for(int i=0;i<o.Children.Length;i++)
                            rememberedChildren[i]=owner.draft.Get(o.Children[i]);
                    }
                    tick.gameObject.SetActive(enabled);
                    check.image.color=enabled?Controls.Rose:Controls.Inset;
                    check.GetComponent<Image>().color=enabled?Controls.Black:Controls.Edge;
                    if(o.IsToggle) {
                        stock.text="原版   关闭";
                        unit.targetGraphic.color=enabled?Controls.Mint:Controls.Neutral;
                        unit.GetComponentInChildren<TextMeshProUGUI>(true).text=enabled?"已开启":"已关闭";
                        return;
                    }
                    string suffix=alt?o.Alt:o.Unit;
                    bool modDefault=o.Key=="MutantSeedChancePercent" || o.Key=="SuitReturnSeconds";
                    stock.text=(o.Key=="JoyPercent"?"原版约   ":modDefault?"默认   ":"原版   ")+o.Format(o.Stock,alt)+" "+suffix;
                    if(bypass!=null) {
                        bool off=Bypassed;
                        bypass.Set(off);
                        amount.interactable=amount.blocksRaycasts=!off;
                        help.color=off?Controls.Success:Controls.Light;
                        help.text=off?"已保留日志，运行期间不再扣除":o.Help;
                        if(gasChoice!=null) {
                            stock.text="原版   氧气 "+o.Format(o.Stock,alt)+" "+suffix;
                            gasChoice.interactable=!off;
                            gasLabel.text=Option.GasName(SelectedGas);
                            gasLabel.color=off?Controls.Secondary:Controls.Label;
                            if(off) help.text="无需连接进气管，已保留气体和流量设置";
                            else if(ProductionDream.AvailableGas(SelectedGas)==null) {
                                help.text="当前游戏没有这种气体，将使用氧气。点击上方选择其他气体";
                                help.color=Controls.Tip;
                            }
                        }
                    }
                    if(!inactive) {

                        if(o.Key=="MiningPercent") help.text=Option.MiningHint(n);
                        if(o.Key=="CoolingKDTU") help.text="总制冷量包含自身 64 kDTU/s，另为环境制冷 "+(n-64)+" kDTU/s";
                        if(o.Key=="WheelW") help.text="持续跑动 1 周期可发电 "+(n*.6m).ToString("0.#")+" kJ";
                        if(o.Key=="ReservoirKg") help.text="储液与进液上限同步设为 "+o.Format(n,!alt)+" "+(alt?o.Unit:o.Alt);
                        if(o.Key=="BatteryKJ") help.text="满电可为 1 kW 负载供电 "+n+" 秒，未计入自放电";
                        if(o.Key=="BatteryLossJPerCycle") help.text=n==0?"已关闭自放电，电池舱闲置时不损失电量":"自然损耗 "+o.Format(n,!alt)+" "+(alt?o.Unit:o.Alt)+"，填 0 可关闭损耗";
                    }
                    if(unit!=null) unit.GetComponentInChildren<TextMeshProUGUI>(true).text=suffix+"  ⇄";
                    left.text=o.Format(o.Min,alt); right.text=o.Format(o.Max,alt);
                    input.SetTextWithoutNotify(o.Format(n,alt));
                    if(!sliding || n==o.Min || n==o.Max) slider.SetValueWithoutNotify(o.Position(n));
                    fill.color=n!=o.Stock?Controls.Adjusted:Controls.Original;
                } finally { updating=false; }
            }
        }
    }
}

