using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OxygenOptional {
    // Presentation groups only. The catalog remains the source of defaults,
    // DLC availability, search terms and the keys stored by existing saves.
    internal sealed class QualityGroup {
        internal readonly string Id, Title;
        internal readonly bool Guide;
        internal readonly string[] Keys;
        internal bool Single { get { return Title==null; } }
        QualityGroup(string id,string title,bool guide,params string[] keys) {
            Id=id; Title=title; Guide=guide; Keys=keys;
        }
        static QualityGroup Item(string key,bool guide=true) {
            return new QualityGroup(key,null,guide,key);
        }
        static readonly QualityGroup[] groups={
            new QualityGroup("Pod","打印舱",false,"PodGoals","LocateHijack"),
            new QualityGroup("Drag","框选辅助",true,"DragKeepVisible","DragRoomArea","DragFontPercent","DragTextContrast",
                "DragTextRGB","DragTintRGB","DragEdgePan","DragEdgeRange","DragEdgeSpeed"),
            Item("RememberToolFilters"),Item("FallingSand"),
            new QualityGroup("Terrain","自然建造",true,"NaturalTile","NaturalTileKg","NaturalWall","NaturalWallKg"),
            Item("DigBothLayers",false),
            new QualityGroup("Build","建造偏好",true,"FacadeDefaults","LockMaterials","BuildFavorites"),
            new QualityGroup("Copy","复制设置",true,"CopyFacade","CopyRebuild"),
            Item("BuildPinyin"),Item("BulkHideIcons"),Item("EmptyBottles"),
            new QualityGroup("Light","光线修改",true,"NightLightPercent","LampGlarePercent"),
            new QualityGroup("Camera","镜头返回",false,"FastHome","ReturnSeconds"),
            new QualityGroup("Text","显示与文字",true,"TranslationFix","ItemWeights"),
            Item("LiquidAppearance"),
            new QualityGroup("WallCover","墙板遮挡管线",true,"WallHidesUtilities","PlateHidesUtilities","GlassHidesUtilities"),
            new QualityGroup("StationOrders",null,true,"StationOrders","StationInventory"),
            Item("LoaderRedStop",false),Item("RefineryForecast"),
            new QualityGroup("Mutant","变异种子",false,
                "MutantSeedHarvest","MutantSeedChancePercent","MutantSeedAgriculture"),
            Item("ExuberantNaturalColor",false),Item("ExuberantEffect"),
            Item("NaturalSeeds"),Item("AutoCompost"),Item("CritterSpecies"),
            Item("RoomReasons"),
            new QualityGroup("Notify","通知与警报",true,"CritterHunger","ParticleInjury"),
            Item("RailDirection",false),Item("RailCargoVisibility",false),
            Item("FilterOutlets"),Item("WireLocator"),Item("HighGasOverlay"),
            new QualityGroup("Idle","空闲走动",true,"NearIdle","SuitReturnSeconds"),
            new QualityGroup("Staff","人员面板",false,"StaffSize","DietScroll"),
            Item("PillAnimation"),new QualityGroup("Radiation","减少辐射不适动画",true,"RadiationThreshold"),Item("NeuralVacillator"),
            new QualityGroup("Space","星图显示",true,"RenameWorld","EngineIcons"),
            new QualityGroup("Return","返航安排",true,"ReturnBed","UnloadArtifacts"),
            new QualityGroup("SpaceCargo","航天物流",true,"RailGunReturn","CargoReasons"),
            Item("BlockedLaunch")
        };
        internal static List<QualityGroup> Catalog() {
            var result=new List<QualityGroup>(groups);
            var keys=new HashSet<string>(StringComparer.Ordinal);
            foreach(var g in groups) foreach(var k in g.Keys) keys.Add(k);
            // Future ungrouped switches must still be reachable, without
            // bringing any removed keys back into the menu.
            foreach(var o in Option.All) if(o.IsQuality && !keys.Contains(o.Key)) result.Add(Item(o.Key,false));
            return result;
        }
    }

    public sealed partial class OptionsWindow {
        const int QHeader=56, QLine=61, QSingle=70, QGap=8;
        // Keep the guide immediately before the switch or the wider effect picker.
        // Changing captions must never move the icon or cover its click target.
        const int GuideSize=42, GuideLeft=528, StatusLeft=GuideLeft+GuideSize+2;
        const int EffectLeft=466, EffectGuideLeft=EffectLeft-GuideSize-6;
        const int LiquidWidth=106, LiquidLeft=GuideLeft-4-LiquidWidth;
        // General keeps the first two headers and the shortcuts visible together.
        static int SingleHeight(Option o){return o.Category==Categories.General?QLine:QSingle;}
        readonly List<QualityCard> qualityCards=new List<QualityCard>();
        readonly List<QualityCard> qualityPage=new List<QualityCard>();
        readonly HashSet<string> qualityMatches=new HashSet<string>(StringComparer.Ordinal);
        readonly Dictionary<string,QualityRow> qualityRows=new Dictionary<string,QualityRow>();
        static string QualityParent(string key) {
            switch(key) {
                case "NaturalTileKg": return "NaturalTile";
                case "NaturalWallKg": return "NaturalWall";
                case "SuitReturnSeconds": return "NearIdle";
                case "DragTextRGB": return "DragTextContrast";
                case "DragEdgeRange": case "DragEdgeSpeed": return "DragEdgePan";
                case "MutantSeedAgriculture": case "MutantSeedChancePercent": return "MutantSeedHarvest";
                default: return null;
            }
        }
        static bool WaitingForParent(Settings settings,string key) {
            var parent=QualityParent(key);
            return parent!=null && settings.Get(parent)==0;
        }
        int QualityMatchCount(List<int> indices) {
            bool orders=false,inventory=false;
            foreach(int i in indices) {
                var k=Option.All[i].Key;
                if(k=="StationOrders") orders=true;
                if(k=="StationInventory") inventory=true;
            }
            return indices.Count-(orders && inventory?1:0);
        }
        bool QualityEditing() {
            foreach(var r in qualityRows.Values) if(r.Editing) return true;
            return false;
        }
        void CommitQuality() {
            foreach(var r in qualityRows.Values) if(r.Editing) r.Commit();
        }
        void RefreshQuality() {
            foreach(var r in qualityRows.Values) r.Refresh(false);
            foreach(var card in qualityPage) card.UpdateHeader();
        }
        Color QualityAccent { get { return Reviewing?Controls.Tip:Controls.Success; } }
        int PrepareQuality(IList<int> indices) {
            if(qualityCards.Count==0)
                foreach(var spec in QualityGroup.Catalog()) qualityCards.Add(new QualityCard(this,spec));
            foreach(var card in qualityPage) card.Hide();
            qualityPage.Clear();
            qualityMatches.Clear();
            foreach(int i in indices) {
                var o=Option.All[i];
                if(!o.IsQuality) continue;
                qualityMatches.Add(o.Key);
            }
            if(qualityMatches.Count==0) return 0;
            // Keep master switches available as context, but count only matches.
            var keys=new HashSet<string>(qualityMatches,StringComparer.Ordinal);
            foreach(var key in qualityMatches) {
                var parent=QualityParent(key);
                if(parent!=null) keys.Add(parent);
            }
            foreach(var card in qualityCards) {
                if(!card.Select(keys)) continue;
                qualityPage.Add(card);
                if(!card.Spec.Single) RegisterFold(card.FoldId);
            }
            int h=0;
            foreach(var card in qualityPage) {
                card.Open=!card.Spec.Single && FoldOpen(card.FoldId);
                h+=card.Height+(h==0?0:QGap);
            }
            return h;
        }
        void ShowQuality(Transform parent,float y) {
            foreach(var card in qualityPage) {
                card.Show(parent,y);
                y+=card.Height+QGap;
            }
        }
        int QualityTop(string id) {
            int top=0;
            foreach(var card in qualityPage) {
                if(card.FoldId==id) return top;
                top+=card.Height+QGap;
            }
            return 0;
        }
        int QualitySize(string id) {
            foreach(var card in qualityPage) if(card.FoldId==id) return card.Height;
            return 0;
        }
        static TextMeshProUGUI FitLabel(TextMeshProUGUI t,float min=12) {
            t.fontSizeMax=t.fontSize; t.fontSizeMin=min; t.enableAutoSizing=true;
            t.overflowMode=TextOverflowModes.Ellipsis;
            return t;
        }
        static bool HasDetailButton(string key) { return key=="Drag" || key=="Light"; }
        void GuideButton(Transform p,string key,float centerY,int left=GuideLeft) {
            if(HasDetailButton(key)) {
                ui.Button(p,"Guide","查看详细",StatusLeft-13-92,centerY-17,92,34,Controls.Neutral,delegate{ViewGuide(key);},15);
                return;
            }
            var hit=Controls.Rect(p,"Guide",left,centerY-GuideSize*.5f,GuideSize,GuideSize);
            Controls.Paint(hit,Color.clear,false,true).raycastTarget=true;
            var b=hit.gameObject.AddComponent<Button>();
            b.transition=Selectable.Transition.None;
            b.navigation=new Navigation{mode=Navigation.Mode.None};
            NativeUI.Click(b);
            b.onClick.AddListener(delegate{ViewGuide(key);});
            MenuGlyphs.Icon(hit,"示意",9,9,24);
        }
        string QualityTitle(string title,Option o) {
            return InResults?o.Category+" · "+title:title;
        }
        sealed class QualityCard {
            internal readonly QualityGroup Spec;
            internal readonly string FoldId;
            internal bool Open;
            readonly OptionsWindow owner;
            readonly List<Option> selected=new List<Option>();
            RectTransform root;
            FoldStyle style;
            TextMeshProUGUI title,status;
            bool locked;
            // Fit all nine drag controls in the 523-unit viewport.
            internal int RowHeight { get { return Spec.Id=="Drag"?50:QLine; } }
            internal int ExpandedHeight { get { return QHeader+selected.Count*RowHeight+7; } }
            internal int Height { get { return Spec.Single?SingleHeight(Option.ByKey(Spec.Id)):Open?ExpandedHeight:QHeader; } }
            internal QualityCard(OptionsWindow owner,QualityGroup spec) { this.owner=owner; Spec=spec; FoldId="Q:"+spec.Id; }
            internal bool Select(HashSet<string> keys) {
                selected.Clear();
                foreach(var key in Spec.Keys) if(keys.Contains(key)) selected.Add(Option.ByKey(key));
                return selected.Count!=0;
            }
            internal void Hide() {
                if(root!=null) root.gameObject.SetActive(false);
            }
            void Header(Transform parent) {
                var background=Controls.Panel(parent,"Quality-"+Spec.Id,0,0,712,QHeader,Controls.Tile);
                root=(RectTransform)background.transform.parent;
                var fold=Controls.Rect(root,"Fold",0,0,712,QHeader);
                var target=Controls.Paint(fold,Color.clear,false,true);
                target.raycastTarget=true;
                var button=fold.gameObject.AddComponent<Button>();
                const float center=QHeader*.5f;
                var face=Controls.Panel(fold,"ArrowButton",663,center-17,34,34,Controls.Neutral);
                var arrow=Controls.Rect(fold,"Chevron",680,center,0,0);
                MenuGlyphs.Chevron(arrow);
                Controls.FocusStyle(button,face);
                NativeUI.Click(button);
                button.onClick.AddListener(delegate{owner.ToggleFold(FoldId);});
                QualityIcons.Tile(fold,Spec.Id,14,center-23,46);
                int labelWidth=HasDetailButton(Spec.Id)?366:Spec.Guide?423:468;
                locked=selected[0].ExpansionOnly && !DlcManager.IsExpansion1Active();
                bool deferred=Spec.Id=="Drag" && DragAssist.Deferred;
                title=FitLabel(owner.ui.Text(fold,"",74,locked || deferred?3:center-13.5f,labelWidth,27,19,Controls.Title,true),15);
                style=new FoldStyle(background,QHeader,face,title,arrow);
                if(locked || deferred)
                    FitLabel(owner.ui.Text(fold,locked?"需启用「眼冒金星！」扩展包":"由 Smart Drag Tool 接管。停用它并重启后，本组设置生效。",
                        74,29,labelWidth,23,14,locked?Controls.Secondary:Controls.Tip));
                status=FitLabel(owner.ui.Text(fold,"",StatusLeft,0,650-StatusLeft,QHeader,15,Controls.Secondary,true));
                if(Spec.Guide) owner.GuideButton(root,Spec.Id,center);
            }
            internal void UpdateHeader() {
                if(status==null || selected.Count==0) return;
                title.text=MenuText.T(owner.QualityTitle(Spec.Title,selected[0]));
                int adjusted=0;
                if(!locked) foreach(var option in selected)
                    if(owner.qualityMatches.Contains(option.Key) && owner.ChangedInView(option)) adjusted++;
                // FoldStyle owns heading colors. Only the count reflects changes.
                string caption=locked?"不可用":owner.Reviewing?adjusted+" 项未保存":ChangeCaption(adjusted);
                status.color=adjusted>0?owner.QualityAccent:Controls.Secondary;
                if(status.text!=caption) status.text=MenuText.T(caption);
            }
            QualityRow GetRow(string key,Transform parent) {
                QualityRow row;
                if(!owner.qualityRows.TryGetValue(key,out row)){
                    row=new QualityRow(owner,parent,this,Option.ByKey(key));
                    owner.qualityRows.Add(key,row);
                }
                return row;
            }
            internal void Show(Transform parent,float y) {
                if(Spec.Single) {
                    var row=GetRow(Spec.Id,parent);
                    root=row.Root;
                    row.Refresh(false);
                } else {
                    if(root==null) Header(parent);
                    style.SetOpen(Open);
                    UpdateHeader();
                    foreach(var key in Spec.Keys) {
                        QualityRow old;
                        if(owner.qualityRows.TryGetValue(key,out old)) old.Root.gameObject.SetActive(false);
                    }
                    if(Open) for(int i=0;i<selected.Count;i++){
                        var row=GetRow(selected[i].Key,root);
                        row.Root.anchoredPosition=new Vector2(0,-QHeader-i*RowHeight);
                        row.Root.gameObject.SetActive(true);
                        row.Refresh(false);
                    }
                }
                if(root.parent!=parent) root.SetParent(parent,false);
                root.sizeDelta=new Vector2(712,Height);
                root.anchoredPosition=new Vector2(16,-y);
                root.gameObject.SetActive(true);
            }
        }

        sealed class QualityRow {
            internal readonly RectTransform Root;
            readonly OptionsWindow owner;
            readonly QualityCard card;
            readonly Option o;
            readonly bool inactive;
            readonly TextMeshProUGUI title,help,effectName;
            readonly SectionView.FeatureSwitch toggle;
            readonly OptionSlider slider;
            readonly Image fill;
            readonly Button tintReset;
            static readonly int[] swatches={0x58D4FF,0x72E399,0xFFCE54,0xFF8189,0xC4A0FF};
            readonly TMP_InputField input;
            bool refreshing;
            int Value { get { return owner.draft.GetOrStock(o); } }
            internal bool Editing { get { return input!=null && input.isFocused; } }
            internal void Commit() { input.DeactivateInputField(); }
            internal QualityRow(OptionsWindow owner,Transform parent,QualityCard card,Option o) {
                this.owner=owner;this.card=card;this.o=o;
                var spec=card.Spec;
                inactive=o.ExpansionOnly && !DlcManager.IsExpansion1Active();
                var ui=owner.ui;
                int h=spec.Single?SingleHeight(o):card.RowHeight;
                string id="Row-"+o.Key;
                if(spec.Single) Root=(RectTransform)Controls.Panel(parent,id,0,0,712,h,Controls.Card).transform.parent;
                else {
                    Root=Controls.Rect(parent,id,0,0,712,h);
                    Controls.Box(Root,"Parameter",7,0,698,h,Controls.Card);
                    Controls.Line(Root,362,h-.5f,654,1,0,Controls.Divider);
                }
                int edge=spec.Single?14:33,size=spec.Single?46:42;
                if(o.Key=="TranslationFix" || o.Key=="ItemWeights" ||
                   o.Key=="NaturalTileKg" || o.Key=="NaturalWallKg")
                    SectionView.TextTile(ui,Root,edge,(h-size)*.5f,size,o.Key=="TranslationFix");
                else QualityIcons.Tile(Root,o.Key,edge,(h-size)*.5f,size);
                bool liquid=o.Key=="LiquidAppearance";
                bool hasGuide=spec.Single && spec.Guide;
                int left=spec.Single?74:88;
                int width=(o.Key=="ExuberantEffect"?EffectGuideLeft-8:!o.IsToggle?280:liquid?LiquidLeft-8:hasGuide?GuideLeft-11:544)-left;
                title=FitLabel(ui.Text(Root,"",left,h*.5f-25,width,27,18,Controls.Title,true),14);
                if(o.Key=="BulkHideIcons") WorkshopHint(ui,Controls.Rect(Root,"WorkshopLinks",left,h*.5f+1,width,24));
                else help=FitLabel(ui.Text(Root,"",left,h*.5f+1,width,24,14,Controls.Light));
                if(o.IsToggle) {
                    if(!inactive) owner.BindToggle(Root,Toggle);
                    toggle=new SectionView.FeatureSwitch(ui,Root,Toggle,inactive,centerY:h*.5f,
                        labelLeft:hasGuide?StatusLeft:550);
                    if(liquid) ui.Button(Root,"EditLiquids","选择液体",LiquidLeft,h*.5f-17,LiquidWidth,34,Controls.Neutral,owner.EditLiquids,15);
                    if(hasGuide) owner.GuideButton(Root,spec.Id,h*.5f);
                } else if(o.Key=="ExuberantEffect") {
                    float y=(h-36)*.5f;
                    if(hasGuide) owner.GuideButton(Root,spec.Id,h*.5f,EffectGuideLeft);
                    var previous=ui.Button(Root,"PreviousEffect","",EffectLeft,y,36,36,Controls.Neutral,delegate{Set(Option.StepExuberant(Value,-1),false);});
                    var next=ui.Button(Root,"NextEffect","",658,y,36,36,Controls.Neutral,delegate{Set(Option.StepExuberant(Value,1),false);});
                    MenuGlyphs.PageArrow(previous.transform,true);
                    MenuGlyphs.PageArrow(next.transform,false);
                    previous.interactable=next.interactable=!inactive;
                    Controls.Panel(Root,"Selection",EffectLeft+42,y,144,36,Controls.Inset);
                    effectName=FitLabel(ui.Text(Root,"",EffectLeft+46,y,136,36,16,Controls.Title,true,TextAlignmentOptions.Center));
                } else if(o.Key=="DragTintRGB" || o.Key=="DragTextRGB") {
                    float y=(h-36)*.5f;
                    for(int i=0;i<swatches.Length;i++) {
                        int tint=swatches[i]+1;
                        var b=ui.Button(Root,"Swatch"+i,"",285+46*i,y+2,32,32,Tint(tint),delegate{Set(tint,false);});
                        b.gameObject.AddComponent<ToolTip>().SetSimpleTooltip(MenuText.T(o.Format(tint,false)));
                    }
                    input=ui.Number(Root,514,y,106);
                    input.onValidateInput=null;
                    input.pointSize=16;
                    input.onValueChanged.AddListener(delegate(string text) {
                        if(refreshing) return;
                        owner.save.interactable=true;
                        int tint;
                        PreviewTint(o.Parse(MenuText.Input(text),false,out tint)?tint:Value);
                    });
                    input.onEndEdit.AddListener(Submit);
                    tintReset=ui.Button(Root,"Original",o.Key=="DragTextRGB"?"白色":"原版",627,y,63,36,Controls.Neutral,delegate{Set(o.Stock,false);},15);
                } else {
                    float y=(h-36)*.5f;
                    var minus=ui.Button(Root,"Minus","−",520,y,33,36,Controls.Neutral,delegate{Set(o.Clamp(Value-o.Step),false);},22);
                    input=ui.Number(Root,557,y,69);
                    input.onValueChanged.AddListener(delegate{if(!refreshing && !inactive) owner.save.interactable=true;});
                    input.onEndEdit.AddListener(Submit);
                    ui.Text(Root,o.Unit,626,y,30,36,15,Controls.Light,true,TextAlignmentOptions.Center);
                    var plus=ui.Button(Root,"Plus","+",657,y,33,36,Controls.Neutral,delegate{Set(o.Clamp(Value+o.Step),false);},22);
                    slider=Controls.Track(Root,285,y+2,222,out fill);
                    slider.onValueChanged.AddListener(delegate(float f){if(!refreshing) Set(o.At(f),true);});
                    slider.Released=delegate{
                        slider.SetValueWithoutNotify(o.Position(Value));
                        if(owner.Filtering) owner.refilter=true;
                    };
                    if(inactive) minus.interactable=plus.interactable=slider.interactable=input.interactable=false;
                }
            }
            // Separate hit targets keep the connective text, guide and switch inert
            // when a player opens either mod's original Workshop page.
            static void WorkshopHint(Controls ui,Transform row) {
                float x=HintPart(ui,row,0,"配合");
                x=HintPart(ui,row,x,"「批量操作工具」",OpenBulkTool);
                x=HintPart(ui,row,x,"与");
                x=HintPart(ui,row,x,"「隐藏提示」",OpenHideIcons);
                HintPart(ui,row,x,"模组使用。");
            }
            static float HintPart(Controls ui,Transform row,float x,string text,UnityEngine.Events.UnityAction open=null) {
                var label=ui.Text(row,text,x,0,200,24,14,open==null?Controls.Light:Controls.White);
                float width=Mathf.Ceil(label.preferredWidth);
                label.rectTransform.sizeDelta=new Vector2(width,24);
                if(open!=null) {
                    label.raycastTarget=true;
                    var button=label.gameObject.AddComponent<Button>();
                    Controls.FocusStyle(button,label);
                    NativeUI.Click(button);
                    button.onClick.AddListener(open);
                    label.gameObject.AddComponent<ToolTip>().SetSimpleTooltip(MenuText.T("打开"+text+"的 Steam 创意工坊页面"));
                }
                // TextMesh Pro excludes the final space from the preferred width.
                return x+width+(label.text.EndsWith(" ",StringComparison.Ordinal)?4:0);
            }
            static void OpenBulkTool() {
                App.OpenWebURL("https://steamcommunity.com/sharedfiles/filedetails/?id=1843647561");
            }
            static void OpenHideIcons() {
                App.OpenWebURL("https://steamcommunity.com/sharedfiles/filedetails/?id=1832319118");
            }
            static Color Tint(int value) {
                int rgb=value-1;
                return Controls.RGB(rgb>>16,(rgb>>8)&255,rgb&255);
            }
            // Moono 2026.12.30 lacks Color.linear. Preview colours are sRGB in [0,1].
            static float LinearChannel(float c) {
                return c<=.04045f?c/12.92f:Mathf.Pow((c+.055f)/1.055f,2.4f);
            }
            void PreviewTint(int value) {
                // Preserve the exact RGB on the glyphs. Only the field behind them changes for contrast.
                var ink=value==0?Controls.Title:Tint(value);
                float luminance=.2126f*LinearChannel(ink.r)+.7152f*LinearChannel(ink.g)+.0722f*LinearChannel(ink.b);
                input.textComponent.color=ink;
                input.targetGraphic.color=luminance<.18f?Color.white:luminance<.24f?Color.black:Controls.Inset;
                input.selectionColor=luminance<.18f?new Color(.52f,.77f,1f,.55f):
                    new Color(Controls.Selected.r,Controls.Selected.g,Controls.Selected.b,.75f);
            }
            string Title() {
                switch(o.Key) {
                    case "NightLightPercent": return "夜间灯光";
                    case "LampGlarePercent": return "物品光";
                    case "StationOrders": return "微芯片与微肥";
                    case "ReturnSeconds": return "返回按钮时长";
                    case "SuitReturnSeconds": return "空闲时归还气压服";
                    case "MutantSeedChancePercent": return "基础收获几率";
                    case "RailDirection": return "轨道允许的运输方向";
                    default: return o.Name;
                }
            }
            string Hint() {
                var s=owner.draft;
                if(inactive) return "需启用「眼冒金星！」扩展包";
                switch(o.Key) {
                    case "NightLightPercent": return "数值越高，夜色越浅";
                    case "RadiationThreshold": return "越高越少触发（拉德/周期）";
                    case "LampGlarePercent": return "减弱建筑灯光的光晕";
                    case "ReturnSeconds": return "自动定位后保留，默认 10 秒";
                    case "DragTextRGB": return s.Get("DragTextContrast")==0?"锁定后生效，可先选色":o.Help;
                    case "DragEdgeRange": case "DragEdgeSpeed":
                        return s.Get("DragEdgePan")==0?"开启贴边自动移镜后生效":o.Help;
                    case "BuildPinyin": return "支持别名、英文和拼音，输入 zndc 可找智能蓄电池。";
                    case "SuitReturnSeconds": return s.Get("NearIdle")==0?"预设值，开启就近走动后生效":"游戏秒，设为 0 可取消等待";
                    case "MutantSeedChancePercent":
                        if(s.Get("MutantSeedHarvest")==0)return "预设值，开启变异种子收获后生效";
                        if(s.Get("MutantSeedAgriculture")==1)return "农业 10 点时约 "+o.Format(o.Clamp(Value+3300),false)+"%";
                        return "每次收获时单独判定";
                    case "MutantSeedAgriculture":
                        return s.Get("MutantSeedHarvest")==0?"可提前设置，开启「变异种子可收获」后生效。":o.Help;
                    case "StationOrders":
                        if(s.Get("StationOrders")!=s.Get("StationInventory")) return "沿用旧设置。点击开关可同时启用订单和库存核对。";
                        return "手动下单生产，可用库存会扣除已预留数量。";
                    case "LiquidAppearance":
                        int n=s.LegacyLiquidCount;
                        return n==0?"尚未选择液体，全部跟随当前版本。":Value==1?
                            "已选 "+n+" 种使用 U58 外观，其余跟随当前版本。":
                            "已停用，保留 "+n+" 种液体的外观偏好。";
                    case "RoomReasons": return "在房间概览核对自然保护区的条件和房型冲突。";
                    case "RailDirection": return "在运输概览选择「管道流向」，绿色箭头标出轨道允许的运输方向。";
                    case "LocateHijack": return "解锁截能仪密码后，可从打印候选页定位。";
                    case "NaturalSeeds": return "在耕牧菜单选种并放置蓝图，送达即种，无需施工。";
                    case "NeuralVacillator": return "暂停并选择新特质，确认结果后恢复原状态。";
                    default: return o.Help;
                }
            }
            void Submit(string text) {
                if(refreshing || inactive)return;
                int value;
                if(o.Parse(MenuText.Input(text),false,out value)) { Set(value,false);return; }
                Refresh(false);
                if(o.Key=="DragTintRGB" || o.Key=="DragTextRGB") {
                    owner.ReportInvalid(o,"请输入六位颜色代码，如 #58D4FF。已保留原色。");
                    return;
                }
                owner.ReportInvalid(o,"请输入 "+o.Format(o.Min,false)+" 到 "+o.Format(o.Max,false)+" "+o.Unit+"，已保留原值。");
            }
            void Toggle() {
                if(inactive) return;
                if(o.Key=="LiquidAppearance" && Value==0 && owner.draft.LegacyLiquidCount==0) {
                    owner.EditLiquids();
                    return;
                }
                bool pair=o.Key=="StationOrders";
                bool on=Value!=1 || (pair && owner.draft.Get("StationInventory")==0);
                if(pair) owner.draft.Set("StationInventory",on?1:0);
                Set(on?1:0,false);
                NativeUI.PlayToggle(on);
            }
            void Set(int value,bool sliding) {
                if(inactive)return;
                if(input!=null) owner.ClearInvalid(o);
                owner.draft.Set(o,value);
                Refresh(sliding);
                // Only refresh siblings whose active state or help text depends on this change.
                foreach(var other in card.Spec.Keys) {
                    if(QualityParent(other)!=o.Key && !(o.Key=="MutantSeedAgriculture" && other=="MutantSeedChancePercent")) continue;
                    QualityRow row;
                    if(owner.qualityRows.TryGetValue(other,out row)) row.Refresh(false);
                }
                card.UpdateHeader();
                owner.Info();
                // Rebuilding the filtered list during a drag would release the slider.
                if(!sliding && owner.Filtering) owner.refilter=true;
            }
            internal void Refresh(bool sliding) {
                refreshing=true;
                try {
                    int v=Value;
                    bool waiting=WaitingForParent(owner.draft,o.Key);
                    title.text=MenuText.T(card.Spec.Single?owner.QualityTitle(Title(),o):Title());
                    bool changed=!inactive && owner.ChangedInView(o);
                    title.color=waiting || inactive?Controls.Light:Controls.Title;
                    if(help!=null) {
                        help.text=MenuText.T(Hint());
                        help.color=waiting && !inactive?Controls.Tip:Controls.Light;
                    }
                    if(toggle!=null) {
                        var ink=changed?owner.QualityAccent:Controls.Secondary;
                        if(o.Key=="StationOrders" && v!=owner.draft.Get("StationInventory"))
                            toggle.Mixed(v==1?"仅订单":"仅库存",ink);
                        else if(waiting && !inactive) toggle.Set(v==1,ink,v==1?"预设开启":"预设关闭");
                        else toggle.Set(v==1,ink);
                    } else if(effectName!=null) {
                        effectName.text=MenuText.ExuberantName(v);
                        effectName.color=inactive?Controls.Light:changed?owner.QualityAccent:Controls.Title;
                    } else if(tintReset!=null) {
                        input.SetTextWithoutNotify(MenuText.T(o.Format(v,false)));
                        PreviewTint(v);
                        tintReset.interactable=v!=o.Stock;
                    } else {
                        input.SetTextWithoutNotify(MenuText.T(o.Format(v,false)));
                        if(!sliding || v==o.Min || v==o.Max)slider.SetValueWithoutNotify(o.Position(v));
                        fill.color=v==o.Stock?Controls.Original:Controls.Adjusted;
                    }
                } finally { refreshing=false; }
            }
        }
    }
}
