using System;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace OxygenOptional {
    // These options belong to the local UI. They never invalidate a gameplay
    // configuration or require a restart, even when the gameplay draft is dirty.
    internal sealed class MenuPreferences {
        internal sealed class Mode {
            public bool Single;
            public bool First;
            public bool Animate=true;
            internal Mode Copy() { return (Mode)MemberwiseClone(); }
        }
        public Mode Quality=new Mode();
        public Mode Data=new Mode();
        public string Language="auto";
        internal Mode For(bool quality) { return quality?Quality:Data; }
        internal MenuPreferences Copy() {
            return new MenuPreferences { Quality=Quality.Copy(), Data=Data.Copy(), Language=Language };
        }
        static string FileName { get { return Path.Combine(Path.GetDirectoryName(Store.FilePath),"menu.json"); } }
        internal static MenuPreferences Load() {
            try {
                if(!File.Exists(FileName)) return new MenuPreferences();
                if(new FileInfo(FileName).Length>8192) throw new InvalidDataException("Bad menu file size");
                var p=JsonConvert.DeserializeObject<MenuPreferences>(File.ReadAllText(FileName));
                if(p!=null && p.Quality!=null && p.Data!=null) {
                    if(p.Language!="zh" && p.Language!="en") p.Language="auto";
                    return p;
                }
            } catch(Exception e) { Debug.LogWarning("[OxygenOptional] Menu preferences: "+e.Message); }
            return new MenuPreferences();
        }
        internal void Save() {
            string file=FileName, temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            try {
                File.WriteAllText(temp,JsonConvert.SerializeObject(this,Formatting.Indented));
                if(File.Exists(file)) File.Replace(temp,file,file+".bak");
                else File.Move(temp,file);
            } finally { if(File.Exists(temp)) File.Delete(temp); }
        }
    }

    public sealed partial class OptionsWindow {
        MenuPreferences preferences;
        RectTransform prefsBox;
        MenuPreferences pending;
        TextMeshProUGUI prefsHint;
        readonly Button[,] choices=new Button[2,6];
        static readonly string[] languages={"auto","zh","en"};
        readonly Button[] languageChoices=new Button[3];

        bool EditingPreferences { get { return prefsBox!=null && prefsBox.gameObject.activeSelf; } }
        void OpenPreferences() {
            Commit();
            if(prefsBox==null) {
                prefsBox=Controls.Rect(panel,"MenuPreferences",0,0,0,0);
                Controls.Stretch(prefsBox);
                Controls.Paint(prefsBox,new Color(.025f,.034f,.065f,.78f),false,true).raycastTarget=true;
                var box=(RectTransform)Controls.Panel(prefsBox,"Preferences",0,0,650,570,Controls.Dialog).transform.parent;
                box.anchorMin=box.anchorMax=box.pivot=Vector2.one*.5f;
                box.anchoredPosition=Vector2.zero;
                Controls.Box(box,"Heading",2,2,646,48,Controls.Heading);
                MenuGlyphs.Icon(box,"设置",17,13,25);
                ui.Text(box,"模组设置",52,1,320,48,20,Controls.Title,true);
                CloseButton(box,600,8,ClosePreferences);
                ui.Text(box,"配置页语言",34,63,167,39,16,Controls.Title,true);
                for(int i=0;i<languages.Length;i++) {
                    string code=languages[i];
                    string caption=new[]{"跟随游戏","简体中文","English"}[i];
                    languageChoices[i]=ui.Button(box,"Language-"+code,caption,210+139*i,65,131,36,Controls.Neutral,
                        delegate { pending.Language=code; UpdatePreferences(); },15);
                }
                for(int row=0;row<2;row++) {
                    int top=119+row*174;
                    var card=Controls.Rect(box,"Section"+row,16,top,618,164);
                    Controls.Panel(card,"Frame",0,0,618,164,Controls.Tile);
                    ui.Text(card,row==0?Option.QualityTitle:Option.DataTitle,18,3,360,37,18,Controls.Title,true);
                    Controls.Line(card,309,39,580,1,0,Controls.Divider);
                    for(int i=0;i<3;i++) {
                        float y=45+38*i;
                        ui.Text(card,new[]{"展开方式","进入分类时","展开动效"}[i],18,y,190,32,16,Controls.Light);
                        for(int col=0;col<2;col++) {
                            int section=row, index=i*2+col;
                            string text=new[]{"允许同时展开多组","一次只展开一组","默认收起","展开首个选项组","直接展开","平滑展开"}[index];
                            choices[row,index]=ui.Button(card,"Choice"+index,text,234+col*185,y,177,33,Controls.Neutral,
                                delegate { SetPreference(section,index); },15);
                        }
                    }
                }
                prefsHint=ui.Text(box,"",20,470,614,32,14,Controls.Light);
                Controls.Line(box,325,505,646,2,0,Controls.Black);
                ui.Button(box,"Default","恢复显示默认",18,517,134,38,Controls.Neutral,delegate {
                    pending=new MenuPreferences();
                    UpdatePreferences();
                },15);
                ui.Button(box,"Cancel","取消",383,517,110,38,Controls.Neutral,ClosePreferences);
                ui.Button(box,"Apply","应用",503,517,128,38,Controls.Rose,ApplyPreferences);
            }
            pending=preferences.Copy();
            UpdatePreferences();
            prefsBox.SetAsLastSibling();
            prefsBox.gameObject.SetActive(true);
        }
        void ClosePreferences() { prefsBox.gameObject.SetActive(false); }
        void SetPreference(int section,int index) {
            var mode=pending.For(section==0);
            bool enabled=index%2==1;
            switch(index/2) {
                case 0: mode.Single=enabled; break;
                case 1: mode.First=enabled; break;
                case 2: mode.Animate=enabled; break;
            }
            UpdatePreferences();
        }
        void UpdatePreferences() {
            for(int i=0;i<languages.Length;i++)
                languageChoices[i].targetGraphic.color=pending.Language==languages[i]?Controls.Rose:Controls.Neutral;
            for(int s=0;s<2;s++) {
                var m=pending.For(s==0);
                for(int i=0;i<6;i++) {
                    bool flag=i<2?m.Single:i<4?m.First:m.Animate;
                    choices[s,i].targetGraphic.color=flag==(i%2==1)?Controls.Rose:Controls.Neutral;
                }
            }
            prefsHint.color=Controls.Light;
            prefsHint.text=MenuText.T("仅影响设置窗口。应用后立即生效，不会保存其他修改，无需重启。");
        }
        void ApplyPreferences() {
            try { pending.Save(); }
            catch(Exception e) {
                prefsHint.color=Controls.Tip;
                prefsHint.text=MenuText.T("模组设置保存失败，请检查配置目录权限。");
                Debug.LogWarning("[OxygenOptional] Menu save: "+e);
                return;
            }
            bool changed=false;
            foreach(var section in new[]{quality,data}) {
                var before=preferences.For(section==quality);
                var after=pending.For(section==quality);
                if(before.Single==after.Single && before.First==after.First) continue;
                foreach(var group in section.Groups) {
                    localViews.Remove(group);
                    if(section==nav) changed=true;
                }
                resultsView.Forget(section==quality);
                if(origin!=null) origin.Results.Forget(section==quality);
            }
            if(MenuText.UseEnglish(pending.Language)!=MenuText.English) {
                // Construct the replacement first so any failed rebuild leaves the draft accessible.
                BuildWindow(menu,menuFont,this);
                Deactivate();
                return;
            }
            preferences=pending;
            ClosePreferences();
            if(changed || InResults) ShowPage();
            else Info();
        }
    }
}
