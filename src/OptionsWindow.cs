using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace OxygenOptional {
    public sealed partial class OptionsWindow : KScreen {
        const int W=922, H=770, firstRow=171, ListHeight=523, Column=175;
        static OptionsWindow instance;
        Controls ui;
        TMP_FontAsset menuFont;
        RectTransform panel;
        TextMeshProUGUI message,listTitle;
        Button save,foldAll,undo;
        bool refilter;
        TextMeshProUGUI foldAllText;
        Button dataSwitch,qualitySwitch;
        CategoryNavigation data,quality,nav,resultSection;
        Button[] tabs;
        ScrollRect list;
        TMP_InputField search;
        GameObject clearSearch,noMatches;
        List<int> matches,allRows;
        QualityGuide guide;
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
            BuildWindow(menu,font,null);
        }
        static void BuildWindow(ModsScreen menu,TMP_FontAsset font,OptionsWindow previous) {
            var rt=Controls.Rect(menu.transform.parent,"OO-Window",0,0,0,0);
            rt.gameObject.SetActive(false);
            try {
                Controls.Stretch(rt);
                Controls.Paint(rt,new Color(.032f,.041f,.075f,.68f),false,true).raycastTarget=true;
                instance=rt.gameObject.AddComponent<OptionsWindow>();
                instance.menu=menu;
                instance.activateOnSpawn=false; instance.fadeIn=false; instance.ConsumeMouseScroll=true;
                instance.Create(font,previous);
                instance.Activate();
                instance.Fit();
            } catch {
                if(instance!=null && instance.IsActive()) instance.Deactivate();
                else UnityEngine.Object.Destroy(rt.gameObject);
                instance=previous;
                if(previous!=null) MenuText.Configure(previous.preferences.Language);
                throw;
            }
        }
        public override bool IsModal() { return true; }
        public override float GetSortKey() { return MODAL_SCREEN_SORT_KEY+1; }
        public override void OnKeyDown(KButtonEvent e) {
            if(!e.Consumed && e.TryConsume(global::Action.Escape)) {
                if(EditingPreferences) { ClosePreferences(); return; }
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
                    guide.Back();
                    e.Consumed=true;
                    return;
                }
                bool editing=QualityEditing();
                foreach(Row r in rows) if(r!=null && r.Editing) { editing=true; break; }
                if(!editing) {
                    if(search!=null && (search.isFocused || search.text.Length>0)) ClearSearch();
                    else if(Filtering) SetFilter(0);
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
        void Create(TMP_FontAsset font,OptionsWindow previous) {
            preferences=MenuPreferences.Load();
            MenuText.Configure(preferences.Language);
            menuFont=font;
            ui=new Controls(font,true);
            if(previous==null) {
                session=new OptionsSession(Entry.Running);
                data=CategoryNavigation.ForSection(false,Entry.Available);
                OrderGroups(Categories.Power,"ManualGenerator","Wire","WireRefined","WireRubber","HighWattageWire",
                    "WireRefinedHighWattage","Battery","BatteryMedium","BatterySmart","BatteryModule",
                    "PowerTransformerSmall","PowerTransformer");
                OrderGroups(Categories.Resources,"MiningPercent");
                quality=CategoryNavigation.ForSection(true,Entry.Available);
                nav=quality;
            } else {
                session=previous.session;
                data=previous.data; quality=previous.quality; nav=previous.nav;
                invalidInput=previous.invalidInput; invalidTip=previous.invalidTip;
                filter=previous.filter; matches=previous.matches; origin=previous.origin;
                resultCategory=previous.resultCategory; resultSection=previous.resultSection;
                resultsView=previous.resultsView;
                foreach(var pair in previous.localViews) localViews.Add(pair.Key,pair.Value);
            }
            var available=new List<int>();
            for(int i=0;i<Option.All.Length;i++) {
                var o=Option.All[i];
                if(Entry.Available(o)) available.Add(i);
                else if(o.Parent==null && o.Key!="StationInventory") unavailableRows.Add(o);
            }
            allRows=OptionLayout.DisplayRows(available);
            panel=Controls.Rect(transform,"Settings",0,0,W,H);
            panel.anchorMin=panel.anchorMax=panel.pivot=Vector2.one*.5f;
            panel.anchoredPosition=Vector2.zero;
            Controls.Box(panel,"Shadow",0,7,W,H,new Color(.035f,.045f,.075f,.75f));
            Controls.Panel(panel,"Frame",0,0,W,H,Controls.Slate,3);
            Controls.Box(panel,"Heading",3,3,W-6,50,Controls.Heading);
            Controls.Line(panel,W/2,54,W-6,2,0,Controls.Black);
            SectionView.Brand(ui,panel);
            var prefs=ui.Button(panel,"InterfaceOptions","",W-222,10,157,36,Controls.Neutral,OpenPreferences);
            MenuGlyphs.Icon(prefs.transform,"设置",11,7,22);
            ui.Text(prefs.transform,"模组设置",41,0,112,36,16,Controls.Title,true);
            CloseButton(panel,W-53,10,RequestClose);
            Controls.Box(panel,"Toolbar",3,55,W-6,66,Controls.Tile);
            qualitySwitch=SectionView.Tab(ui,panel,true,delegate { SwitchTo(quality); });
            dataSwitch=SectionView.Tab(ui,panel,false,delegate { SwitchTo(data); });
            BuildSearch();
            if(previous!=null) {
                search.SetTextWithoutNotify(previous.search.text);
                clearSearch.SetActive(search.text.Length>0);
            }
            BuildFilters();
            Controls.Line(panel,W/2,122,W-6,2,0,Controls.Black);
            BuildNavigation();
            BuildList();
            Controls.Box(panel,"Footer",3,707,W-6,60,Controls.Footer);
            Controls.Line(panel,W/2,706,W-6,2,0,Controls.Black);
            ui.Button(panel,"Reset","恢复默认",16,717,126,39,Controls.Neutral,ResetMenu);
            BuildPendingLink();
            message=FitLabel(ui.Text(panel,"",158,710,435,52,15,Controls.Light));
            undo=ui.Button(panel,"Cancel","撤销本次修改",603,717,139,39,Controls.Neutral,RequestUndo);
            save=ui.Button(panel,"Save","保存设置",751,717,155,39,Controls.Rose,Save,18);
            ShowPage(previous==null?0:previous.list.content.anchoredPosition.y);
        }
        void CloseButton(Transform root,int x,int y,System.Action click) {
            ui.Button(root,"Close","×",x,y,38,36,Controls.Neutral,click,27);
        }
        void BuildSearch() {
            var tab=(RectTransform)dataSwitch.transform;
            float top=-tab.anchoredPosition.y, height=tab.sizeDelta.y;
            search=ui.Search(panel,332,top,411,height);
            ((TMP_Text)search.placeholder).text=MenuText.T("搜索全部设置 · 支持拼音");
            var clear=Controls.Rect(panel,"ClearSearch",713,top+(height-28)*.5f,28,28);
            Controls.Paint(clear,Color.clear,false,true).raycastTarget=true;
            var button=clear.gameObject.AddComponent<Button>();
            NativeUI.Click(button);
            Controls.FocusStyle(button,clear.GetComponent<Image>());
            ui.Text(clear,"×",0,0,28,28,20,Controls.Light,true,TextAlignmentOptions.Center);
            button.onClick.AddListener(ClearSearch);
            clearSearch=clear.gameObject;
            clearSearch.SetActive(false);
            noMatches=ui.Text(panel,"没有匹配的设置，试试其他关键词。",Column+16,firstRow,712,ListHeight,18,
                Controls.Secondary,false,TextAlignmentOptions.Center).gameObject;
            search.onValueChanged.AddListener(delegate(string query) {
                Commit();
                clearSearch.SetActive(query.Length>0);
                matches=string.IsNullOrWhiteSpace(query)?null:OptionLayout.DisplayRows(OptionSearch.Find(query),true);
                if(matches!=null) matches.RemoveAll(i=>!Entry.Available(Option.All[i]));
                NewResults(null,null);
            });
        }
        void ClearSearch() {
            search.DeactivateInputField();
            search.text="";
        }
        void ViewGuide(string key) {
            Commit();
            if(guide==null) guide=new QualityGuide(ui,panel);
            guide.Show(key,draft,delegate(int night,int glare) {
                draft.Set("NightLightPercent",night);
                draft.Set("LampGlarePercent",glare);
                RefreshQuality();
                if(Filtering) refilter=true;
                Info();
            });
        }
        void EditLiquids() {
            Commit();
            if(liquids==null) liquids=new LiquidPicker(ui,panel);
            liquids.Show(draft,delegate {
                RefreshQuality();
                if(Filtering) refilter=true;
                Info();
            });
        }
        static bool Compact(int index) {
            var o=Option.All[index];
            return o.IsQuality && o.IsToggle;
        }
        static string GroupId(int index) { return Option.All[index].GroupId; }
        // The row coordinates stay local to the original 744-unit content column.
        void BuildList() {
            var viewport=Controls.Rect(panel,"OptionsList",Column,firstRow,744,ListHeight);
            Controls.Paint(viewport,Color.clear,false,true).raycastTarget=true;
            viewport.gameObject.AddComponent<RectMask2D>();
            var content=Controls.Rect(viewport,"Rows",0,0,744,ListHeight);
            // Keep the whole track clickable. The inset channel defines the
            // thumb's travel, including its end stops at the top and bottom.
            const int barWidth=13;
            var track=Controls.Rect(viewport,"ScrollTrack",744-barWidth,0,barWidth,ListHeight);
            var rim=Controls.Paint(track,Controls.RGB(18,21,32));
            Controls.SettingsCorners(rim,4);
            rim.raycastTarget=true;
            var channel=Controls.Box(track,"Channel",0,0,0,0,Controls.RGB(39,43,57));
            Controls.Stretch(channel.rectTransform,1.5f);
            Controls.SettingsCorners(channel,3);
            var handle=Controls.Box(channel.transform,"Handle",0,0,0,0,Controls.RGB(205,205,205));
            Controls.Stretch(handle.rectTransform);
            Controls.SettingsCorners(handle,3);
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
            list.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.AutoHide;
        }
        RectTransform ranchNote;
        // These creatures have neither a regular diet nor alternate
        // offspring. Include them without manufacturing a saved setting.
        int RanchNote(bool show) {
            if(!show) {
                if(ranchNote!=null) ranchNote.gameObject.SetActive(false);
                return 0;
            }
            if(ranchNote==null) {
                ranchNote=Controls.Rect(list.content,"OtherCritters",16,0,712,93);
                Controls.Box(ranchNote,"Background",0,0,712,93,Controls.Card);
                ui.Text(ranchNote,MenuText.English?"No adjustable diet or offspring variants":"以下动物没有可调的食谱或后代变种",16,4,680,31,16,Controls.Light,true);
                int x=16, width=680/RanchCatalog.OtherIds.Length;
                foreach(var id in RanchCatalog.OtherIds) {
                    if(Assets.TryGetPrefab(new Tag(id))==null) continue;
                    if(!Row.Icon(ranchNote,id,x,39,40)) {
                        var tile=Controls.Panel(ranchNote,"Symbol",x,39,40,40,Controls.Tile).transform.parent;
                        MenuGlyphs.Icon(tile,"畜牧",7,7,26).color=Controls.Tip;
                    }
                    string name=RanchCatalog.OtherName(id,MenuText.English);
                    var label=ui.Text(ranchNote,name,x+46,39,width-50,40,15,Controls.Label);
                    label.enableAutoSizing=true; label.fontSizeMin=11; label.fontSizeMax=15;
                    x+=width;
                }
            }
            ranchNote.gameObject.SetActive(true);
            return 93+OptionLayout.Gap(false);
        }
        void ShowPage(float? scrollOffset=null) {
            FinishReveal();
            refilter=false;
            if(Reviewing && !session.Dirty) {
                RestoreOrigin();
                scrollOffset=null;
            }
            var visibleItems=SelectItems();
            var items=OptionLayout.Order(visibleItems,GroupId);
            items.RemoveAll(i=>Option.All[i].IsQuality);
            view.Begin();
            int qualityHeight=PrepareQuality(visibleItems);
            for(int i=0;i<items.Count;) {
                string id=GroupId(items[i]);
                if(id==null) { i++; continue; }
                RegisterFold(id);
                i+=OptionLayout.BuildingCount(items,i,GroupId);
            }
            noMatches.GetComponent<TextMeshProUGUI>().text=MenuText.T(matches!=null?"没有匹配的设置，试试其他关键词。":
                Reviewing?"当前范围没有未保存的修改。":"当前范围没有已调整的设置。");
            noMatches.SetActive(items.Count==0 && qualityHeight==0);
            RefreshBulkButton();
            int gap=items.Count>0 && qualityHeight>0?10:0;
            int related=ShowRelated(qualityHeight);
            int height=qualityHeight+related+gap+OptionLayout.VisibleHeight(items,Compact,GroupId,id=>!FoldOpen(id));
            int note=RanchNote(!InResults && nav==data && nav.Active.Name=="畜牧");
            if(note>0) ranchNote.anchoredPosition=new Vector2(16,-height-OptionLayout.Gap(false));
            height+=note;
            revealHeight=height;
            list.StopMovement();
            list.scrollSensitivity=qualityHeight>0?40:66;
            list.verticalScrollbar.gameObject.SetActive(height>ListHeight);
            list.content.sizeDelta=new Vector2(744,Mathf.Max(height,ListHeight));
            PositionList(scrollOffset??view.Scroll);

            // Reuse the same controls in search and category views, including unsaved values and units.
            foreach(Row row in rows) if(row!=null) row.Card.SetActive(false);
            foreach(var building in buildings.Values) building.Root.gameObject.SetActive(false);
            var parent=list.content;
            float y=0;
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
                int visibleRows=card.Show(items,slot,count,FoldOpen(id),InResults);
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
            FinishReveal();
            CommitQuality();
            foreach(var r in rows) if(r!=null && r.Editing) r.Commit();
            if(view!=null) view.Scroll=list.content.anchoredPosition.y;
        }
        ConfirmView Confirmation {
            get { return confirm??(confirm=new ConfirmView(ui,panel)); }
        }
        void LateUpdate() {
            if(!refilter || Input.GetMouseButton(0)) return;
            refilter=false;
            if(Filtering) ShowPage(list.content.anchoredPosition.y);
        }
        void RequestUndo() {
            Commit();
            if(session.Dirty) Confirmation.ShowUndo(PendingCount(),Cancel);
            else Info();
        }
        void ResetMenu() {
            Commit();
            if(Store.Invalid) { Info("配置异常，请先检查设置文件。"); return; }
            Confirmation.Choose(InResults?null:nav.Active.Name,nav==quality,ResetSection);
        }
        void ResetSection(bool? section,string category) {
            try { session.Reset(section,category); invalidInput=null; }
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
            if(invalidInput!=null) { invalidInput=null; Info("输入超出范围，已保留原值。请核对后再点保存。"); return; }
            try {
                session.Save();
                if(Reviewing) ShowPage();
                Info("设置已保存。"+(Entry.Conflict?"请停用 BetterOXY 并重启游戏。":draft.Same(Entry.Running)?"当前已生效。":"关闭设置后可选择重启游戏。"),true);
            } catch(Exception e) { Report("未能保存。请检查配置文件权限和游戏日志。",e); }
        }
        void Cancel() {
            Commit();
            bool changed=session.Dirty;
            session.Revert(); invalidInput=null;
            RefreshQuality();
            foreach(Row row in rows) if(row!=null) row.Restore(false);
            ShowPage(list.content.anchoredPosition.y);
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
        void ReportInvalid(Option option,string tip) {
            invalidInput=option;
            invalidTip=tip;
            Info();
        }
        void ClearInvalid(Option option) {
            if(invalidInput==option) invalidInput=null;
        }
        void Info(string tip=null,bool success=false) {
            foreach(var card in buildings.Values) card.UpdateCount(draft,Reviewing);
            UpdateCounts();
            bool dirty=session.Dirty;
            if(pendingFilter.gameObject.activeSelf!=dirty) {
                pendingFilter.gameObject.SetActive(dirty);
                message.rectTransform.anchoredPosition=new Vector2(dirty?215:158,-710);
                message.rectTransform.sizeDelta=new Vector2(dirty?378:435,52);
            }
            undo.interactable=dirty;
            save.interactable=dirty || Store.Invalid;
            if(tip==null) {
                if(invalidInput!=null) tip=invalidTip;
                else if(Entry.Conflict) tip="检测到 BetterOXY 同时运行。请停用旧版并重启。";
                else if(Store.Invalid) tip="配置异常，重新保存会保留原文件的备份。";
                else if(dirty) tip=PendingMessage();
                else if(!draft.Same(Entry.Running)) tip="设置已保存，重启游戏后生效。";
            }
            message.color=success?Controls.Success:tip!=null?Controls.Tip:Controls.Light;
            message.text=MenuText.T(dirty?"·  "+tip:tip??(InResults?"切换板块可缩小范围，再次点击可查看两个板块。":
                nav==quality?"保存设置并重启游戏后生效。":"点击原版数值可还原。保存并重启游戏后生效。"));
        }

        // Use the same open state in both sections. The inset is behind the
        // controls so the full header and the guide keep their own hit areas.
        sealed class FoldStyle {
            static readonly Color OpenEdge=Controls.RGB(194,112,153);
            static readonly Color OpenHeading=Controls.RGB(88,55,79);
            readonly Image border,face,header,button;
            readonly TextMeshProUGUI title;
            readonly RectTransform arrow;
            internal bool IsOpen { get { return header.enabled; } }
            internal FoldStyle(Image face,int height,Image button,TextMeshProUGUI title,RectTransform arrow) {
                this.face=face;
                this.button=button;
                this.title=title;
                this.arrow=arrow;
                border=face.transform.parent.GetComponent<Image>();
                header=Controls.Box(face.transform,"ExpandedHeader",0,0,708,height-2,OpenHeading);
                Controls.SettingsCorners(header,2);
            }
            internal void SetOpen(bool open) {
                // A folded group has the same surface as a standalone setting.
                face.color=open?Controls.Tile:Controls.Card;
                header.enabled=open;
                border.color=open?OpenEdge:Controls.Black;
                title.color=open?Controls.White:Controls.Title;
                button.color=open?Controls.Rose:Controls.Neutral;
                arrow.localRotation=open?Quaternion.Euler(0,0,180):Quaternion.identity;
            }
        }

        static string ChangeCaption(int adjusted) {
            if(MenuText.English) return adjusted==0?"Default":adjusted+" changed";
            return adjusted==0?"未修改":"已修改 "+adjusted+" 项";
        }

        void SetRatios(int percent,string[] pair) {
            Commit();
            if(!(pair==null?Option.SetElectrolysis(draft,percent):Option.SetProportional(draft,pair,percent))) {
                Info(MenuText.English?"Outside the supported flow range.":"超出可调范围，已保留原配比。");
                return;
            }
            foreach(string key in pair??Option.ElectrolysisKeys) {
                var o=Option.ByKey(key);
                ClearInvalid(o);
                var row=rows[Array.IndexOf(Option.All,o)];
                if(row!=null) row.Refresh(true);
            }
            if(Filtering) refilter=true;
            if(pair!=null) Info(MenuText.English?"Updated both sizes of this cargo type.":"已按原版容量同时调整该类型的大小两种货舱。");
            else Info(MenuText.English?"Updated only water, oxygen and hydrogen.":"只调整水、氧、氢。功耗、产热、超压和排温不变。");
        }
        sealed class BuildingCard {
            internal readonly RectTransform Root;
            internal int Count { get; private set; }
            readonly RectTransform fold;
            readonly FoldStyle style;
            readonly TextMeshProUGUI summary,title;
            readonly RectTransform ratios;
            IList<int> items;
            int start, lastAdjusted, lastValue;
            bool hasChances,hasConversion;

            internal BuildingCard(OptionsWindow owner,Transform parent,Option o) {
                var ui=owner.ui;
                var background=Controls.Panel(parent,"Building-"+o.GroupId,0,0,712,OptionLayout.BuildingHeader,Controls.Tile);
                Root=(RectTransform)background.transform.parent;
                int textX=Row.Icon(Root,o.Icon,16,7,38)?66:18;
                title=FitLabel(ui.Text(Root,o.BuildingTitle,textX,1,300,50,19,Controls.Title,true),MenuText.English?11:14);
                if(o.ExpansionOnly && !DlcManager.IsExpansion1Active())
                    ui.Text(Root,"需启用「眼冒金星！」扩展包",370,1,276,50,15,Controls.Secondary,false,TextAlignmentOptions.Right);
                else if(!o.IsQuality)
                    summary=FitLabel(ui.Text(Root,"",368,1,278,50,15,Controls.Secondary,false,TextAlignmentOptions.Right));
                if(o.IsQuality) return;

                // Make the whole title easy to hit. Only the small arrow gets a button face.
                fold=Controls.Rect(Root,"Fold",0,0,712,OptionLayout.BuildingHeader);
                Controls.Paint(fold,Color.clear,false,true).raycastTarget=true;
                var face=Controls.Panel(fold,"ArrowButton",660,9,36,34,Controls.Neutral);
                var arrow=Controls.Rect(fold,"Chevron",678,26,0,0);
                style=new FoldStyle(background,OptionLayout.BuildingHeader,face,title,arrow);
                MenuGlyphs.Chevron(arrow);
                var button=fold.gameObject.AddComponent<Button>();
                Controls.FocusStyle(button,face);
                NativeUI.Click(button);
                button.onClick.AddListener(delegate { owner.ToggleFold(o.GroupId); });
                if(o.Category==Categories.Springs)
                    fold.gameObject.AddComponent<ToolTip>().SetSimpleTooltip(MenuText.T(Option.SpringTip));
                var pair=Option.CargoPair(o.BuildingId);
                if(o.BuildingId=="Electrolyzer" || (pair!=null && DlcManager.IsExpansion1Active())) {
                    ratios=Controls.Rect(Root,"MaterialRatios",244,0,296,52);
                    ui.Text(ratios,pair==null?(MenuText.English?"Scale":"原配比"):(MenuText.English?"Both sizes":"大小舱同步"),
                        0,0,pair==null?44:86,52,14,Controls.Light);
                    int x=pair==null?48:86;
                    foreach(int pct in pair==null?new[]{50,100,150,200,300,400}:new[]{50,100,200,500,1000}) {
                        int n=pct;
                        string text=(n/100m).ToString("0.#",System.Globalization.CultureInfo.InvariantCulture)+"x";
                        int width=text.Length>2?46:34;
                        ui.Button(ratios,"Ratio"+n,text,x,9,width,34,Controls.Neutral,delegate{owner.SetRatios(n,pair);},13);
                        x+=width+4;
                    }
                }
            }
            internal int Show(IList<int> ordered,int slot,int count,bool open,bool results) {
                Count=count;
                var o=Option.All[ordered[slot]];
                title.text=MenuText.T((results && !(open && ratios!=null)?o.Category+" · ":"")+o.BuildingTitle);
                if(fold==null) return count;
                style.SetOpen(open);
                if(ratios!=null) {
                    ratios.gameObject.SetActive(open);
                    title.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,open?170:300);
                    summary.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,open?102:278);
                    summary.rectTransform.anchoredPosition=new Vector2(open?544:368,summary.rectTransform.anchoredPosition.y);
                }
                items=ordered;
                start=slot;
                hasChances=hasConversion=false;
                if(o.Category=="畜牧") for(int i=slot;i<slot+count;i++) {
                    var line=Option.All[ordered[i]];
                    hasChances|=line.BirthTag!=null;
                    hasConversion|=line.IsConversion || line.Key=="HatchCoalPercent";
                }
                lastAdjusted=-1;
                return open?Count:0;
            }
            internal void UpdateCount(Settings settings,bool reviewing) {
                if(summary==null || !summary.gameObject.activeSelf || !Root.gameObject.activeSelf) return;
                int adjusted=0;
                for(int i=start;i<start+Count;i++)
                    if(settings.Changed(Option.All[items[i]])) adjusted++;
                var o=Option.All[items[start]];
                int value=settings.GetOrStock(o);
                if(adjusted==lastAdjusted && (Count!=1 || value==lastValue)) return;
                lastValue=value;
                lastAdjusted=adjusted;
                if(reviewing) {
                    summary.color=Controls.Tip;
                    if(style.IsOpen && Count==1 && !o.IsToggle && o.Children==null) {
                        int before=Store.Saved.GetOrStock(o);
                        summary.text=MenuText.T(o.Display(before)+"  →  "+o.Display(value));
                    } else summary.text=MenuText.T(Count+" 项未保存");
                    return;
                }
                summary.color=adjusted>0?Controls.Success:style.IsOpen?Controls.Label:Controls.Secondary;
                if(!style.IsOpen) summary.text=MenuText.T(ChangeCaption(adjusted));
                else if(Count==1 && !o.IsToggle && o.Children==null) {
                    var stock=o.Display(o.Stock);
                    summary.text=MenuText.T(adjusted>0?stock+"  →  "+o.Display(value):ratios!=null && style.IsOpen?stock:o.Parameter+"   "+stock);
                } else if(hasChances && adjusted==0 && Count>1) {
                    bool moo=o.BuildingId=="Moo" || o.BuildingId=="DieselMoo";
                    summary.text=MenuText.English?(moo?"Initial call chances":"Initial egg chances"):
                        (o.BirthTag==null?"食量 · ":"")+(hasConversion?"转化率 · ":"")+(moo?"初始召唤几率":"初始产蛋几率");
                } else if(MenuText.English && Count>1) {
                    summary.text=adjusted>0?adjusted+" / "+Count+" changed":Count+" settings";
                } else if(ratios!=null && Count>1) {
                    summary.text=adjusted>0?"已调 "+adjusted+" / "+Count+" 项":"共 "+Count+" 项";
                } else summary.text=MenuText.T(adjusted>0?"已调整 "+adjusted+" / "+Count+" 项":
                    Count>1?o.Parameter+" · "+Option.All[items[start+1]].Parameter+(Count>2?" 等 "+Count+" 项":""):o.Parameter);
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
            readonly TextMeshProUGUI left,right,stock,help,fixedUnit;
            Image restoreIcon;
            ToolTip restoreTip;
            readonly OptionSlider slider;
            Coroutine glide;
            readonly Image fill;
            readonly bool inactive;
            bool updating,alt;
            int[] chanceWeights;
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
                int center=(height-8)/2;
                Controls.Box(card,"Parameter",8,0,696,height-8,Controls.Card);
                // Geyser and offspring rows have their own picture. Keep the full label width
                // and the original layout when there is no sprite to display.
                int inset=Icon(card,o.ParameterIcon,60,center-22,44)?52:0;
                Controls.Line(card,210+inset,center,1,height-38,0,Controls.Divider);
                check=ui.Button(card,"Toggle","",24,center-13,26,26,Controls.Rose,Toggle,tone:ButtonTone.Toggle);
                tick=Controls.Rect(check.transform,"Tick",0,0,26,26);
                var sprite=Assets.GetSprite("iconCheckmark01") ?? Assets.GetSprite("check");
                if(sprite!=null) {
                    var mark=Controls.Paint(Controls.Rect(tick,"Checkmark",4,4,18,18),Controls.Label);
                    mark.sprite=sprite;
                    mark.preserveAspect=true;
                } else ui.Text(tick,"✓",0,0,26,26,18,Controls.Label,true,TextAlignmentOptions.Center);
                var name=ui.Text(card,o.Parameter,62+inset,center-29,141,31,18,Controls.Title,true);
                if(o.Category==Categories.Springs) {
                    name.raycastTarget=true;
                    name.gameObject.AddComponent<ToolTip>().SetSimpleTooltip(MenuText.T(Option.SpringTip));
                }
                name.enableAutoSizing=true; name.fontSizeMin=MenuText.English?11:14; name.fontSizeMax=18;
                if(MenuText.English && name.text.Length>22) {
                    name.textWrappingMode=TextWrappingModes.Normal;
                    name.fontSizeMax=13;
                }
                name.overflowMode=TextOverflowModes.Ellipsis;
                stock=ui.Text(card,"",62+inset,center+2,141,24,14,Controls.Secondary);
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
                        MenuGlyphs.Chevron(Controls.Rect(gasChoice.transform,"Chevron",161,18,0,0));
                    } else ui.Text(card,"启动需要 25 本",279,9,181,36,16,Controls.Light,true,TextAlignmentOptions.Center);
                    card=Controls.Rect(card,"Amount",0,height-OptionLayout.BuildingRow,712,OptionLayout.BuildingRow);
                    amount=card.gameObject.AddComponent<CanvasGroup>();
                }
                if(o.IsToggle) {
                    if(!inactive) owner.BindToggle(card,delegate { if(check.IsInteractable()) Toggle(); });
                    unit=ui.Button(card,"State","开关",326,14,254,38,Controls.Rose,Toggle,tone:ButtonTone.Toggle);
                } else {
                    int top=height==93?3:6,track=height==93?37:43;
                    int start=279+inset, width=348-inset;
                    int fieldWidth=145-inset/2, plusX=start+48+fieldWidth;
                    int unitWidth=start+width-(plusX+42);
                    var minus=ui.Button(card,"Minus","−",start,top,36,36,Controls.Neutral,delegate{ Step(-1); },22);
                    input=ui.Number(card,start+42,top,fieldWidth);
                    input.onValueChanged.AddListener(delegate(string value) {
                        if(!updating && owner.save!=null) owner.save.interactable=true;
                    });
                    input.onEndEdit.AddListener(delegate(string value){ if(!updating) Submit(value); });
                    var plus=ui.Button(card,"Plus","+",plusX,top,36,36,Controls.Neutral,delegate{ Step(1); },22);
                    if(o.Alt!=null) {
                        unit=ui.Button(card,"Unit",o.Unit,plusX+42,top,unitWidth,36,Controls.Neutral,
                            delegate { alt=!alt; Refresh(false); },15);
                    } else fixedUnit=ui.Text(card,o.Unit,plusX+42,top,unitWidth,36,16,Controls.Light,true,TextAlignmentOptions.Center);
                    slider=Controls.Track(card,start,track,width,out fill,grayWhenDisabled:bypass!=null);
                    slider.onValueChanged.AddListener(delegate(float f) {
                        if(updating || inactive) return;
                        Set(o.At(f),true);
                    });
                    slider.Released=delegate { chanceWeights=null; slider.SetValueWithoutNotify(o.Position(Value)); };
                    left=ui.Text(card,"",214+inset,track-2,64,36,14,Controls.Secondary,true,TextAlignmentOptions.Center);
                    right=ui.Text(card,"",631,track-2,64,36,14,Controls.Secondary,true,TextAlignmentOptions.Center);
                    if(inactive) { minus.interactable=plus.interactable=slider.interactable=input.interactable=false; }
                }
                help=ui.Text(Card.transform,o.Help,218+inset,height-OptionLayout.BuildingRow+(o.IsToggle?56:70),474-inset,22,14,Controls.Light,false,TextAlignmentOptions.Center);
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
            int Value { get { return o.BirthTag==null?owner.draft.GetOrStock(o):
                RanchCatalog.VisibleChance(owner.draft,o,Entry.Available); } }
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
                if(Enabled && o.BirthGroup!=null) {
                    foreach(var chance in o.BirthGroup) owner.draft.Set(chance,chance.Stock);
                    Set(o.Stock,false);
                    NativeUI.PlayToggle(false);
                } else if(Enabled) Toggle();
            }
            void Toggle() {
                bool enable=!Enabled;
                if(o.Children!=null) for(int i=0;i<o.Children.Length;i++)
                    owner.draft.Set(o.Children[i],enable?rememberedChildren[i]:o.Children[i].Stock);
                Set(enable?remembered:o.Stock,false);
                NativeUI.PlayToggle(o.Stock==1?!enable:enable);
            }
            void Step(int delta) {
                int n=o.StepValue(Value,delta);
                if(n==Value) return;
                Set(n,false);
            }
            void Set(int n,bool sliding) {
                if(inactive) return;
                owner.ClearInvalid(o);
                if(o.BirthGroup==null) owner.draft.Set(index,n);
                else {
                    if(!sliding || chanceWeights==null) chanceWeights=RanchCatalog.Others(owner.draft,o,Entry.Available);
                    RanchCatalog.SetChance(owner.draft,o,n,chanceWeights);
                    if(!sliding) chanceWeights=null;
                }
                if(Enabled) {
                    remembered=n;
                    if(o.Children!=null) for(int i=0;i<o.Children.Length;i++)
                        rememberedChildren[i]=owner.draft.Get(o.Children[i]);
                }
                Refresh(false,sliding);
                if(!o.IsQuality) foreach(var sibling in owner.rows)
                    if(sibling!=null && sibling!=this && (sibling.o.GroupId==o.GroupId ||
                       (o.Key.EndsWith("WireKW",StringComparison.Ordinal) &&
                       (sibling.o.Key=="PowerTransformerOutputW" || sibling.o.Key=="PowerTransformerSmallOutputW"))))
                        if(o.BirthGroup!=null && sibling.o.BirthGroup==o.BirthGroup) {
                            sibling.chanceWeights=null;
                            if(sibling.Enabled) sibling.remembered=sibling.Value;
                            sibling.Refresh(false);
                        } else sibling.RefreshRuleHelp();
                owner.Info();
                if(owner.Filtering && (o.BirthGroup!=null || !owner.Included(o))) owner.refilter=true;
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
                if(o.Parse(MenuText.Input(value),alt,out n)) { Set(n,false); return; }
                Refresh(false);
                owner.ReportInvalid(o,"请输入 "+o.Format(o.Min,alt)+" 到 "+o.Format(o.NumericMax,alt)+" "+(alt?o.Alt:o.Unit)+" 之间的数值，已保留原值。");
            }
            void ShowRestore(bool show) {
                // The label remains one click target, including the icon's area.
                const int size=14;
                if(!stock.raycastTarget) return;
                if(restoreIcon==null) {
                    if(!show) return;
                    restoreIcon=MenuGlyphs.Icon(stock.transform,"RestoreStock",0,(stock.rectTransform.sizeDelta.y-size)*.5f,size);
                    restoreIcon.color=Controls.Success;
                    restoreTip=stock.gameObject.AddComponent<ToolTip>();
                    restoreTip.SetSimpleTooltip(o.BirthGroup==null?MenuText.T("还原此项"):
                        MenuText.English?"Restore all offspring chances":"还原本组初始几率");
                }
                restoreIcon.gameObject.SetActive(show);
                restoreTip.enabled=show;
                stock.margin=show?new Vector4(size+4,0,0,0):Vector4.zero;
            }
            void RefreshRuleHelp() {
                if(inactive || o.IsQuality) return;
                Settings s=owner.draft;
                if(o.Key=="ElectrolyzerInWaterG") {
                    int water=s.GetOrStock(Option.ByKey(Option.ElectrolysisKeys[0]));
                    int oxygen=s.GetOrStock(Option.ByKey(Option.ElectrolysisKeys[1]));
                    int hydrogen=s.GetOrStock(Option.ByKey(Option.ElectrolysisKeys[2]));
                    help.text=MenuText.English?
                        water+" g/s water → "+oxygen+" oxygen + "+hydrogen+" hydrogen":
                        "每秒 "+water+" 克水 → "+oxygen+" 克氧气 + "+hydrogen+" 克氢气";
                    int diff=oxygen+hydrogen-water;
                    if(diff!=0) help.text+=(MenuText.English?" · Net ":" · 净变化 ")+(diff>0?"+":"")+diff+" g/s";
                    return;
                }
                if(o.Key=="OutboxLastPacket") {
                    unit.interactable=s.Get("OutboxLocalLimit")==1 || Enabled;
                    check.interactable=unit.interactable;
                }
                string text=RuleFactory.Hint(o,s)??RuleFarming.Hint(o,s)??RulePower.Hint(o,s);
                if(text!=null) help.text=text;
                else if(o.Key.EndsWith("CarbonDioxideG",StringComparison.Ordinal) ||
                        o.Key.EndsWith("DirtyWaterG",StringComparison.Ordinal)) help.text=MenuText.T(o.Help);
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
                    ShowRestore(enabled);
                    RefreshRuleHelp();
                    if(o.IsToggle) {
                        stock.text=MenuText.T("原版关闭");
                        unit.targetGraphic.color=enabled?Controls.Mint:Controls.Neutral;
                        unit.GetComponentInChildren<TextMeshProUGUI>(true).text=MenuText.T(enabled?"已开启":"已关闭");
                        return;
                    }
                    string suffix=alt?o.Alt:o.Unit;
                    bool modDefault=o.Key=="MutantSeedChancePercent" || o.Key=="SuitReturnSeconds";
                    stock.color=enabled?Controls.Success:Controls.Secondary;
                    string prefix=MenuText.English?(o.Key=="JoyPercent"?"Default: ~":"Default: "):
                        o.Key=="JoyPercent"?"原版约":modDefault?"默认":"原版";
                    stock.text=prefix+MenuText.T(o.Format(o.Stock,alt))+" "+MenuText.T(suffix);
                    if(bypass!=null) {
                        bool off=Bypassed;
                        bypass.Set(off);
                        amount.interactable=amount.blocksRaycasts=!off;
                        help.color=off?Controls.Success:Controls.Light;
                        help.text=MenuText.T(off?"已保留日志，运行期间不再扣除":o.Help);
                        if(gasChoice!=null) {
                            stock.text=MenuText.T("原版氧气 "+o.Format(o.Stock,alt)+" "+suffix);
                            gasChoice.interactable=!off;
                            gasLabel.text=MenuText.T(Option.GasName(SelectedGas));
                            gasLabel.color=off?Controls.Secondary:Controls.Label;
                            if(off) help.text=MenuText.T("无需连接进气管，已保留气体和流量设置");
                            else if(ProductionDream.AvailableGas(SelectedGas)==null) {
                                help.text=MenuText.T("当前游戏没有这种气体，将使用氧气。点击上方选择其他气体");
                                help.color=Controls.Tip;
                            }
                        }
                    }
                    if(!inactive) {
                        if(o.Field==MachineField.VentPressure) {
                            bool unlimited=o.Unlimited(n);
                            fixedUnit.enabled=!unlimited;
                            help.text=MenuText.T(!unlimited?o.Help:o.BuildingId=="LiquidVent"?
                                "出口格质量不再限制排液。液压过高可能损坏砖块":
                                "出口格质量不再限制排气。气压过高可能导致复制人耳膜破裂");
                            help.color=unlimited?Controls.Tip:Controls.Light;
                        }
                        if(o.Key=="MiningPercent") help.text=MenuText.T(Option.MiningHint(n));
                        if(o.Key=="CoolingKDTU") help.text=MenuText.T("总制冷量包含自身 64 kDTU/s，另为环境制冷 "+(n-64)+" kDTU/s");
                        if(o.Key=="WheelW") help.text=MenuText.T("持续跑动 1 周期可发电 "+(n*.6m).ToString("0.#")+" kJ");
                        if(o.Key=="ReservoirKg") help.text=MenuText.T("储液与进液上限同步设为 "+o.Format(n,!alt)+" "+(alt?o.Unit:o.Alt));
                        if(o.Key=="BatteryKJ") help.text=MenuText.T("满电可为 1 kW 负载供电 "+n+" 秒，未计入自放电");
                        if(o.Key=="BatteryLossJPerCycle") help.text=MenuText.T(n==0?"已关闭自放电，电池舱闲置时不损失电量":"自然损耗 "+o.Format(n,!alt)+" "+(alt?o.Unit:o.Alt)+"，填 0 可关闭损耗");
                    }
                    if(unit!=null) unit.GetComponentInChildren<TextMeshProUGUI>(true).text=MenuText.T(suffix+"  ⇄");
                    left.text=MenuText.T(o.Format(o.Min,alt)); right.text=MenuText.T(o.Format(o.Max,alt));
                    input.SetTextWithoutNotify(MenuText.T(o.Format(n,alt)));
                    if(!sliding || n==o.Min || n==o.Max) slider.SetValueWithoutNotify(o.Position(n));
                    fill.color=n!=o.Stock?Controls.Adjusted:Controls.Original;
                } finally { updating=false; }
            }
        }
    }
}

