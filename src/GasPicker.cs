using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace OxygenOptional {
    // A single selection edits the parent draft. Escape and outside clicks
    // dismiss the overlay without touching the current element.
    internal sealed class GasPicker {
        readonly RectTransform overlay;
        readonly TextMeshProUGUI currentGas;
        readonly Dictionary<int,Button> choices=new Dictionary<int,Button>();
        System.Action<int> selected;
        internal bool Visible { get { return overlay.gameObject.activeSelf; } }

        internal GasPicker(Controls ui,Transform panel) {
            overlay=Controls.Rect(panel,"GasPicker",0,0,0,0);
            Controls.Stretch(overlay);
            var bg=Controls.Box(overlay,"Backdrop",0,0,0,0,new Color(.025f,.034f,.065f,.78f));
            Controls.Stretch(bg.rectTransform);
            bg.raycastTarget=true;
            var dismiss=bg.gameObject.AddComponent<Button>();
            Controls.FocusStyle(dismiss,bg);
            dismiss.transition=Selectable.Transition.None;
            NativeUI.Click(dismiss);
            dismiss.onClick.AddListener(Close);

            var ids=new List<int>();
            var gas=Option.ByKey("DreamGasType");
            for(int i=gas.Min;i<=gas.Max;i++) if(ProductionDream.AvailableGas(i)!=null) ids.Add(i);
            const int columns=5, width=688, stride=132;
            int height=126+((ids.Count+columns-1)/columns)*52;
            var root=(RectTransform)Controls.Panel(overlay,"Picker",0,0,width,height,Controls.Dialog).transform.parent;
            root.anchorMin=root.anchorMax=root.pivot=Vector2.one*.5f;
            root.anchoredPosition=Vector2.zero;
            root.GetComponent<Image>().raycastTarget=true;
            Controls.Box(root,"Heading",2,2,width-4,48,Controls.Heading);
            ui.Text(root,"选择输入气体",20,2,156,48,20,Controls.Title,true);
            currentGas=ui.Text(root,"",182,2,290,48,15,Controls.Label);
            ui.Text(root,ids.Count+" 种可选",width-186,2,164,48,15,Controls.Label,false,TextAlignmentOptions.Right);
            for(int i=0;i<ids.Count;i++) {
                int id=ids[i];
                var button=ui.Button(root,"Gas-"+Option.GasId(id),Option.GasName(id),
                    18+(i%columns)*stride,66+(i/columns)*52,stride-8,44,Controls.Neutral,
                    delegate { Pick(id); },16);
                var label=button.GetComponentInChildren<TextMeshProUGUI>(true);
                label.alignment=TextAlignmentOptions.Left;
                label.margin=new Vector4(35,0,6,0);
                label.enableAutoSizing=true; label.fontSizeMin=12; label.fontSizeMax=16;
                Color color=ProductionDream.AvailableGas(id).substance.colour;
                color.a=1;
                Controls.Panel(button.transform,"Swatch",9,15,18,14,color);
                choices.Add(id,button);
            }
            ui.Text(root,ids.Count==0?"当前没有可用的气体":"切换气体前请先排空进气管。",20,height-58,490,42,15,Controls.Secondary);
            ui.Button(root,"Cancel","取消",width-126,height-54,108,36,Controls.Neutral,Close);
            Close();
        }
        internal void Show(int current,System.Action<int> action) {
            selected=action;
            currentGas.text=MenuText.T("当前选择   "+Option.GasName(current));
            foreach(var item in choices)
                item.Value.targetGraphic.color=item.Key==current?Controls.Mint:Controls.Neutral;
            overlay.SetAsLastSibling();
            overlay.gameObject.SetActive(true);
        }
        void Pick(int id) {
            var action=selected;
            Close();
            action(id);
        }
        internal void Close() {
            selected=null;
            overlay.gameObject.SetActive(false);
        }
    }
}
