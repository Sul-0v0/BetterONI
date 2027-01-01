using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OxygenOptional {
    // The examples never own a settings session. Only the explicit ApplyLight
    // action can pass values back to the window's draft.
    internal sealed partial class QualityGuide {
        readonly Controls ui;
        readonly Transform panel;
        RectTransform overlay;
        const int Width=654;
        const TextAlignmentOptions Center=TextAlignmentOptions.Center;

        internal QualityGuide(Controls ui,Transform panel) {
            this.ui=ui;
            this.panel=panel;
        }
        internal bool Visible { get { return overlay!=null && overlay.gameObject.activeSelf; } }
        internal void Close() {
            if(overlay==null) return;
            enlarged=null;
            pictureHint=false;
            overlay.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(overlay.gameObject);
            overlay=null;
        }
        internal void Show(string key,Settings draft,System.Action<int,int> applyLight) {
            Close();
            if(key=="Light") Light(draft,applyLight);
            else if(key=="Terrain") TerrainExample();
            else if(key=="WallCover") WallExample(draft);
            else if(key=="ExuberantEffect") ExuberantExample(draft);
            else if(key=="Radiation") RadiationExample(draft);
            else if(key=="Drag") DragDetails();
            else if(key=="LiquidAppearance") CompareLiquids();
            else if(key=="StationOrders") Orders();
            else if(key=="Text") TextSamples();
            else Examples(key,draft);
        }

        // Both captures use the same camera. Each wall spans two of the
        // seven columns. The exposed column is a fixed reference.
        void WallExample(Settings draft){
            var root=Dialog("墙板遮挡管线",625,"点击上方墙板名称试切换。示例不会修改设置。");
            var visible=root.gameObject.AddComponent<GuidePhoto>().Load("WallVisible");
            var masked=root.gameObject.AddComponent<GuidePhoto>().Load("WallMasked");
            if(visible==null || masked==null) return;
            Caption(root,"无墙",19,59,88,43,15,Controls.Light,true,Center);
            Controls.Box(root,"PhotoBorder",17,109,620,444,Controls.Black);
            var reference=Controls.Rect(root,"Exposed",19,111,88,440).gameObject.AddComponent<RawImage>();
            reference.texture=visible;
            reference.uvRect=new Rect(0,0,1f/7f,1);
            reference.raycastTarget=false;
            bool wall=draft.Get("WallHidesUtilities")==1,plate=draft.Get("PlateHidesUtilities")==1;
            bool glass=draft.Get("GlassHidesUtilities")==1;
            WallSample(root,visible,masked,0,"干板墙",wall);
            WallSample(root,visible,masked,1,"变温板",plate);
            WallSample(root,visible,masked,2,"玻璃背景墙",glass || (!wall && !plate));
        }
        void WallSample(RectTransform root,Texture visible,Texture masked,int i,string title,bool hide){
            int x=107+i*176;
            var image=Controls.Rect(root,"WallSample"+i,x,111,176,440).gameObject.AddComponent<RawImage>();
            image.uvRect=new Rect((1+2*i)/7f,0,2f/7f,1);
            image.raycastTarget=false;
            Button button=null;
            System.Action draw=delegate {
                image.texture=hide?masked:visible;
                button.targetGraphic.color=hide?Controls.Mint:Controls.Neutral;
            };
            button=ui.Button(root,"WallButton"+i,"",x+2,59,172,43,Controls.Neutral,delegate{hide=!hide;draw();});
            Caption(button.transform,title,2,0,168,43,16,Controls.Title,true,Center);
            draw();
        }

        void CompareLiquids() {
            var root=Dialog("液体外观",425,"拖动滑块比较历史实机截图，实际效果以游戏画面为准。");
            Caption(root,"U58 外观",17,55,300,32,16,Controls.Success,true);
            Caption(root,"当前外观",337,55,300,32,16,Controls.Title,true,TextAlignmentOptions.Right);
            root.gameObject.AddComponent<LiquidReference>().Build(root);
            Caption(root,"熔融铌",17,279,155,30,15,Controls.Light,true,Center);
            Caption(root,"原油",172,279,155,30,15,Controls.Light,true,Center);
            Caption(root,"熔融铁",327,279,155,30,15,Controls.Light,true,Center);
            Caption(root,"水和污染水",482,279,155,30,15,Controls.Light,true,Center);
        }

        void DragDetails() {
            var root=Dialog("框选辅助",628,"示例按已建成的门和砖计算。施工蓝图下的空格仍计入面积。",details:true);
            Caption(root,"用挖掘、拆除或取消工具框选。框内显示尺寸和总格数，鼠标旁显示可用房间面积。",19,54,616,38,16,Controls.Title);
            Photo(root,"Drag",18,94,618,268);
            Caption(root,"16 × 6 共 96 格，扣除门 2 格、砖和网格砖各 1 格",19,366,433,34,16,Controls.Title,true);
            Caption(root,"可用房间面积 92 格",449,366,186,34,17,DragAssist.AreaGreen,true,TextAlignmentOptions.Right);
            Controls.Line(root,327,404,616,1,0,Controls.Divider);
            Caption(root,"开启「显示可用房间面积」后，扣除实心地形、砖块和门。门打开也占格。",19,411,616,25,15,Controls.RGB(191,233,205));
            Caption(root,"梯子、种植箱等普通设备所在的格子照算。遇到迷雾时只统计已探明的部分。",19,436,616,25,15,Controls.Label);
            Caption(root,"跨房间时显示框内合计。房间是否封闭、能否认定为畜舍或农场，请看房间概览。",19,461,616,25,15,Controls.Label);
            Caption(root,"外观和移镜",19,491,616,24,17,Controls.Title,true);
            Caption(root,"尺寸文字默认随选框变色。锁定后可单独选色或输入六位色码，默认白色。",19,515,616,24,15,Controls.Label);
            Caption(root,"开启贴边自动移镜后，拖得越靠近边缘，镜头移动越快。移回画面内就停。",19,539,616,24,15,Controls.Label);
        }

        RectTransform Dialog(string title,int height,string hint="",bool apply=false,bool details=false) {
            var root=BeginDialog(title,details);
            FinishDialog(root,height,hint,apply);
            return root;
        }
        RectTransform BeginDialog(string title,bool details=false) {
            overlay=Controls.Rect(panel,"QualityGuide",0,0,0,0);
            Controls.Stretch(overlay);
            var shade=Controls.Box(overlay,"Backdrop",0,0,0,0,new Color(.025f,.034f,.065f,.78f));
            Controls.Stretch(shade.rectTransform);
            shade.raycastTarget=true;
            var dismiss=shade.gameObject.AddComponent<Button>();
            Controls.FocusStyle(dismiss,shade);
            dismiss.transition=Selectable.Transition.None;
            NativeUI.Click(dismiss);
            dismiss.onClick.AddListener(Close);
            var root=(RectTransform)Controls.Panel(overlay,"Dialog",0,0,Width,0,Controls.Slate,3).transform.parent;
            root.anchorMin=root.anchorMax=root.pivot=Vector2.one*.5f;
            root.anchoredPosition=Vector2.zero;
            root.GetComponent<Image>().raycastTarget=true;
            Controls.Box(root,"Header",3,3,Width-6,46,Controls.Heading);
            string heading=MenuText.English?MenuText.T(title)+(details?" · Details":" · Example"):
                (details?title+" · 详细说明":title+"示意");
            ui.Text(root,heading,18,2,407,46,18,Controls.Title,true);
            ui.Button(root,"CloseGuide","×",606,9,34,33,Controls.Neutral,Close,25);
            return root;
        }
        void FinishDialog(RectTransform root,int height,string hint,bool apply=false) {
            root.sizeDelta=new Vector2(Width,height);
            Controls.Box(root,"Footer",3,height-60,Width-6,57,Controls.Dialog);
            Controls.Line(root,Width/2,height-60,Width-6,2,0,Controls.Black);
            if(hint.Length>0)
                Caption(root,hint,18,height-56,apply?414:512,49,14,Controls.Light).textWrappingMode=TextWrappingModes.Normal;
            ui.Button(root,"DismissGuide",MenuText.English?"Close":"关闭",apply?444:542,height-49,94,36,Controls.Neutral,Close);
        }
        TextMeshProUGUI Caption(Transform p,string text,int x,int y,int w,int h,int size,Color color,
                bool bold=false,TextAlignmentOptions align=TextAlignmentOptions.Left) {
            var label=ui.Text(p,text,x,y,w,h,size,color,bold,align);
            label.enableAutoSizing=true;
            label.fontSizeMin=13; label.fontSizeMax=size;
            label.overflowMode=TextOverflowModes.Ellipsis;
            return label;
        }

        // Four captures from a paused, powered room. Cross-fade the two controls
        // independently with source-over blending, sharing the original texture.
        static void Blend(RawImage image,float alpha) {
            if(image!=null) image.color=new Color(1,1,1,Mathf.Clamp01(alpha));
        }
        static RawImage Lamp(Transform parent,string key) {
            var texture=parent.gameObject.AddComponent<GuidePhoto>().Load("Light"+key);
            return texture==null?null:Fit(parent,texture,334,92,304,162);
        }
        void Light(Settings draft,System.Action<int,int> apply) {
            int night=draft.Get("NightLightPercent"),glare=draft.Get("LampGlarePercent");
            if(night==0 && glare==0) {
                night=Option.ByKey("NightLightPercent").Example;
                glare=Option.ByKey("LampGlarePercent").Example;
            }
            var root=Dialog("光线修改",460,"滑块在同一房间的实机截图之间渐变。照明范围和勒克斯值不变。",apply:true,details:true);
            ui.Text(root,"原版夜晚",14,51,308,38,15,Controls.Light,true,Center);
            ui.Text(root,"调整后",332,51,308,38,15,Controls.Success,true,Center);
            var original=Lamp(root,"Night");
            if(original!=null) Fit(root,original.texture,16,92,304,162);
            var day=Lamp(root,"Day");
            var nightDim=Lamp(root,"NightDim");
            var dayDim=Lamp(root,"DayDim");
            System.Action refresh=delegate {
                float a=night*.01f,b=glare*.01f;
                Blend(day,a);
                Blend(nightDim,a*b>=1?0:b*(1-a)/(1-a*b));
                Blend(dayDim,a*b);
            };
            Controls.Box(root,"Readings",16,268,622,119,Controls.Card);
            Controls.Line(root,327,327,594,1,0,Controls.Divider);
            LightRow(root,268,"NightLightPercent","夜间灯光","减轻夜色",night,delegate(int n) {
                night=n;
                refresh();
            });
            LightRow(root,328,"LampGlarePercent","物品光","减弱建筑光晕",glare,delegate(int n) {
                glare=n;
                refresh();
            });
            ui.Button(root,"ApplyLight","采用数值",546,411,92,36,Controls.Rose,delegate {
                Close();
                if(apply!=null) apply(night,glare);
            });
        }
        void LightRow(Transform parent,int top,string key,string name,string help,int value,System.Action<int> update) {
            var row=Controls.Rect(parent,key,16,top,622,59);
            QualityIcons.Tile(row,key,12,8,43);
            ui.Text(row,name,68,6,132,25,17,Controls.Title,true);
            ui.Text(row,help,68,30,132,23,14,Controls.Light);
            var option=Option.ByKey(key);
            Image fill;
            var slider=Controls.Track(row,204,14,248,out fill);
            Controls.Panel(row,"Number",500,13,68,34,Controls.Inset).transform.parent.GetComponent<Image>().color=Controls.Edge;
            var reading=ui.Text(row,"",500,13,68,34,16,Controls.Title,true,Center);
            reading.name="Reading";
            System.Action<int> refresh=null;
            var minus=ui.Button(row,"Minus","−",461,13,34,34,Controls.Neutral,delegate { refresh(value-option.Step); },21);
            var plus=ui.Button(row,"Plus","+",573,13,34,34,Controls.Neutral,delegate { refresh(value+option.Step); },21);
            refresh=delegate(int n) {
                value=option.Clamp(n);
                reading.text=value+"%";
                slider.SetValueWithoutNotify(option.Position(value));
                minus.interactable=value>option.Min;
                plus.interactable=value<option.Max;
                fill.color=value==0?Controls.Original:Controls.Adjusted;
                update(value);
            };
            slider.onValueChanged.AddListener(delegate(float fraction) { refresh(option.At(fraction)); });
            refresh(value);
        }

        void Orders() {
            var root=Dialog("微芯片与微肥",628,"切换产品和生产方式，查看订单与可用库存的计算。示例不会实际下单。");
            var chipImage=Photo(root,"StationChip",18,326,618,230);
            var farmImage=Photo(root,"StationFarm",18,326,618,230);
            bool farm=false,continuous=false;
            System.Action refresh=null;
            var chip=ui.Button(root,"Chip","",18,64,305,44,Controls.Rose,delegate { farm=false; refresh(); });
            var fert=ui.Button(root,"Fertilizer","",331,64,305,44,Controls.Neutral,delegate { farm=true; refresh(); });
            QualityIcons.Place(chip.transform,"PowerStationTools",100,4,36);
            QualityIcons.Place(fert.transform,"FarmStationTools",108,4,36);
            ui.Text(chip.transform,"微芯片",141,0,95,44,16,Controls.Label,true);
            ui.Text(fert.transform,"微肥",148,0,94,44,16,Controls.Label,true);
            Controls.Box(root,"Order",18,120,618,102,Controls.Card);
            var products=new RectTransform[2];
            for(int i=0;i<2;i++) {
                products[i]=Controls.Rect(root,"Product",32,134,46,46);
                Controls.Panel(products[i],"Tile",0,0,46,46,Controls.Inset);
                QualityIcons.Place(products[i],i==0?"PowerStationTools":"FarmStationTools",0,0,46);
            }
            var station=ui.Text(root,"",88,132,224,26,18,Controls.Title,true);
            var product=ui.Text(root,"",88,158,224,23,14,Controls.Light);
            var finite=ui.Button(root,"Finite","生产 5 枚",421,139,96,36,Controls.Rose,delegate { continuous=false; refresh(); },15);
            var repeat=ui.Button(root,"Continuous","持续生产",524,139,96,36,Controls.Neutral,delegate { continuous=true; refresh(); },15);
            var batch=finite.GetComponentInChildren<TMP_Text>();
            var description=Caption(root,"",32,184,586,28,15,Controls.Light);
            Controls.Box(root,"Inventory",18,234,618,80,Controls.Inset);
            var amounts=new TMP_Text[3];
            var captions=new[]{"可达库存","已预留","可用库存"};
            for(int i=0;i<3;i++) {
                ui.Text(root,captions[i],36+i*206,245,170,24,14,Controls.Light,false,Center);
                amounts[i]=ui.Text(root,"",36+i*206,268,170,34,20,i==2?Controls.Success:Controls.Title,true,Center);
            }
            ui.Text(root,"−",210,257,28,34,22,Controls.Edge,true,Center);
            ui.Text(root,"=",416,257,28,34,22,Controls.Edge,true,Center);
            refresh=delegate {
                chip.targetGraphic.color=farm?Controls.Neutral:Controls.Rose;
                fert.targetGraphic.color=farm?Controls.Rose:Controls.Neutral;
                finite.targetGraphic.color=continuous?Controls.Neutral:Controls.Rose;
                repeat.targetGraphic.color=continuous?Controls.Rose:Controls.Neutral;
                products[0].gameObject.SetActive(!farm);
                products[1].gameObject.SetActive(farm);
                chipImage.SetActive(!farm);
                farmImage.SetActive(farm);
                string unit=MenuText.English?"":farm?" 份":" 枚";
                station.text=MenuText.T(farm?"农业站":"电控站");
                product.text=MenuText.T(farm?"微肥订单":"微芯片订单");
                batch.text=MenuText.T(farm?"生产 5 份":"生产 5 枚");
                description.text=MenuText.T(continuous?"有原料时持续制作，订单设为 0 可停止。":
                    farm?"制作 5 份微肥后自动停止。":"制作 5 枚微芯片后自动停止。");
                int total=farm?8:10,reserved=farm?2:3;
                amounts[0].text=total+unit;
                amounts[1].text=reserved+unit;
                amounts[2].text=(total-reserved)+unit;
            };
            refresh();
        }

        sealed class Example {
            internal readonly string Icon,Title,Action,Effect;
            internal Example(string icon,string title,string action,string effect) {
                Icon=icon; Title=title; Action=action; Effect=effect;
            }
        }
        void Steps(string title,string hint,int height,string[] photos,params Example[] rows) {
            var root=BeginDialog(title);
            int top=63;
            foreach(var row in rows)
                if(row!=null) top+=Step(root,top,row)+11;
            // Leave room for the footer. Tall examples reduce the thumbnail only,
            // and the player can still open the original full-size capture.
            height=Math.Min(height,746-top-74);
            int width=630/photos.Length-12;
            for(int i=0;i<photos.Length;i++)
                Photo(root,photos[i],18+i*(width+12),top,width,height);
            FinishDialog(root,top+height+74,hint);
        }
        TextMeshProUGUI StepText(Transform row,string text,int left,int width,int size,Color color,bool bold) {
            var label=ui.Text(row,text,left,0,width,0,size,color,bold,TextAlignmentOptions.MidlineLeft);
            label.enableAutoSizing=false;
            label.overflowMode=TextOverflowModes.Overflow;
            label.textWrappingMode=TextWrappingModes.Normal;
            label.rectTransform.sizeDelta=new Vector2(width,Mathf.Ceil(label.preferredHeight));
            return label;
        }
        static void CenterText(TMP_Text label,float center) {
            var box=label.rectTransform;
            box.anchoredPosition=new Vector2(box.anchoredPosition.x,box.sizeDelta.y*.5f-center);
        }
        int Step(Transform root,int top,Example step) {
            const int gap=6,padding=10;
            var row=Controls.Box(root,"Example",18,top,618,0,Controls.Card).rectTransform;
            var title=StepText(row,step.Title,77,226,17,Controls.Title,true);
            var action=StepText(row,step.Action,77,226,15,Controls.Light,false);
            var result=StepText(row,step.Effect,345,259,15,Controls.Success,true);
            // Measure the wrapped left stack and right paragraph independently.
            // Both use the same midpoint as the icon and arrow, regardless of line count.
            float titleH=title.rectTransform.sizeDelta.y,actionH=action.rectTransform.sizeDelta.y;
            float content=Mathf.Max(titleH+gap+actionH,result.rectTransform.sizeDelta.y);
            int center=Math.Max(41,Mathf.CeilToInt(content*.5f)+padding);
            row.sizeDelta=new Vector2(618,center*2);
            CenterText(title,center-(actionH+gap)*.5f);
            CenterText(action,center+(titleH+gap)*.5f);
            CenterText(result,center);
            QualityIcons.Tile(row,step.Icon,14,center-24,48);
            QualityIcons.Arrow(row,319,center,20,Controls.Secondary);
            return center*2;
        }
        void BuildExamples() {
            var root=Dialog("建造偏好",492,"复制已有建筑时，优先沿用它的外观和建材。收藏栏跨存档保留。",details:true);
            var keys=new[]{"Facade","Material","Favorites"};
            var titles=new[]{"记住默认外观","记住默认建材","收藏常用建筑"};
            var actions=new[]{"选外观，点「设为默认」","选材后点「设为默认建材」","选中砖块，点左下角「收藏」"};
            var results=new[]{"再造干板墙时沿用外观","再造梯子时沿用建材","每页 5 个，最多 2 页"};
            for(int i=0;i<keys.Length;i++) {
                int x=18+210*i;
                Caption(root,titles[i],x,59,198,32,17,Controls.Title,true,Center);
                Photo(root,keys[i],x,99,198,252);
                Caption(root,actions[i],x,360,198,28,15,Controls.Label,false,Center);
                Caption(root,results[i],x,388,198,28,15,Controls.Success,true,Center);
            }
        }
        // Keep the label and outcome aligned with their own screenshot.
        void Sample(Transform root,int column,int y,int height,string title,string photo,string result,Color color) {
            int x=18+315*column;
            Caption(root,title,x,y,303,32,17,Controls.Title,true,Center);
            Photo(root,photo,x,y+38,303,height);
            Caption(root,result,x,y+height+44,303,30,16,color,true,Center);
        }
        void WireExample() {
            var root=Dialog("定位电路薄弱处",636,"只有混接不同额定功率的电路才显示按钮。接合板也参与比较。",details:true);
            Photo(root,"Locator",18,64,218,167);
            Caption(root,"选中混接电路上的电线或桥",256,66,380,32,18,Controls.Title,true);
            Caption(root,"点击详情面板的「定位电路薄弱处」。",256,106,380,28,16,Controls.Label);
            Caption(root,"这条电路混用了 1 千瓦和 2 千瓦的部件。",256,135,380,28,16,Controls.Label);
            Caption(root,"每点一次，镜头移到下一处 1 千瓦的部件。",256,175,380,32,16,Controls.Success,true);
            Controls.Line(root,327,245,616,1,0,Controls.Divider);
            Caption(root,"第一次点击",18,269,134,29,16,Controls.Light,false,Center);
            Caption(root,"定位电线",18,300,134,32,18,Controls.Title,true,Center);
            Photo(root,"WeakWire",162,257,474,122);
            Caption(root,"再次点击",18,409,134,29,16,Controls.Light,false,Center);
            Caption(root,"定位电线桥",18,440,134,32,18,Controls.Title,true,Center);
            Photo(root,"WeakBridge",162,397,474,122);
            Caption(root,"白色箭头指向当前选中的部件。继续点击可循环查看。",18,532,618,30,15,Controls.Light,false,Center);
        }
        void PressureExample() {
            var root=Dialog("高压气体概览",461,"在氧气概览勾选「高压气体」即可显示。",details:true);
            Photo(root,"GasKey",18,63,268,52);
            var green=GasRange.DashColor;
            Caption(root,"绿色虚线圈出每格超过 4 千克的气体",302,59,337,30,18,green,true);
            Caption(root,"气体流动时，虚线跟着高压区域移动。",302,90,337,28,16,Controls.Label);
            Photo(root,"HighGas",18,130,618,204);
            Caption(root,"氢气  6 千克/格",18,343,206,36,16,green,true,Center);
            Caption(root,"氧气  4 千克/格",224,343,206,36,16,Controls.Label,true,Center);
            Caption(root,"氧气  局部 4.01 千克/格",430,343,206,36,16,green,true,Center);
        }
        void SpeciesExample() {
            var root=Dialog("小动物传感器物种筛选",657,"默认全选，按原版规则计数。全部取消后计 0，勾选最上方一项可恢复全选。",details:true);
            Caption(root,"选中传感器，展开「小动物」或「小动物蛋」，分别勾选成体、幼体和蛋。",18,55,618,34,16,Controls.Title);
            Caption(root,"只选好吃哈奇成体 · 2 只",18,91,302,34,17,Controls.Label,true,Center);
            Caption(root,"只选好吃哈奇蛋 · 1 枚",334,91,302,34,17,Controls.Label,true,Center);
            Photo(root,"Species",34,131,271,455);
            Photo(root,"Counts",350,131,271,455);
        }
        void ToolFilterExample() {
            var root=Dialog("记住工具筛选",489,"概览中的临时筛选不会覆盖已保存的选择。",details:true);
            string suffix=MenuText.English?"En":"";
            Caption(root,"挖掘和拆除分别记住上次的筛选",18,59,618,35,21,Controls.Title,true,Center);
            Caption(root,"切换工具或重启游戏后自动恢复，不用重新勾选。",18,94,618,30,17,Controls.Success,true,Center);
            Controls.Line(root,327,138,616,1,0,Controls.Divider);
            Caption(root,"重启后 · 挖掘",18,152,303,30,17,Controls.Label,true,Center);
            Caption(root,"重启后 · 拆除",333,152,303,30,17,Controls.Label,true,Center);
            Photo(root,"DigFilters"+suffix,59,188,221,226);
            Photo(root,"DeconstructFilters"+suffix,374,188,221,226);
        }
        void Examples(string key,Settings draft) {
            RectTransform root;
            switch(key) {
            case "Build":
                BuildExamples();
                break;
            case "RememberToolFilters":
                ToolFilterExample();
                break;
            case "FilterOutlets":
                root=Dialog("筛选器出口标注",422,"清空筛选后，绿色出口会显示「全部气体」或「全部液体」。",details:true);
                Caption(root,"在对应的管道概览中选中筛选器，查看出口旁的物质名称。",18,56,618,34,16,Controls.Title);
                Sample(root,0,90,154,"通风概览 · 筛选氧气","GasPorts","黄色出口送出氧气",Controls.RGB(255,191,78));
                Sample(root,1,90,154,"水管概览 · 筛选污染水","LiquidPorts","黄色出口送出污染水",Controls.RGB(255,191,78));
                Caption(root,"绿色出口送出其余气体",18,316,303,30,16,Controls.Success,true,Center);
                Caption(root,"绿色出口送出其余液体",333,316,303,30,16,Controls.Success,true,Center);
                break;
            case "WireLocator":
                WireExample();
                break;
            case "HighGasOverlay":
                PressureExample();
                break;
            case "CritterSpecies":
                SpeciesExample();
                break;
            case "RefineryForecast":
                root=Dialog("精炼器出液预估",410,"温度按下一批冷却液估算。混用多种冷却液时会显示温度范围。",details:true);
                Caption(root,"在金属精炼器选炼钢配方，向下滚到「效果」。两次都用 400 千克水。",18,56,618,38,16,Controls.Title);
                Sample(root,0,99,155,"进水 20°C","CoolSteel","预计出液 76°C",Controls.Success);
                Sample(root,1,99,155,"进水 80°C","HotSteel","预计出液 136°C，有相变风险",Controls.Tip);
                break;
            case "SpaceCargo":
                root=Dialog("航天物流",510,"退料前可核对清单，辐射粒子会保留。装卸诊断只显示当前条件，不会搬运物料。",details:true);
                Sample(root,0,62,302,"星际发射器 · 退回物料","RailGun","确认后，物料落在发射器旁",Controls.Success);
                Sample(root,1,62,302,"火箭平台 · 装卸诊断","Cargo","卸载口未运作，也未允许水通过",Controls.Tip);
                break;
            case "Copy":
                Steps("复制设置","只对同类建筑生效。已安排的重建不会因重复粘贴而取消。",273,
                    new[]{"Copy"},
                    new Example("CopyFacade","同步外观","从一张床复制设置，框选其他床","所选床铺换成来源床的外观"),
                    new Example("CopyRebuild","安排重建","给一段梯子安排换料重建后复制","其他梯子也按相同材料安排重建"));
                break;
            case "BuildPinyin":
                Steps("建造模糊搜索","简体中文游戏中，可在建造菜单输入别名、英文、拼音或拼音首字母。",275,
                    new[]{"BuildPinyin","BuildAlias"},
                    new Example(key,"拼音首字母","输入 zndc","找到智能蓄电池"),
                    new Example(key,"常用别名","输入玻璃砖","找到窗户砖"));
                break;
            case "BulkHideIcons":
                Steps("批量隐藏图标","需同时开启「批量操作工具」和「隐藏提示」模组。",326,
                    new[]{"BulkHideIcons"},
                    new Example(key,"批量操作工具","选择「隐藏图标」并框选建筑","一次隐藏多座建筑的图标"));
                break;
            case "Notify":
                bool particle=Entry.Available(Option.ByKey("ParticleInjury"));
                Steps("通知与警报","默认保留小动物的饥饿提醒。开启后，复制人的饥饿警报仍照常显示。",264,
                    particle?new[]{"Hunger","Notify"}:new[]{"Hunger"},
                    new Example("CritterHunger",Option.ByKey("CritterHunger").Name,"开启后遇到饥饿的小动物","保留饥饿状态，省去左侧通知"),
                    particle?new Example("ParticleInjury","高能粒子击伤提醒","同一人 8 秒内多次被击伤","合并提醒，点击可定位受伤者"):null);
                break;
            case "Idle":
                Steps("空闲走动","开启就近走动后生效，设为 0 秒可取消等待。紧急归还和避险照常。",300,
                    new[]{"Idle"},
                    new Example("NearIdle","就近走动","复制人暂时没有工作","优先在附近舒适的位置走动"),
                    new Example("SuitReturnSeconds","空闲时归还气压服","穿着气压服，暂无新任务",
                        "在附近等待设定的游戏秒数，\n仍无新任务再归还气压服"));
                break;
            case "Space":
                Steps("星图显示","新名称保存在当前存档中，最多可输入 24 个字符。",220,
                    new[]{"Space","EngineIcons"},
                    new Example("RenameWorld","星球改名","右键点击星球列表里的名称","可改名为「金属基地」"),
                    new Example("EngineIcons","星图显示火箭引擎","在星图上找到航行中的火箭","从火箭下方的图标辨认引擎"));
                break;
            case "Return":
                Steps("返航安排","原床已被占用或复制人已有新床时，保持原有分配。",261,
                    new[]{"Bed","Return"},
                    new Example("ReturnBed","返航找回原床","原床空闲、可用且可以到达","返航后重新分配原床"),
                    new Example("UnloadArtifacts","集中卸下工艺品","落地后点「卸下工艺品」并确认","一起下达多件工艺品的卸载指令"));
                break;
            case "EmptyBottles":
                Steps("批量清空液瓶","移动过、内容变化或已有清空指令的瓶子会被跳过。",253,
                    new[]{"EmptyBottles"},
                    new Example(key,"以一瓶水为样本","点「框选同种液瓶」，框住混合区","选中 2 瓶水，跳过 1 瓶污染水"),
                    new Example(key,"核对瓶数和总质量","两瓶水分别重 12 千克和 8 千克","确认后下令清空 20 千克水"));
                break;
            case "NaturalSeeds":
                Steps("自然植株","在耕牧菜单点击毛刺花图标，选种后放置蓝图。送达时若位置被堵，会退回种子。",224,
                    new[]{"NaturalMenu","NaturalSeeds","NaturalVine"},
                    new Example(key,"直立植物","将六角根蓝图放在天然地面上","复制人送达所需果实后直接种下"),
                    new Example(key,"垂吊植物","改选火椒，蓝图随之切换","放在天然顶壁下，留出生长空间"));
                break;
            case "FallingSand":
                Steps("坠落物补挖","左图为坠落前，右图为落地后的补挖标记。同时启用 Falling Sand 时，由它安排补挖。",360,
                    new[]{"FallingBefore","FallingAfter"},
                    new Example(key,"复制人挖掘","以优先级 8 挖开沙层下的支撑","在落点安排优先级 8 的挖掘"),
                    new Example(key,"其他原因坠落","自动采矿、开门或陨石撞击","保留原有指令，不追加补挖"));
                break;
            case "NeuralVacillator":
                Steps("神经振荡选择","若已启用 ChooseNeuralVacillator，选项由它提供，结果仍会暂停显示。",271,
                    new[]{"NeuralChoice","NeuralResult"},
                    new Example(key,"选择特质","复制人完成神经振荡","指定一项未获得的特质或随机选择"),
                    new Example(key,"确认结果","在暂停期间查看特质效果","确认后恢复振荡前的暂停状态"));
                break;
            case "AutoCompost":
                Steps("自动堆肥","初始不选任何种类。取消勾选后，已有的堆肥标记可以手动撤销。",204,
                    new[]{"AutoCompost"},
                    new Example(key,"只选一种原料","在堆肥堆的「自动收料」中勾选","为本星地面上的同类物品标记堆肥"),
                    new Example(key,"后续掉落","同种物品再次掉到地面","自动添加堆肥标记"));
                break;
            case "RoomReasons":
                Steps("房间类型变化","在房间概览中查看自然保护区的判定。这里只解释结果，房型规则照旧。",366,
                    new[]{"RoomReasons"},
                    new Example(key,"自然保护区未达标","已有公园标识，缺少野生植物","指出一项未满足的条件"),
                    new Example(key,"同时满足两种房型的条件","自然保护区和实验室发生冲突","查看房型冲突或优先级说明"));
                break;
            case "PillAnimation":
                Steps("服药动作","仅修正服药动画，药效和服药条件照旧。",331,
                    new[]{"PillAnimation"},
                    new Example(key,"复制人服用药丸","取药后开始服药","连续完成一次服药动作"));
                break;
            case "BlockedLaunch":
                Steps("定位发射阻挡","点击时会重新检查发射通道。阻挡已清除时，镜头留在原处。",444,
                    new[]{"BlockedLaunch"},
                    new Example(key,"火箭上方有一格方块挡路","点击发射通道受阻的提示","镜头移到阻挡格，红框标出位置"));
                break;
            }
        }
    }
}
