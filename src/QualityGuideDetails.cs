using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OxygenOptional {
    internal sealed partial class QualityGuide {
        // Render the two plans through the same mask, grain and UV logic used by
        // the build tool. No building, world or selection is needed in the menu.
        void TerrainExample() {
            var root=Dialog("自然建造",544,"图案用来区分两种蓝图。完工后显示所选材料，使用挖掘工具移除。");
            Caption(root,"在「基地」菜单选材，按住鼠标拖动连铺。相邻的同类蓝图会自动接边。",18,55,618,38,16,Controls.Title);
            for(int i=0;i<2;i++) {
                bool wall=i==1;
                int x=18+i*315;
                Controls.Box(root,"TerrainCard",x,101,303,242,Controls.Inset);
                Caption(root,wall?"自然背景墙":"自然土块",x,104,303,35,18,Controls.Title,true,Center);
                var cells=new TerrainArtCells(5,3);
                foreach(int cell in new[]{0,2,3,4,7,9,12,13})cells.Add(cell);
                cells.Cursor(14,true);
                cells.Collect(0,0,0,0,0,new byte[15]);
                cells.visible.Add(new TerrainArtCells.Stamp{x=0,y=2,slot=0,tone=2});
                var plan=Controls.Rect(root,"Plan",x+14,147,5,3);
                plan.pivot=Vector2.zero;
                plan.anchoredPosition=new Vector2(x+14,-312);
                plan.localScale=new Vector3(55,55,1);
                var image=plan.gameObject.AddComponent<GuidePhoto>().Terrain(wall);
                if(image!=null)plan.gameObject.AddComponent<TerrainArtGraphic>().Show(image,cells.visible,0);
                Caption(root,wall?"修补缺失的天然背景，前景仍可用":"填入空格，形成可挖掘的实心地形",
                    x,349,303,30,16,Controls.Light,true,Center);
            }
            Caption(root,"金色为待建，白色为可放置的预览，红色表示无法放置。",18,378,618,31,15,Controls.Tip,false,Center);
            Caption(root,"在选材面板调整每格用量，范围 1–5000 千克。两种蓝图各自记忆到退出游戏。",18,415,618,29,15,Controls.Label);
            Caption(root,"点「恢复默认」可改回模组设置中的用量。已放置的蓝图不变。",18,443,618,29,15,Controls.Label);
        }

        // The threshold comes from the committed field in this window's draft.
        // The slider below only simulates a dose rate at normal difficulty.
        void RadiationExample(Settings draft) {
            var o=Option.ByKey("RadiationThreshold");
            int[] thresholds={o.Stock,draft.GetOrStock(o)};
            var titles=new[]{"原版阈值","当前设置"};
            var root=Dialog("辐射接触反应",407,"按普通难度演示。实际阈值受难度倍率影响，反应仍遵循游戏原有计时。");
            QualityIcons.Tile(root,"Radiation",18,68,55);
            Caption(root,"拖动吸收速率，对比原版和当前设置。",89,62,533,32,17,Controls.Title,true);
            Caption(root,"只调整不适动作的触发阈值，辐射剂量与辐射病照常计算。",89,95,533,30,15,Controls.Light);
            Controls.Box(root,"Rate",18,139,618,77,Controls.Inset);
            Caption(root,"模拟吸收速率",31,147,210,27,15,Controls.Light);
            var value=Caption(root,"",271,147,348,27,17,Controls.Title,true,TextAlignmentOptions.Right);
            Image fill;
            var slider=Controls.Track(root,24,174,604,out fill);
            fill.color=Controls.Adjusted;
            var status=new TMP_Text[thresholds.Length];
            for(int i=0;i<thresholds.Length;i++) {
                int y=226+56*i;
                Controls.Box(root,"Threshold",18,y,618,49,i==1?Controls.Selected:Controls.Card);
                Caption(root,titles[i],33,y,157,49,16,Controls.Title,i==1);
                Caption(root,Rads(thresholds[i]),194,y,207,49,17,Controls.Label,true,Center);
                status[i]=Caption(root,"",408,y,211,49,16,Controls.Light,true,TextAlignmentOptions.Right);
            }
            System.Action<float> refresh=delegate(float fraction) {
                int rate=Mathf.RoundToInt(fraction*o.Max);
                value.text=Rads(rate);
                for(int i=0;i<thresholds.Length;i++) {
                    bool reached=rate>=thresholds[i];
                    status[i].text=MenuText.T(reached?"达到触发阈值":"未达到阈值");
                    status[i].color=reached?Controls.Tip:Controls.Success;
                }
            };
            slider.SetValueWithoutNotify((float)thresholds[1]/o.Max);
            slider.onValueChanged.AddListener(delegate(float fraction){refresh(fraction);});
            refresh(slider.value);
        }
        static string Rads(int rate) {return rate+MenuText.T(" 拉德/周期");}

        void TextSamples() {
            bool english=MenuText.English || Localization.GetCurrentLanguageCode()!="zh_klei";
            var root=Dialog("显示与文字",english?375:473,"合并卡片保留件数，按实际重量合计。单件重量不同时会标明「单重不一」。");
            Caption(root,"翻译修正",18,60,618,35,17,Controls.Title,true);
            Controls.Box(root,"Correction",18,102,618,57,Controls.Card);
            Caption(root,"Move This Here",33,102,172,57,16,Controls.Label,true);
            Caption(root,english?"gasses":"Hauling Point",205,102,168,57,17,Controls.Light,false,Center);
            QualityIcons.Arrow(root,395,130,20,Controls.Secondary);
            Caption(root,english?"gases":"小纸箱",419,102,188,57,17,Controls.Success,true,Center);
            int y;
            if(english) {
                Caption(root,"英文游戏只校正英文拼写，保留原有语言。",18,166,618,30,15,Controls.Light);
                y=201;
            } else {
                Caption(root,"按钮显示当前状态。点击下方示例切换，不影响游戏中的小纸箱。",18,166,618,31,15,Controls.Light);
                BoxSwitch(root,18,"满载自动移除：",true);
                BoxSwitch(root,333,"移除时释放气液：",false);
                Caption(root,"开启后，装满时自动移除小纸箱。",18,258,303,31,15,Controls.Light,false,Center);
                Caption(root,"关闭时保留瓶装，开启后直接释放。",333,258,303,31,15,Controls.Light,false,Center);
                y=299;
            }
            Caption(root,"按件物品显示重量",18,y+4,618,32,16,Controls.Title,true);
            Photo(root,"Text",18,y+43,618,61);
        }
        void BoxSwitch(Transform root,int x,string title,bool on) {
            TMP_Text state=null;
            System.Action update=delegate {
                state.text=MenuText.T(on?"开启":"关闭");
                state.color=on?Controls.Success:Controls.RGB(255,144,135);
            };
            var button=ui.Button(root,"BoxState","",x,203,303,51,Controls.Neutral,delegate {on=!on;update();});
            int left=151-(title.Length+2)*17/2;
            ui.Text(button.transform,title,left,0,title.Length*17,51,17,Controls.Title,true);
            state=ui.Text(button.transform,"",left+title.Length*17,0,60,51,17,Controls.Success,true);
            update();
        }
    }
}
