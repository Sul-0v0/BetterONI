using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace OxygenOptional {
    // An editor inside the main options draft. Neither Done nor Reset touches disk.
    internal sealed class LiquidPicker {
        const int PageSize=8;
        const string LegacyLabel="U58 版本", ApplyLabel="全部用 U58";
        readonly RectTransform overlay;
        readonly TMP_InputField query;
        readonly Button filter,prev,next,reset,clear;
        readonly TextMeshProUGUI totals,pages,empty;
        readonly Line[] lines=new Line[PageSize];
        readonly List<Liquid> all=new List<Liquid>(), visible=new List<Liquid>();
        readonly HashSet<string> choices=new HashSet<string>(StringComparer.Ordinal);
        bool modified;
        int page;
        Settings draft;
        System.Action refresh;
        internal bool Visible { get { return overlay.gameObject.activeSelf; } }

        sealed class Liquid {
            internal string Id,Name;
            internal SearchWords Search;
            internal Liquid(string id,string name) {
                Id=id; Name=name;
                Search=new SearchWords(name,id);
            }
        }
        sealed class Line {
            internal RectTransform Root;
            internal TextMeshProUGUI Name;
            internal Button Latest,Legacy;
            internal Liquid Item;
        }
        internal static void Tile(Transform card) {
            var tile=Controls.Panel(card,"FeatureIcon",15,11,49,49,Controls.Inset).transform.parent;
            for(int i=0;i<3;i++) {
                Color c=i==0?Controls.Success:i==1?Controls.Adjusted:Controls.Mint;
                Controls.Box(tile,"Liquid",9,15+i*8,31,5,c);
            }
        }
        internal LiquidPicker(Controls ui,Transform parent) {
            overlay=Controls.Rect(parent,"LiquidPicker",0,0,0,0);
            Controls.Stretch(overlay);
            Controls.Paint(overlay,new Color(.025f,.034f,.065f,.78f),false,true).raycastTarget=true;
            var root=(RectTransform)Controls.Panel(overlay,"Picker",0,0,696,650,Controls.Dialog).transform.parent;
            root.anchorMin=root.anchorMax=root.pivot=Vector2.one*.5f;
            root.anchoredPosition=Vector2.zero;
            Controls.Box(root,"Header",2,2,692,48,Controls.Heading);
            ui.Text(root,"液体外观",20,1,230,48,19,Controls.Title,true);
            totals=ui.Text(root,"",244,1,429,48,15,Controls.Label,false,TextAlignmentOptions.Right);
            query=ui.Search(root,20,66,285);
            ((TMP_Text)query.placeholder).text="名称、拼音或元素 ID";
            clear=ui.Button(root,"Clear","×",275,68,28,28,Controls.Inset,delegate { query.text=""; },18);
            query.onValueChanged.AddListener(delegate { page=0; Render(); });
            filter=ui.Button(root,"Modified","只看已修改",317,65,114,34,Controls.Neutral,
                delegate { modified=!modified; page=0; Render(); },15);
            prev=ui.Button(root,"Prev","上一页",488,65,64,34,Controls.Neutral,delegate { page--; Render(); },14);
            pages=ui.Text(root,"",552,65,60,34,14,Controls.Label,true,TextAlignmentOptions.Center);
            next=ui.Button(root,"Next","下一页",612,65,64,34,Controls.Neutral,delegate { page++; Render(); },14);
            empty=ui.Text(root,"",16,114,664,380,17,Controls.Secondary,false,TextAlignmentOptions.Center);
            for(int i=0;i<PageSize;i++) {
                var row=lines[i]=new Line();
                row.Root=Controls.Rect(root,"Liquid"+i,16,114+50*i,664,48);
                Controls.Box(row.Root,"Back",0,0,664,47,i%2==0?Controls.Tile:Controls.Slate);
                row.Name=ui.Text(row.Root,"",14,0,266,47,16,Controls.Title,true);
                row.Name.enableAutoSizing=true; row.Name.fontSizeMin=12; row.Name.fontSizeMax=16;
                row.Name.overflowMode=TextOverflowModes.Ellipsis;
                // The 358px selection area has two equal 175px buttons and an 8px gap.
                row.Latest=ui.Button(row.Root,"Default","跟随最新",295,6,175,35,Controls.Neutral,
                    delegate { choices.Remove(row.Item.Id); Render(); },15);
                row.Legacy=ui.Button(row.Root,"Legacy",LegacyLabel,478,6,175,35,Controls.Neutral,
                    delegate { choices.Add(row.Item.Id); Render(); },15);
            }
            ui.Text(root,LiquidRendering.Hint(),21,517,658,29,15,Controls.Light);
            ui.Text(root,"选好后点击「完成」，再回到设置窗口保存并重启游戏。",21,546,658,28,15,Controls.Secondary);
            Controls.Line(root,348,583,692,2,0,Controls.Black);
            reset=ui.Button(root,"Reset","全部还原",20,596,111,39,Controls.Neutral,delegate { choices.Clear(); Render(); });
            ui.Button(root,"AllLegacy",ApplyLabel,141,596,135,39,Controls.Neutral,delegate {
                foreach(var item in all) choices.Add(item.Id);
                Render();
            });
            ui.Button(root,"Cancel","取消",444,596,99,39,Controls.Neutral,Close);
            ui.Button(root,"Done","完成",553,596,123,39,Controls.Rose,Apply);
            Close();
        }
        internal void Show(Settings target,System.Action changed) {
            draft=target; refresh=changed;
            choices.Clear();
            choices.UnionWith(LiquidRendering.LegacyTags(target.LiquidStyles));
            all.Clear();
            var ids=new HashSet<string>(StringComparer.Ordinal);
            if(ElementLoader.elements!=null) foreach(var e in ElementLoader.elements) {
                if(!LiquidRendering.HasLegacy(e)) continue;
                string id=e.tag.Name;
                if(!ids.Add(id)) continue;
                string name=String.IsNullOrEmpty(e.name)?id:Regex.Replace(e.name,"<[^>]+>","");
                all.Add(new Liquid(id,name));
            }
            choices.IntersectWith(ids);
            all.Sort(delegate(Liquid a,Liquid b) {
                int order=Rank(a.Id).CompareTo(Rank(b.Id));
                return order!=0?order:String.Compare(a.Name,b.Name,StringComparison.CurrentCulture);
            });
            modified=false; page=0;
            query.SetTextWithoutNotify("");
            overlay.SetAsLastSibling();
            overlay.gameObject.SetActive(true);
            Render();
        }
        static int Rank(string id) { return id=="MoltenNiobium"?0:id=="CrudeOil"?1:2; }
        void Render() {
            string term=query.text.Trim();
            visible.Clear();
            foreach(var item in all) {
                if(modified && !choices.Contains(item.Id)) continue;
                if(item.Id.IndexOf(term,StringComparison.OrdinalIgnoreCase)<0 &&
                   item.Name.IndexOf(term,StringComparison.OrdinalIgnoreCase)<0 && !item.Search.Matches(term)) continue;
                visible.Add(item);
            }
            int count=Math.Max(1,(visible.Count+PageSize-1)/PageSize);
            page=Mathf.Clamp(page,0,count-1);
            pages.text=(page+1)+" / "+count;
            prev.interactable=page>0; next.interactable=page+1<count;
            filter.targetGraphic.color=modified?Controls.Rose:Controls.Neutral;
            clear.gameObject.SetActive(query.text.Length!=0);
            reset.interactable=choices.Count!=0;
            totals.text="已修改 "+choices.Count+" 种   ·   当前列表 "+visible.Count+" 种";
            empty.text=visible.Count>0?"":modified && choices.Count==0?"所有液体均跟随最新。":"没有找到匹配的液体。";
            for(int i=0;i<PageSize;i++) {
                var row=lines[i]; int k=page*PageSize+i;
                row.Root.gameObject.SetActive(k<visible.Count);
                if(k>=visible.Count) continue;
                var item=row.Item=visible[k];
                row.Name.text=item.Name;
                bool legacy=choices.Contains(item.Id);
                row.Name.color=legacy?Controls.Success:Controls.Title;
                row.Latest.targetGraphic.color=legacy?Controls.Inset:Controls.Selected;
                row.Legacy.targetGraphic.color=legacy?Controls.Mint:Controls.Inset;
            }
        }
        void Apply() {
            // Opening a saved, disabled profile and pressing Done must not turn it on.
            bool changed=false;
            foreach(var id in choices) {
                int previous;
                if(!draft.LiquidStyles.TryGetValue(id,out previous) || previous!=1) changed=true;
            }
            // Only edit listed elements. A save in the base game must not erase DLC choices.
            int before=draft.LegacyLiquidCount;
            foreach(var item in all) {
                if(choices.Contains(item.Id)) draft.LiquidStyles[item.Id]=1;
                else draft.LiquidStyles.Remove(item.Id);
            }
            if(before>0 && draft.LegacyLiquidCount==0) draft.Set("LiquidAppearance",0);
            if(changed) draft.Set("LiquidAppearance",1);
            refresh();
            Close();
        }
        internal void Close() {
            if(query.isFocused) query.DeactivateInputField();
            overlay.gameObject.SetActive(false);
            draft=null; refresh=null;
        }
    }
}
