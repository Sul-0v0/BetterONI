using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace OxygenOptional {
    internal static partial class ModLanguage {
        static void Geysers(Harmony h,Assembly a) {
            // OverlayKit is embedded by multiple mods. Look up this copy by assembly
            // and this registration by its mode ID, never by a shared type name.
            var registry=a.GetType("OverlayKit.Registry.OverlayRegistry");
            var find=registry==null?null:registry.GetMethod("Find",BindingFlags.Public|BindingFlags.Static,null,
                new[]{typeof(HashedString)},null);
            if(find!=null && find.ReturnType==a.GetType("OverlayKit.Registry.OverlayRegistration")) {
                var registration=find.Invoke(null,new object[]{new HashedString("GeyserOverlay")});
                Label(registration,"LegendTitle","GEYSERS","喷泉");
                Label(registration,"ToolbarText","Geysers","喷泉");
                Label(registration,"TooltipHeader","Geysers","喷泉");
                Label(registration,"Tooltip","Highlights every geyser on the asteroid. Click a type in the legend to jump to it.",
                    "高亮显示这颗小行星上的喷泉。点击图例中的类型可定位对应的喷泉。");
            }
            var index=a.GetType("GeyserOverlay.Overlay.GeyserIndex");
            Literals(h,index,"Rebuild",new Dictionary<string,string>{
                {"— BURIED GEYSERS —","— 被掩埋的喷泉 —"},{"Buried Geyser","被掩埋的喷泉"},
                {"— UNEXPLORED GEYSERS —","— 未探索的喷泉 —"},{"Unexplored Geyser","未探索的喷泉"}
            });
            Literals(h,index,"AddUnspawned",new Dictionary<string,string>{{"Unknown Geyser","未知喷泉"}});
            var mode=a.GetType("GeyserOverlay.Overlay.GeyserOverlayMode");
            Literals(h,mode,"get_Noun",new Dictionary<string,string>{{"geyser","喷泉"}});
            Literals(h,mode,"get_EmptyLegendName",new Dictionary<string,string>{{"No geysers found","未找到喷泉"}});
            Literals(h,a.GetType("OverlayKit.Overlay.HighlightOverlayMode"),"GetCustomLegendData",new Dictionary<string,string>{
                {"Nothing to show on this asteroid.","这颗小行星上没有可显示的内容。"},
                {"Outside the explored map. Click to move the camera to it.","位于未探索区域。点击定位。"},
                {"Outside the explored map. Click to move the camera to the next one.","位于未探索区域。点击定位下一处。"},
                {"Still buried. Click to move the camera to it.","仍被掩埋。点击定位。"},
                {"Still buried. Click to move the camera to the next one.","仍被掩埋。点击定位下一处。"},
                {"Click to jump to this ","点击定位这处"},{".","。"}
            });
        }
        static void Label(object owner,string field,string source,string translated) {
            if(owner==null) return;
            var f=owner.GetType().GetField(field,BindingFlags.Instance|BindingFlags.Public|BindingFlags.DeclaredOnly);
            if(f!=null && f.FieldType==typeof(string) && !f.IsInitOnly && (string)f.GetValue(owner)==source)
                f.SetValue(owner,translated);
        }
        static void OptionText(Type t,string name,string title,string tooltip,string hint) {
            Field(t,"NAME",name,title);
            Field(t,"TOOLTIP",tooltip,hint);
        }
        static void InfoCards(Assembly a) {
            const string root="BetterInfoCards.OPTIONS+";
            OptionText(a.GetType(root+"INFOCARDOPACITY"),"Info Card Opacity","信息卡不透明度",
                "Opactiy of info card backgrounds.  (Base game = 90%)","信息卡背景的不透明度，游戏默认值为 90%。");
            OptionText(a.GetType(root+"TEMPERATUREBANDWIDTH"),"Temperature Band Width","分组温差",
                "Maximum temperature difference at which info cards will be grouped.","允许合并到同一张信息卡的最大温差。");
            OptionText(a.GetType(root+"USEBASESELECTION"),"Restrict Selections","限制可选信息卡",
                "On: Restrict selectable info cards based on context.  (Base game)\nOff: All visible info cards can be selected.",
                "开启时，沿用游戏默认规则限制可选目标。\n关闭时，所有可见的信息卡都能选中。");
            OptionText(a.GetType(root+"FORCEFIRSTSELECTIONTOHOVER"),"First Selection Hover","优先选中高亮目标",
                "On: First selection selects the highlighted item.  (Base game)\nOff: First selection selects the first info card.",
                "开启时，首次点击选中当前高亮的物品。\n关闭时，首次点击选中第一张信息卡。");
            OptionText(a.GetType(root+"HIDEELEMENTCATEGORIES"),"Hide Element Categories","隐藏元素类别",
                "On: Remove element categories from info cards.","开启后，信息卡中不再显示元素类别。");
            Field(a.GetType(root+"INFOCARDSIZE"),"CATEGORY","Info Card Size","信息卡尺寸");
            OptionText(a.GetType(root+"SHOULDOVERRIDE"),"Override Card Size","自定义信息卡尺寸",
                "On: Apply custom Info Card Size values.","开启后应用下方的自定义尺寸。");
            OptionText(a.GetType(root+"FONTSIZECHANGE"),"Font Size","字号",
                "Increase/decrease font size relative to the base game.","以游戏默认字号为基准放大或缩小文字。");
            OptionText(a.GetType(root+"LINESPACING"),"Line Spacing","行距","Padding between text lines.","调整文字行间的空隙。");
            OptionText(a.GetType(root+"ICONSIZECHANGE"),"Icon Size","图标大小",
                "Increase/decrease icon size relative to the base game.","以游戏默认尺寸为基准放大或缩小图标。");
            OptionText(a.GetType(root+"YPADDING"),"Borders","边距","Padding on the borders.","调整内容与卡片边缘之间的空隙。");
        }
        static void Logic(Assembly a) {
            const string root="BetterLogicOverlay.OPTIONS+";
            OptionText(a.GetType(root+"FIXWIREOVERWRITE"),"Fix Wire Overwriting","修正端口信号颜色",
                "If true, green signals will not make a red output port display as green.",
                "开启后，信号线上的绿色信号不会把输出红色信号的端口染成绿色。");
            OptionText(a.GetType(root+"DISPLAYLOGICSETTINGS"),"Display Logic Settings","显示逻辑设置",
                "If true, logic gate and sensor settings will be displayed in the automation overlay.",
                "在自动化概览中显示逻辑门和传感器的设置。");
            Field(a.GetType(root+"FONTOVERRIDE"),"CATEGORY","Label Font Options","标签字体设置");
            OptionText(a.GetType(root+"FONTOPTSNOTE"),"Defaults configured for English.","默认字体设置适用于英文。",
                "Overrides are provided for other languages or personal preference.  \nChanging configuration may lead to labels being illegible or disappearing entirely.",
                "可按语言或个人习惯调整。\n部分设置可能导致标签难以辨认或完全消失。");
            OptionText(a.GetType(root+"FONTSIZE"),"Font Size","字号","Size of the font.","调整标签文字大小。");
            OptionText(a.GetType(root+"FONTDILATION"),"Font Weight Change","字重调整",
                "How much to increase the weight of the font.  This works by growing outwards from the character edges.",
                "从文字边缘向外加粗笔画。");
            OptionText(a.GetType(root+"CHARSPACEDELTA"),"Character Spacing Change","字间距调整",
                "How much to decrease the spacing between characters.","数值越大，字间距越小。");
            OptionText(a.GetType(root+"LINESPACEDELTA"),"Line Spacing Change","行距调整",
                "How much to decrease the spacing between lines.","数值越大，行距越小。");
            OptionText(a.GetType(root+"OUTLINEWIDTH"),"Outline Width","描边宽度",
                "The width of the text outline.  Set to 0 to disable.  This grows inwards from the character edges.",
                "从文字边缘向内绘制描边，设为 0 可关闭。");
        }
    }
}
