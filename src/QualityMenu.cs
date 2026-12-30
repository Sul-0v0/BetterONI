using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OxygenOptional {
    // Presentation groups only. The catalog remains the source of defaults,
    // DLC availability, search terms and the keys stored by existing saves.
    internal sealed class QualityGroup {
        internal readonly string Id, Title, Summary;
        internal readonly bool Guide;
        internal readonly string[] Keys;
        internal bool Single { get { return Title==null; } }
        QualityGroup(string id,string title,string summary,bool guide,params string[] keys) {
            Id=id; Title=title; Summary=summary; Guide=guide; Keys=keys;
        }
        static QualityGroup Item(string key,bool guide=true) {
            return new QualityGroup(key,null,null,guide,key);
        }
        static readonly QualityGroup[] groups={
            new QualityGroup("Build","建造偏好","默认外观 · 默认建材",true,"FacadeDefaults","LockMaterials"),
            new QualityGroup("Copy","复制设置","同步外观 · 安排重建",true,"CopyFacade","CopyRebuild"),
            Item("BuildPinyin"),Item("BulkHideIcons"),Item("EmptyBottles"),
            Item("FallingSand"),Item("HighPressure"),Item("PixelPalette"),
            new QualityGroup("Pod","打印舱","目标列表 · 定位截能仪",false,"PodGoals","LocateHijack"),
            new QualityGroup("Light","光线修改","夜间灯光 · 物品光",true,"NightLightPercent","LampGlarePercent"),
            new QualityGroup("Camera","镜头返回","快速返回打印舱 · 返回按钮时长",false,"FastHome","ReturnSeconds"),
            new QualityGroup("Text","显示与文字","翻译修正 · 按件物品显示重量",true,"TranslationFix","ItemWeights"),
            Item("LiquidAppearance",false),
            new QualityGroup("StationOrders",null,null,true,"StationOrders","StationInventory"),
            new QualityGroup("Mutant","变异种子","额外收获 · 基础几率 · 农业加成",false,
                "MutantSeedHarvest","MutantSeedChancePercent","MutantSeedAgriculture"),
            Item("NaturalSeeds"),Item("AutoCompost"),
            Item("RoomReasons"),
            new QualityGroup("Notify","通知与警报","小动物饥饿 · 高能粒子击伤",true,"CritterHunger","ParticleInjury"),
            Item("RailDirection",false),
            new QualityGroup("Idle","空闲走动","就近走动 · 归还气压服的等待时间",true,"NearIdle","SuitReturnSeconds"),
            new QualityGroup("Staff","人员面板","状态与饮食面板自适应 · 饮食表位置",false,"StaffSize","DietScroll"),
            Item("PillAnimation"),Item("NeuralVacillator"),
            new QualityGroup("Space","星图显示","星球改名 · 火箭引擎",true,"RenameWorld","EngineIcons"),
            new QualityGroup("Return","返航安排","找回原床 · 集中卸下工艺品",true,"ReturnBed","UnloadArtifacts"),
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
        const int QHeader=64, QLine=61, QSingle=70, QGap=8;
        // General keeps the first two headers and five shortcuts visible together.
        static int SingleHeight(Option o){return o.Category==Categories.General?QLine:QSingle;}
        readonly Dictionary<string,string> openGroups=new Dictionary<string,string>();
        readonly List<QualityCard> qualityCards=new List<QualityCard>();
        readonly List<QualityCard> qualityPage=new List<QualityCard>();
        readonly Dictionary<string,QualityRow> qualityRows=new Dictionary<string,QualityRow>();
        string qualityContext;
        const string SearchContext="*search*";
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
        }
        int PrepareQuality(IList<int> indices) {
            if(qualityCards.Count==0)
                foreach(var spec in QualityGroup.Catalog()) qualityCards.Add(new QualityCard(this,spec));
            foreach(var card in qualityPage) card.Hide();
            qualityPage.Clear();
            var keys=new HashSet<string>(StringComparer.Ordinal);
            foreach(int i in indices) {
                var o=Option.All[i];
                if(!o.IsQuality) continue;
                bool station=o.Key=="StationOrders" || o.Key=="StationInventory";
                if(!adjustedOnly || draft.Changed(o) || (station &&
                   (draft.Get("StationOrders")==1 || draft.Get("StationInventory")==1))) keys.Add(o.Key);
            }
            if(keys.Count==0) return 0;
            qualityContext=matches!=null?SearchContext:(adjustedOnly?"*":"")+nav.Active.Name;
            string opened;
            bool valid=openGroups.TryGetValue(qualityContext,out opened) && opened=="";
            QualityCard first=null;
            foreach(var card in qualityCards) {
                if(!card.Select(keys)) continue;
                qualityPage.Add(card);
                if(card.Spec.Single) continue;
                if(first==null) first=card;
                if(card.Spec.Id==opened) valid=true;
            }
            // Start General folded so frequently used tools stay in view.
            // A search or the changed-only filter still opens its first match.
            if(!valid && first!=null)
                openGroups[qualityContext]=opened=qualityContext==Categories.General?"":first.Spec.Id;
            int h=0;
            foreach(var card in qualityPage) {
                card.Open=!card.Spec.Single && card.Spec.Id==opened;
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
        void FoldQuality(QualityCard target) {
            Commit();
            openGroups[qualityContext]=target.Open?"":target.Spec.Id;
            float top=0;
            foreach(var c in qualityPage) {
                if(c==target) break;
                top+=(c.Spec.Single?c.Height:QHeader)+QGap;
            }
            // The previous card may have collapsed above the one just clicked.
            // Scroll only as far as needed to expose the incoming card.
            float offset=list!=null && list.isActiveAndEnabled?list.content.anchoredPosition.y:0;
            float nextHeight=target.Open?QHeader:target.ExpandedHeight;
            ShowPage(Mathf.Clamp(offset,Mathf.Max(0,top+nextHeight-ListHeight),top));
        }
        static TextMeshProUGUI FitLabel(TextMeshProUGUI t,float min=12) {
            t.fontSizeMax=t.fontSize; t.fontSizeMin=min; t.enableAutoSizing=true;
            t.overflowMode=TextOverflowModes.Ellipsis;
            return t;
        }
        void GuideButton(Transform p,string key,int x,int y) {
            var b=ui.Button(p,"Guide","",x,y,106,34,Controls.Neutral,delegate{ViewGuide(key);});
            var frame=Controls.Panel(b.transform,"Scene",11,9,18,16,Controls.Neutral).transform.parent;
            frame.GetComponent<Image>().color=Controls.Light;
            Controls.Box(frame,"Sun",4,4,3,3,Controls.Label,true);
            Controls.Line(frame,6,11,5,1.6f,40,Controls.Light);
            Controls.Line(frame,9,11,4,1.6f,-43,Controls.Light);
            Controls.Line(frame,12,10,6,1.6f,49,Controls.Light);
            ui.Text(b.transform,"查看示意",34,0,67,34,15,Controls.Label,true);
        }
        sealed class QualityCard {
            internal readonly QualityGroup Spec;
            internal bool Open;
            readonly OptionsWindow owner;
            readonly List<string> selected=new List<string>();
            RectTransform root;
            FoldStyle style;
            TextMeshProUGUI summary;
            internal int ExpandedHeight { get { return QHeader+selected.Count*QLine+7; } }
            internal int Height { get { return Spec.Single?SingleHeight(Option.ByKey(Spec.Id)):Open?ExpandedHeight:QHeader; } }
            internal QualityCard(OptionsWindow owner,QualityGroup spec) { this.owner=owner; Spec=spec; }
            internal bool Select(HashSet<string> keys) {
                selected.Clear();
                foreach(var key in Spec.Keys) if(keys.Contains(key)) selected.Add(key);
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
                var face=Controls.Panel(fold,"ArrowButton",663,15,34,34,Controls.Neutral);
                var arrow=Controls.Rect(fold,"Chevron",680,32,0,0);
                Controls.Line(arrow,-3.6f,0,12,2,-45,Controls.Label);
                Controls.Line(arrow, 3.6f,0,12,2, 45,Controls.Label);
                Controls.FocusStyle(button,face);
                NativeUI.Click(button);
                button.onClick.AddListener(delegate{owner.FoldQuality(this);});
                QualityIcons.Tile(fold,Spec.Id,14,9,46);
                int left=74+Spec.Title.Length*19+16;
                var title=owner.ui.Text(fold,Spec.Title,74,0,left-74,QHeader,19,Controls.Title,true);
                style=new FoldStyle(background,QHeader,face,title,arrow);
                summary=FitLabel(owner.ui.Text(fold,Spec.Summary,left,0,(Spec.Guide?534:648)-left,QHeader,15,Controls.Light));
                if(Spec.Guide) owner.GuideButton(root,Spec.Id,544,15);
            }
            QualityRow GetRow(string key,Transform parent) {
                QualityRow row;
                if(!owner.qualityRows.TryGetValue(key,out row)){
                    row=new QualityRow(owner,parent,Spec,Option.ByKey(key));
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
                    summary.color=Open?Controls.Label:Controls.Light;
                    summary.text=Spec.Id=="Light" && Open?"只改画面，实际照度不变":
                        Spec.Id=="Notify" && !DlcManager.IsExpansion1Active()?"小动物饥饿":Spec.Summary;
                    foreach(var key in Spec.Keys) {
                        QualityRow old;
                        if(owner.qualityRows.TryGetValue(key,out old)) old.Root.gameObject.SetActive(false);
                    }
                    if(Open) for(int i=0;i<selected.Count;i++){
                        var row=GetRow(selected[i],root);
                        row.Root.anchoredPosition=new Vector2(0,-QHeader-i*QLine);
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
            readonly Option o;
            readonly bool inactive;
            readonly TextMeshProUGUI help;
            readonly SectionView.FeatureSwitch toggle;
            readonly OptionSlider slider;
            readonly Image fill;
            readonly TMP_InputField input;
            bool refreshing;
            int Value { get { return owner.draft.GetOrStock(o); } }
            internal bool Editing { get { return input!=null && input.isFocused; } }
            internal void Commit() { input.DeactivateInputField(); }
            internal QualityRow(OptionsWindow owner,Transform parent,QualityGroup spec,Option o) {
                this.owner=owner;this.o=o;
                inactive=o.ExpansionOnly && !DlcManager.IsExpansion1Active();
                var ui=owner.ui;
                int h=spec.Single?SingleHeight(o):QLine;
                string id="Row-"+o.Key;
                if(spec.Single) Root=(RectTransform)Controls.Panel(parent,id,0,0,712,h,Controls.Card).transform.parent;
                else {
                    Root=Controls.Rect(parent,id,0,0,712,h);
                    Controls.Box(Root,"Parameter",7,0,698,h,Controls.Card);
                    Controls.Line(Root,362,h-.5f,654,1,0,Controls.Divider);
                }
                int edge=spec.Single?14:33,size=spec.Single?46:42;
                if(o.Key=="TranslationFix" || o.Key=="ItemWeights")
                    SectionView.TextTile(ui,Root,edge,(h-size)*.5f,size,o.Key=="TranslationFix");
                else QualityIcons.Tile(Root,o.Key,edge,(h-size)*.5f,size);
                bool liquid=o.Key=="LiquidAppearance";
                int left=spec.Single?74:88;
                int width=!o.IsToggle?280-left:spec.Single&&(spec.Guide||liquid)?361:spec.Single?470:458;
                FitLabel(ui.Text(Root,Title(),left,h*.5f-25,width,27,18,Controls.Title,true),14);
                help=FitLabel(ui.Text(Root,"",left,h*.5f+1,width,24,14,Controls.Light));
                if(o.IsToggle) {
                    toggle=new SectionView.FeatureSwitch(ui,Root,Toggle,inactive,centerY:h*.5f);
                    if(liquid) ui.Button(Root,"EditLiquids","选择液体",442,18,106,34,Controls.Neutral,owner.EditLiquids,15);
                    else if(spec.Single && spec.Guide) owner.GuideButton(Root,spec.Id,442,(h-34)/2);
                } else {
                    float y=(h-36)*.5f;
                    var minus=ui.Button(Root,"Minus","",520,y,33,36,Controls.Neutral,delegate{Set(o.Clamp(Value-o.Step),false);});
                    Controls.Line(minus.transform,16.5f,18,14,2,0,Controls.Label);
                    input=ui.Number(Root,557,y,69);
                    input.onValueChanged.AddListener(delegate{if(!refreshing && !inactive) owner.save.interactable=true;});
                    input.onEndEdit.AddListener(Submit);
                    ui.Text(Root,o.Unit,626,y,30,36,15,Controls.Light,true,TextAlignmentOptions.Center);
                    var plus=ui.Button(Root,"Plus","",657,y,33,36,Controls.Neutral,delegate{Set(o.Clamp(Value+o.Step),false);});
                    Controls.Line(plus.transform,16.5f,18,14,2,0,Controls.Label);
                    Controls.Line(plus.transform,16.5f,18,2,14,0,Controls.Label);
                    slider=Controls.Track(Root,285,y+2,222,out fill);
                    slider.onValueChanged.AddListener(delegate(float f){if(!refreshing) Set(o.At(f),true);});
                    slider.Released=delegate{slider.SetValueWithoutNotify(o.Position(Value));};
                    if(inactive) minus.interactable=plus.interactable=slider.interactable=input.interactable=false;
                }
            }
            string Title() {
                switch(o.Key) {
                    case "NightLightPercent": return "夜间灯光";
                    case "LampGlarePercent": return "物品光";
                    case "StationOrders": return "微芯片与微肥";
                    case "ReturnSeconds": return "返回按钮时长";
                    case "SuitReturnSeconds": return "空闲时归还气压服";
                    case "MutantSeedChancePercent": return "基础收获几率";
                    default: return o.Name;
                }
            }
            string Hint() {
                var s=owner.draft;
                if(inactive) return "需启用「眼冒金星！」扩展包";
                switch(o.Key) {
                    case "NightLightPercent": return "数值越高，夜色越浅";
                    case "LampGlarePercent": return "减弱建筑灯光的光晕";
                    case "ReturnSeconds": return "自动定位后保留，默认 10 秒";
                    case "BuildPinyin": return "支持别名、英文和拼音，输入 zndc 可找智能蓄电池。";
                    case "BulkHideIcons": return "配合「批量操作工具」与「隐藏图标」模组使用。";
                    case "SuitReturnSeconds": return s.Get("NearIdle")==0?"开启就近走动后生效":"游戏秒，设为 0 可取消等待";
                    case "MutantSeedChancePercent":
                        if(s.Get("MutantSeedHarvest")==0)return "开启变异种子收获后生效";
                        if(s.Get("MutantSeedAgriculture")==1)return "农业 10 点时约 "+o.Format(o.Clamp(Value+3300),false)+"%";
                        return "每次收获时单独判定";
                    case "StationOrders":
                        if(s.Get("StationOrders")!=s.Get("StationInventory")) return "沿用旧设置。点击开关可同时启用订单和库存核对。";
                        return "手动下单生产，可用库存会扣除已预留数量。";
                    case "LiquidAppearance":
                        int n=s.LegacyLiquidCount;
                        return n==0?"逐种选择跟随最新或使用 U58 版本的外观。":
                            "已设置 "+n+" 种液体。"+(Value==1?"仅对当前可用的液体生效。":"重新开启即可使用这些选择。");
                    case "RoomReasons": return "在房间概览核对自然保护区的条件和房型冲突。";
                    case "RailDirection": return "在运输概览选择「管道流向」，绿色箭头标出轨道允许的运输方向。";
                    case "LocateHijack": return "解锁截能仪密码后，可从打印候选页定位。";
                    case "HighPressure": return "上限升至 1,000 千克，停用前请调回 20 千克以内。";
                    case "NaturalSeeds": return "在耕牧菜单选种并放置蓝图，送达即种，无需施工。";
                    case "NeuralVacillator": return "暂停并选择新特质，确认结果后恢复原状态。";
                    default: return o.Help;
                }
            }
            void Submit(string text) {
                if(refreshing || inactive)return;
                int value;
                if(o.Parse(text,false,out value)) { Set(value,false);return; }
                Refresh(false);
                owner.Info("请输入 "+o.Format(o.Min,false)+" 到 "+o.Format(o.Max,false)+" "+o.Unit+"，已保留原值。");
            }
            void Toggle() {
                if(inactive) return;
                bool pair=o.Key=="StationOrders";
                bool on=Value!=1 || (pair && owner.draft.Get("StationInventory")==0);
                if(pair) owner.draft.Set("StationInventory",on?1:0);
                Set(on?1:0,false);
                NativeUI.PlayToggle(on);
            }
            void Set(int value,bool sliding) {
                if(inactive)return;
                owner.draft.Set(o,value);
                Refresh(sliding);
                string dependent=o.Key=="NearIdle"?"SuitReturnSeconds":
                    o.Key=="MutantSeedHarvest" || o.Key=="MutantSeedAgriculture"?"MutantSeedChancePercent":null;
                QualityRow row;
                if(dependent!=null && owner.qualityRows.TryGetValue(dependent,out row)) row.Refresh(false);
                owner.Info();
                if(owner.adjustedOnly && !owner.draft.Changed(o))owner.refilter=true;
            }
            internal void Refresh(bool sliding) {
                refreshing=true;
                try {
                    int v=Value;
                    help.text=Hint();
                    if(toggle!=null) {
                        if(o.Key=="StationOrders" && v!=owner.draft.Get("StationInventory"))
                            toggle.Mixed(v==1?"仅订单":"仅库存");
                        else toggle.Set(v==1);
                    } else {
                        input.SetTextWithoutNotify(o.Format(v,false));
                        if(!sliding || v==o.Min || v==o.Max)slider.SetValueWithoutNotify(o.Position(v));
                        fill.color=v==o.Stock?Controls.Original:Controls.Adjusted;
                    }
                } finally { refreshing=false; }
            }
        }
    }
}
