using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OxygenOptional {
    // The examples never own a settings session. Only the explicit ApplyLight
    // action can pass values back to the window's draft.
    internal sealed class QualityGuide {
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
            overlay.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(overlay.gameObject);
            overlay=null;
        }
        internal void Show(string key,Settings draft,System.Action<int,int> applyLight) {
            Close();
            if(key=="Light") Light(draft,applyLight);
            else if(key=="StationOrders") Orders();
            else if(key=="Text") TextSamples();
            else Examples(key,draft);
        }

        RectTransform Dialog(string title,int height,string hint="",bool apply=false) {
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
            var root=(RectTransform)Controls.Panel(overlay,"Dialog",0,0,Width,height,Controls.Slate,3).transform.parent;
            root.anchorMin=root.anchorMax=root.pivot=Vector2.one*.5f;
            root.anchoredPosition=Vector2.zero;
            root.GetComponent<Image>().raycastTarget=true;
            Controls.Box(root,"Header",3,3,Width-6,46,Controls.Heading);
            ui.Text(root,title+"示意",18,2,546,46,18,Controls.Title,true);
            var x=ui.Button(root,"CloseGuide","",606,9,34,33,Controls.Neutral,Close);
            Controls.Line(x.transform,17,16.5f,17,3,45,Controls.Label);
            Controls.Line(x.transform,17,16.5f,17,3,-45,Controls.Label);
            Controls.Box(root,"Footer",3,height-60,Width-6,57,Controls.Dialog);
            Controls.Line(root,Width/2,height-60,Width-6,2,0,Controls.Black);
            if(hint.Length>0) Caption(root,hint,18,height-56,apply?414:512,49,14,Controls.Light);
            ui.Button(root,"DismissGuide","关闭",apply?444:542,height-49,94,36,Controls.Neutral,Close);
            return root;
        }
        TextMeshProUGUI Caption(Transform p,string text,int x,int y,int w,int h,int size,Color color,
                bool bold=false,TextAlignmentOptions align=TextAlignmentOptions.Left) {
            var label=ui.Text(p,text,x,y,w,h,size,color,bold,align);
            label.enableAutoSizing=true;
            label.fontSizeMin=13; label.fontSizeMax=size;
            label.overflowMode=TextOverflowModes.Ellipsis;
            return label;
        }
        static void Arrow(Transform p,int x,int y) {
            Controls.Line(p,x,y,20,2,0,Controls.Edge);
            Controls.Line(p,x+6,y-4,11,2,-45,Controls.Edge);
            Controls.Line(p,x+6,y+4,11,2,45,Controls.Edge);
        }

        // Both rooms use the same local building sprites. Only the opacity of
        // two images changes during a drag. No world, shader or light is touched.
        static Sprite halo;
        static Sprite Halo() {
            if(halo!=null) return halo;
            const int w=152,h=81;
            var texture=new Texture2D(w,h,TextureFormat.RGBA32,false);
            texture.name="OO lamp preview";
            texture.hideFlags=HideFlags.HideAndDontSave;
            texture.wrapMode=TextureWrapMode.Clamp;
            var pixels=new Color32[w*h];
            for(int y=0;y<h;y++) for(int x=0;x<w;x++) {
                float dx=x-78f,dy=y-53f;
                float r2=dx*dx+dy*dy;
                float core=Mathf.Exp(-r2/78f);
                float bloom=Mathf.Exp(-r2/580f);
                pixels[y*w+x]=new Color(1,.925f+.075f*core,.64f+.31f*core,
                    Mathf.Min(1,.48f*core+.79f*bloom));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false,true);
            halo=Sprite.Create(texture,new Rect(0,0,w,h),Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
            halo.hideFlags=HideFlags.HideAndDontSave;
            return halo;
        }
        static void Room(Transform parent,int x,out Image tint,out Image glow) {
            var frame=Controls.Box(parent,"Room",x,90,308,166,Controls.Black);
            var scene=Controls.Box(frame.transform,"Wall",2,2,304,162,Controls.RGB(119,160,168)).transform;
            var seam=Controls.RGB(93,134,146);
            var edge=Controls.RGB(48,52,61);
            for(int i=1;i<7;i++) Controls.Box(scene,"Joint",43*i,0,1,133,seam);
            for(int i=1;i<=3;i++) Controls.Box(scene,"Joint",0,41*i,304,1,seam);
            Controls.Box(scene,"Pipe",0,16,304,13,edge);
            Controls.Box(scene,"Copper",0,18,304,9,Controls.RGB(208,142,99));
            Controls.Box(scene,"Rim",0,18,304,3,Controls.RGB(255,203,151));
            for(int i=0;i<3;i++) Controls.Panel(scene,"Joint",39+i*107,11,14,23,Controls.RGB(152,146,134));
            Controls.Box(scene,"Base",0,132,304,30,edge);
            for(int i=0;i<8;i++) {
                int left=i*38+1;
                Controls.Box(scene,"Tile",left,134,36,26,Controls.RGB(122,121,135));
                Controls.Box(scene,"Trim",left,134,36,5,Controls.RGB(208,202,193));
                Controls.Box(scene,"Shadow",left+3,155,30,3,Controls.RGB(84,83,98));
            }
            QualityIcons.Place(scene,"PrickleFlower",9,40,97);
            QualityIcons.Place(scene,"StorageLocker",202,30,107);
            if(!QualityIcons.Place(scene,"FloorLamp",94,19,118)) {
                Controls.Panel(scene,"Stand",146,59,12,71,Controls.Neutral);
                Controls.Panel(scene,"Foot",129,120,46,12,Controls.Neutral);
                Controls.Box(scene,"Bulb",140,42,32,32,Controls.RGB(255,245,188),true);
                Controls.Panel(scene,"Shade",130,38,51,14,Controls.Rose);
            }
            tint=Controls.Box(scene,"Night",0,0,304,162,new Color(.06f,.09f,.24f,.68f));
            glow=Controls.Box(scene,"Glow",0,0,304,162,new Color(1,1,1,.91f));
            glow.sprite=Halo();
        }
        void Light(Settings draft,System.Action<int,int> apply) {
            int night=draft.Get("NightLightPercent"),glare=draft.Get("LampGlarePercent");
            if(night==0 && glare==0) { night=50; glare=70; }
            var root=Dialog("光线修改",460,"仅模拟视觉变化，照明范围和勒克斯值不变。",true);
            ui.Text(root,"原版夜晚",14,51,308,38,15,Controls.Light,true,Center);
            ui.Text(root,"调整后",332,51,308,38,15,Controls.Success,true,Center);
            Image tint,glow;
            Room(root,14,out tint,out glow);
            Room(root,332,out tint,out glow);
            Controls.Box(root,"Readings",16,268,622,119,Controls.Card);
            Controls.Line(root,327,327,594,1,0,Controls.Divider);
            LightRow(root,268,"NightLightPercent","夜间灯光","减轻夜色",night,delegate(int n) {
                night=n;
                tint.color=new Color(.06f,.09f,.24f,.68f*(1-n*.01f));
            });
            LightRow(root,328,"LampGlarePercent","物品光","减弱建筑光晕",glare,delegate(int n) {
                glare=n;
                glow.color=new Color(1,1,1,.91f*(1-n*.01f));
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
            var minus=ui.Button(row,"Minus","",461,13,34,34,Controls.Neutral,delegate { refresh(value-option.Step); });
            var plus=ui.Button(row,"Plus","",573,13,34,34,Controls.Neutral,delegate { refresh(value+option.Step); });
            Controls.Line(minus.transform,17,17,12,2,0,Controls.Label);
            Controls.Line(plus.transform,17,17,12,2,0,Controls.Label);
            Controls.Line(plus.transform,17,17,2,12,0,Controls.Label);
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
            var root=Dialog("微芯片与微肥",388,"两种物品共用一个开关。开启后需手动下单，资源栏和配方会核对库存。");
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
            var description=ui.Text(root,"",32,184,586,28,15,Controls.Light);
            Controls.Box(root,"Inventory",18,234,618,80,Controls.Inset);
            var amounts=new TMP_Text[3];
            var captions=new[]{"可达库存","已预留","可用库存"};
            for(int i=0;i<3;i++) {
                ui.Text(root,captions[i],36+i*206,245,170,24,14,Controls.Light,false,Center);
                amounts[i]=ui.Text(root,"",36+i*206,268,170,34,20,i==2?Controls.Success:Controls.Title,true,Center);
            }
            Controls.Line(root,224,274,16,2,0,Controls.Edge);
            Controls.Line(root,430,271,16,2,0,Controls.Edge);
            Controls.Line(root,430,277,16,2,0,Controls.Edge);
            refresh=delegate {
                chip.targetGraphic.color=farm?Controls.Neutral:Controls.Rose;
                fert.targetGraphic.color=farm?Controls.Rose:Controls.Neutral;
                finite.targetGraphic.color=continuous?Controls.Neutral:Controls.Rose;
                repeat.targetGraphic.color=continuous?Controls.Rose:Controls.Neutral;
                products[0].gameObject.SetActive(!farm);
                products[1].gameObject.SetActive(farm);
                string unit=farm?" 份":" 枚",item=farm?"微肥":"微芯片";
                station.text=farm?"农业站":"电控站";
                product.text=item+"订单";
                batch.text="生产 5"+unit;
                description.text=continuous?"有原料时持续制作，订单设为 0 可停止。":"下单后制作 5"+unit+item+"，完成后自动停止。";
                int total=farm?8:10,reserved=farm?2:3;
                amounts[0].text=total+unit;
                amounts[1].text=reserved+unit;
                amounts[2].text=(total-reserved)+unit;
            };
            refresh();
        }
        void TextSamples() {
            var samples=SectionView.Samples;
            int y=96+samples.Length*43;
            var root=Dialog("显示与文字",y+179,"合并卡片保留件数，按实际重量合计。单件重量不同时会标明「单重不一」。");
            ui.Text(root,"条目",28,54,130,39,15,Controls.Secondary,true);
            ui.Text(root,"原版译文",172,54,200,39,15,Controls.Secondary,true);
            ui.Text(root,"修正后",434,54,190,39,15,Controls.Success,true);
            for(int i=0;i<samples.Length;i++) {
                int top=96+43*i;
                Controls.Line(root,327,top,616,1,0,Controls.Divider);
                Caption(root,samples[i][0],28,top,138,43,16,Controls.Light,true);
                Caption(root,samples[i][1],172,top,200,43,16,Controls.Light);
                Arrow(root,395,top+21);
                Caption(root,samples[i][2],434,top,190,43,16,Controls.Success,true);
            }
            Controls.Box(root,"Weight",18,y+12,618,92,Controls.Card);
            QualityIcons.Tile(root,"WeightExample",28,y+30,56);
            ui.Text(root,"按件物品显示重量",93,y+22,260,31,17,Controls.Title,true);
            ui.Text(root,"零件 × 3",93,y+53,194,34,16,Controls.Light);
            Arrow(root,296,y+60);
            var example=new WeightReading();
            example.Add(3,6,2);
            Caption(root,"3 件"+example.Suffix(false),333,y+12,292,92,16,Controls.Success,true);
        }

        // A short action and its result fit on one line, independent of the
        // option's longer help text. Icons identify the setting on the main page.
        RectTransform Steps(string title,int count,string hint) {
            return Dialog(title,128+93*count,hint);
        }
        void Step(Transform root,int index,string icon,string title,string action,string effect) {
            int top=63+index*93;
            var row=Controls.Box(root,"Example",18,top,618,82,Controls.Card).transform;
            QualityIcons.Tile(row,icon,14,17,48);
            Caption(row,title,77,9,520,28,17,Controls.Title,true);
            Caption(row,action,77,39,222,31,15,Controls.Light);
            Arrow(row,319,54);
            Caption(row,effect,345,39,259,31,15,Controls.Success,true);
        }
        void Examples(string key,Settings draft) {
            RectTransform root;
            switch(key) {
            case "Build":
                root=Steps("建造偏好",2,"从菜单新建时沿用偏好。复制已有建筑时，优先沿用来源建筑的选择。");
                Step(root,0,"FacadeDefaults","记住建筑默认外观","选好床铺外观，点「设为默认」","下次建造床铺时预选该外观");
                Step(root,1,"LockMaterials","记住默认建材","为电线选铜矿，点「设为默认建材」","再造电线时优先使用铜矿");
                break;
            case "Copy":
                root=Steps("复制设置",2,"只对同类建筑生效。已安排的重建不会因重复粘贴而取消。");
                Step(root,0,"CopyFacade","同步外观","从一张床复制设置，框选其他床","所选床铺换成来源床的外观");
                Step(root,1,"CopyRebuild","安排重建","给一段梯子安排换料重建后复制","其他梯子也按相同材料安排重建");
                break;
            case "BuildPinyin":
                root=Steps("建造模糊搜索",2,"在建造菜单的搜索框中输入别名、英文、拼音或拼音首字母。");
                Step(root,0,key,"拼音首字母","输入 zndc","找到智能蓄电池");
                Step(root,1,key,"常用别名","输入玻璃砖","找到窗户砖");
                break;
            case "BulkHideIcons":
                root=Steps("批量隐藏图标",1,"需同时开启「批量操作工具」和「隐藏图标」模组。");
                Step(root,0,key,"批量操作工具","选择「隐藏图标」并框选建筑","一次隐藏多座建筑的图标");
                break;
            case "Notify":
                bool particle=Entry.Available(Option.ByKey("ParticleInjury"));
                root=Steps("通知与警报",particle?2:1,"关闭小动物饥饿提醒后，复制人的饥饿警报照常显示。");
                Step(root,0,"CritterHunger","关闭小动物饥饿提醒","小动物即将饿死","保留饥饿状态，省去左侧通知");
                if(particle) Step(root,1,"ParticleInjury","高能粒子击伤提醒","同一人 8 秒内多次被击伤","合并提醒，点击可定位受伤者");
                break;
            case "Idle":
                int seconds=draft.GetOrStock(Option.ByKey("SuitReturnSeconds"));
                root=Steps("空闲走动",2,"开启就近走动后生效。可设 0 至 60 个游戏秒，默认 6 秒。紧急归还和避险照常。");
                Step(root,0,"NearIdle","就近走动","复制人暂时没有工作","优先在附近舒适的位置走动");
                Step(root,1,"SuitReturnSeconds","空闲时归还气压服","穿着气压服，暂无新任务",
                    seconds==0?"接取还服任务前不额外等待":"等 "+seconds+" 秒后才可接取还服任务");
                break;
            case "Space":
                root=Steps("星图显示",2,"新名称保存在当前存档中，最多可输入 24 个字符。");
                Step(root,0,"RenameWorld","星球改名","右键点击星球列表里的名称","可改名为「金属基地」");
                Step(root,1,"EngineIcons","星图显示火箭引擎","在星图上找到航行中的火箭","从火箭下方的图标辨认引擎");
                break;
            case "Return":
                root=Steps("返航安排",2,"原床已被占用或复制人已有新床时，保持原有分配。");
                Step(root,0,"ReturnBed","返航找回原床","原床空闲、可用且可以到达","返航后重新分配原床");
                Step(root,1,"UnloadArtifacts","集中卸下工艺品","落地后点「卸下工艺品」并确认","一起下达多件工艺品的卸载指令");
                break;
            case "EmptyBottles":
                root=Steps("批量清空液瓶",2,"移动过、内容变化或已有清空指令的瓶子会被跳过。");
                Step(root,0,key,"以一瓶水为样本","点「框选同种液瓶」，框住混合区","选中 3 瓶水，跳过 2 瓶原油");
                Step(root,1,key,"核对瓶数和总质量","3 瓶水，每瓶 10 千克","确认后下令清空 30 千克水");
                break;
            case "NaturalSeeds":
                root=Steps("自然植株",2,"在耕牧菜单点击毛刺花图标，选种后放置蓝图。送达时若位置被堵，会退回种子。");
                Step(root,0,key,"直立植物","将毛刺花蓝图放在天然地面上","复制人送种后直接种下");
                Step(root,1,key,"垂吊植物","改选火椒，蓝图随之切换","放在天然顶壁下，留出生长空间");
                break;
            case "FallingSand":
                root=Steps("坠落物补挖",2,"同时启用 Falling Sand 时，由该模组安排补挖。");
                Step(root,0,key,"复制人挖掘","以优先级 8 挖开沙层下的支撑","在落点安排优先级 8 的挖掘");
                Step(root,1,key,"其他原因坠落","自动采矿、开门或陨石撞击","保留原有指令，不追加补挖");
                break;
            case "NeuralVacillator":
                root=Steps("神经振荡选择",2,"若已启用 ChooseNeuralVacillator，选项由它提供，结果仍会暂停显示。");
                Step(root,0,key,"选择特质","复制人完成神经振荡","指定一项未获得的特质或随机选择");
                Step(root,1,key,"确认结果","在暂停期间查看特质效果","确认后恢复振荡前的暂停状态");
                break;
            case "AutoCompost":
                root=Steps("自动堆肥",2,"初始不选任何种类。取消勾选后，已有的堆肥标记可以手动撤销。");
                Step(root,0,key,"只选一种原料","在堆肥堆的「自动收料」中勾选","为本星地面上的同类物品标记堆肥");
                Step(root,1,key,"后续掉落","同种物品再次掉到地面","自动添加堆肥标记");
                break;
            case "PixelPalette":
                root=Steps("像素屏配色",2,"可以为同一块像素屏分别选择亮起和熄灭时的颜色。");
                Step(root,0,key,"亮起时","收到绿信号","显示选定的薄荷绿");
                Step(root,1,key,"熄灭时","收到红信号","显示选定的深蓝色");
                Controls.Panel(root,"ActiveColor",548,97,66,35,Controls.RGB(113,236,197));
                Controls.Panel(root,"StandbyColor",548,190,66,35,Controls.RGB(39,51,77));
                break;
            case "RoomReasons":
                root=Steps("房间类型变化",2,"在房间概览中查看自然保护区的判定。这里只解释结果，房型规则照旧。");
                Step(root,0,key,"自然保护区未达标","已有公园标识，缺少野生植物","指出一项未满足的条件");
                Step(root,1,key,"同时满足两种房型的条件","自然保护区和实验室发生冲突","查看房型冲突或优先级说明");
                break;
            case "HighPressure":
                root=Steps("气压传感器量程",1,"停用前请先将所有相关气压传感器的阈值调回 20 千克以内。");
                Step(root,0,key,"量程上限从 20 千克提高到 1,000 千克","高压储气室要在 50 千克时切换","把传感器阈值设为 50 千克");
                break;
            case "PillAnimation":
                root=Steps("服药动作",1,"仅修正服药动画，药效和服药条件照旧。");
                Step(root,0,key,"复制人服用药丸","取药后开始服药","连续完成一次服药动作");
                break;
            case "BlockedLaunch":
                root=Steps("定位发射阻挡",1,"点击时会重新检查发射通道。阻挡已清除时，镜头留在原处。");
                Step(root,0,key,"火箭上方有一格方块挡路","点击发射通道受阻的提示","镜头移到阻挡格，红框标出位置");
                break;
            }
        }
    }
}
