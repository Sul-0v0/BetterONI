using TMPro;
using UnityEngine;

namespace OxygenOptional {
    internal sealed class FilterOutletLabels {
        sealed class Caption {
            readonly RectTransform box,stem;
            readonly TextMeshProUGUI text;
            const float Height=24;
            float width;
            internal Caption(RectTransform root,string id,Controls ui,Color color) {
                stem=Controls.Box(root,id+"Line",0,0,1,1,color).rectTransform;
                box=Controls.Box(root,id,0,0,1,Height,new Color(.055f,.065f,.09f,.96f)).rectTransform;
                stem.anchorMin=stem.anchorMax=stem.pivot=box.anchorMin=box.anchorMax=box.pivot=Vector2.one*.5f;
                text=ui.Text(box,"",0,0,1,Height,15,color,true,TextAlignmentOptions.Center);
                Controls.Stretch(text.rectTransform);
            }
            internal void Set(string value) {
                text.text=value;
                width=Mathf.Max(44,Mathf.Ceil(text.preferredWidth)+16);
                box.sizeDelta=new Vector2(width,Height);
            }
            // Keep each leader on its real port, spreading the labels apart
            // only as far as necessary at distant zoom levels.
            internal void Place(Vector2 at,Vector2 other,float radius,bool vertical) {
                if(vertical) {
                    float dy=at.y-other.y;
                    float y=at.y+Mathf.Sign(dy)*Mathf.Max(0,(Height+4-Mathf.Abs(dy))*.5f);
                    box.anchoredPosition=new Vector2(at.x-radius-9-width*.5f,y);
                    stem.sizeDelta=new Vector2(10,2);
                    stem.anchoredPosition=new Vector2(at.x-radius-4,at.y);
                } else {
                    float dx=at.x-other.x;
                    float x=at.x+Mathf.Sign(dx)*Mathf.Max(0,(width+4-Mathf.Abs(dx))*.5f);
                    box.anchoredPosition=new Vector2(x,at.y+radius+9+Height*.5f);
                    stem.sizeDelta=new Vector2(2,10);
                    stem.anchoredPosition=new Vector2(at.x,at.y+radius+4);
                }
            }
        }
        RectTransform root;
        Caption match,other;
        KSelectable selected;
        ElementFilter filter;
        Filterable choice;
        global::Building building;
        Tag lastTag;
        bool stale;
        Vector2 lastP,lastQ;
        float lastRadius;
        void Hide() {
            if(root!=null && root.gameObject.activeSelf) root.gameObject.SetActive(false);
        }
        internal void Leave() {
            selected=null;
            filter=null;
            choice=null;
            building=null;
            Hide();
        }
        internal void Dispose() {
            if(root!=null) Object.Destroy(root.gameObject);
        }
        void Setup(RectTransform canvas) {
            root=Controls.Rect(canvas,"OO-FilterOutlets",0,0,0,0);
            root.anchorMin=root.anchorMax=root.pivot=Vector2.one*.5f;
            root.localPosition=Vector3.zero;
            root.SetAsFirstSibling();
            var font=DetailsScreen.Instance==null?null:DetailsScreen.Instance.GetComponentInChildren<LocText>(true);
            var ui=new Controls(font!=null?font.font:TMP_Settings.defaultFontAsset);
            match=new Caption(root,"Match",ui,Controls.RGB(255,191,78));
            other=new Caption(root,"Other",ui,Controls.RGB(117,232,146));
            stale=true;
        }
        internal void Update(HashedString mode) {
            bool gas=mode==OverlayModes.GasConduits.ID;
            var current=(gas || mode==OverlayModes.LiquidConduits.ID) && SelectTool.Instance!=null?
                SelectTool.Instance.selected:null;
            if(!ReferenceEquals(current,selected)) {
                selected=current;
                filter=selected!=null?selected.GetComponent<ElementFilter>():null;
                choice=filter!=null?filter.GetComponent<Filterable>():null;
                building=filter!=null?filter.GetComponent<global::Building>():null;
                stale=true;
            }
            if(selected==null || filter==null || choice==null || building==null || filter.portInfo==null ||
                filter.portInfo.conduitType!=(gas?ConduitType.Gas:ConduitType.Liquid) ||
                ClusterManager.Instance==null || GameScreenManager.Instance==null) { Hide(); return; }
            int a=filter.GetFilteredCell(), b=building.GetUtilityOutputCell();
            int world=ClusterManager.Instance.activeWorldId;
            if(a==b || !Grid.IsValidCell(a) || !Grid.IsValidCell(b) || Grid.WorldIdx[a]!=world ||
                Grid.WorldIdx[b]!=world || Grid.Visible[a]<=20 || Grid.Visible[b]<=20) { Hide(); return; }
            var camera=Game.MainCamera;
            var target=GameScreenManager.Instance.ssOverlayCanvas;
            var canvas=target==null?null:target.transform as RectTransform;
            Vector2 p,q;
            if(camera==null || canvas==null ||
                !ColonyOverlayView.Project(camera,canvas,Grid.CellToPosCCC(a,Grid.SceneLayer.Ore),out p) ||
                !ColonyOverlayView.Project(camera,canvas,Grid.CellToPosCCC(b,Grid.SceneLayer.Ore),out q) ||
                (!canvas.rect.Contains(p) && !canvas.rect.Contains(q))) { Hide(); return; }
            if(root==null) Setup(canvas);
            if(!root.gameObject.activeSelf) root.gameObject.SetActive(true);
            var tag=choice.SelectedTag;
            float radius=Mathf.Max(4f,.37f*canvas.rect.height/(2f*camera.orthographicSize));
            if(stale || tag!=lastTag) {
                stale=false;
                lastTag=tag;
                bool set=tag.IsValid && tag!=GameTags.Void;
                match.Set(set?STRINGS.UI.StripStyleFormatting(STRINGS.UI.StripLinkFormatting(tag.ProperName())):"未选择");
                other.Set((set?"其余":"全部")+(gas?"气体":"液体"));
            } else if(lastP.Equals(p) && lastQ.Equals(q) && lastRadius==radius) return;
            lastP=p; lastQ=q; lastRadius=radius;
            bool vertical=Mathf.Abs(p.x-q.x)<Mathf.Abs(p.y-q.y);
            match.Place(p,q,radius,vertical);
            other.Place(q,p,radius,vertical);
        }
    }
}
