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

        void ExuberantExample(Settings draft) {
            int effect=draft.GetOrStock(Option.ByKey("ExuberantEffect"));
            string note=draft.Get("ExuberantNaturalColor")==1?
                "示例已开启「恢复旺盛作物原色」。":
                "示例已开启「恢复旺盛作物原色」。按当前设置，果实仍会染色。";
            var root=Dialog("旺盛变异特效",435,note);
            Caption(root,MenuText.ExuberantName(effect),18,55,220,42,19,Controls.Title,true);
            Caption(root,"幼苗 · 成株 · 密植",244,55,392,42,16,Controls.Light,false,TextAlignmentOptions.Right);
            Photo(root,"Bloom"+effect,18,103,618,258);
        }

        // The threshold comes from the committed field in this window's draft.
        // The slider below only simulates a dose rate at normal difficulty.
        void RadiationExample(Settings draft) {
            var o=Option.ByKey("RadiationThreshold");
            int current=draft.GetOrStock(o);
            bool example=current==o.Stock;
            int[] thresholds={o.Stock,example?o.Example:current};
            var titles=new[]{"原版",example?"调高示例":"当前设置"};
            var root=Dialog("辐射不适动画",572,"拖动滑条只改变预览。这里按普通难度演示，实际触发仍受难度和冷却时间影响。");
            Caption(root,"调高数值，复制人就不会频繁停下、抬手躲避辐射。",18,58,618,32,18,Controls.Title,true,Center);
            Caption(root,"吸收的辐射剂量和患辐射病的风险不变。",18,91,618,26,15,Controls.Light,false,Center);
            var status=new TMP_Text[2];
            var exposure=new TMP_Text[2];
            var photos=new RawImage[2];
            var poses=new Texture[2];
            for(int i=0;i<2;i++) {
                int x=18+i*315;
                Controls.Box(root,"Threshold",x,130,303,292,Controls.Card);
                Caption(root,MenuText.T(titles[i])+" · "+Rads(thresholds[i]),x+6,130,291,39,16,Controls.Title,true,Center);
                photos[i]=Photo(root,i==0?"RadFlinch":"RadNormal",x,169,303,213).GetComponentInChildren<RawImage>(true);
                if(photos[i]!=null)poses[i]=photos[i].texture;
                Controls.Box(root,"Exposure",x+73,355,224,24,new Color(.05f,.06f,.10f,.86f));
                exposure[i]=Caption(root,"",x+75,355,220,24,15,new Color(1f,.56f,.47f),true,Center);
                status[i]=Caption(root,"",x,382,303,40,17,Controls.Light,true,Center);
            }
            Controls.Box(root,"Rate",18,433,618,67,Controls.Inset);
            Caption(root,"模拟吸收速率",31,436,270,27,15,Controls.Light);
            var value=Caption(root,"",309,436,310,27,17,Controls.Title,true,TextAlignmentOptions.Right);
            Image fill;
            var slider=Controls.Track(root,24,463,604,out fill);
            fill.color=Controls.Adjusted;
            System.Action<float> refresh=delegate(float fraction) {
                int rate=Mathf.RoundToInt(fraction*o.Max);
                value.text=Rads(rate);
                for(int i=0;i<thresholds.Length;i++) {
                    bool reached=rate>=thresholds[i];
                    exposure[i].text=(MenuText.English?"Exposure  ":"当前辐射  ")+Rads(rate);
                    if(photos[i]!=null)photos[i].texture=poses[reached?0:1];
                    status[i].text=MenuText.T(reached?"触发不适动画":"不触发动画");
                    status[i].color=reached?Controls.Tip:Controls.Success;
                }
            };
            // Start between the two thresholds so the first view shows the difference.
            slider.SetValueWithoutNotify((float)Mathf.Clamp(140,thresholds[0],thresholds[1]-1)/o.Max);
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
                BoxSwitch(root,18,HaulingLanguage.DropLabel,true);
                BoxSwitch(root,333,HaulingLanguage.SpillLabel,false);
                Caption(root,"开启后，装满时自动移除小纸箱。",18,258,303,31,15,Controls.Light,false,Center);
                Caption(root,"移除时释放瓶内气液，关闭则保留瓶装。",333,258,303,31,15,Controls.Light,false,Center);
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
