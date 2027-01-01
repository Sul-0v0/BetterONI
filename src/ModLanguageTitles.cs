using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace OxygenOptional {
    internal static partial class ModLanguage {
        // Match both the ID and the displayed stock title. Do not touch the mod
        // object, save metadata, search keys, or rows with compatibility warnings.
        internal static string Title(string id,string text) {
            switch(id) {
                case "CanisMinor.ModListPreviews": if(text=="Mod List Previews")return "模组列表预览图"; break;
                case "Aze.BetterInfoCards": if(text=="Better Info Cards")return "信息卡增强"; break;
                case "testMod": if(text=="Auto Drop Gas Bottler and Liquid")return "气液装瓶机自动掉瓶"; break;
                case "Aze.BetterLogicOverlay": if(text=="Better Automation Overlay")return "自动化概览增强"; break;
                case "NaturalConstruction": if(text=="Natural Construction - Tiles and Backwalls")return "自然建造（地砖与背景墙）"; break;
                case "guybrush.GeyserOverlay": if(text=="Geyser Overlay")return "喷泉概览"; break;
                case "materialsearchoverlay": if(text=="Material Search Overlay")return "物资搜索概览"; break;
                case "CustomGameSettingsModifier": if(text=="Modify Difficulty Settings")return "修改难度设置"; break;
                case "MassMoveTo": if(text=="Mass Move Tool")return "批量移动工具"; break;
                case "ALL DOCS": if(text=="ALL DOCS")return "解锁全部蓝图饰品"; break;
                case "MoveThisHere": if(text=="Move This Here")return "小纸箱"; break;
                case "ClusterTraitGenerationManager": if(text=="Cluster Generation Manager [CGM]")return "星群生成管理器 [CGM]"; break;
                case "SetStartDupes": if(text=="Duplicant Stat Selector [DSS]")return "复制人属性选择器 [DSS]"; break;
                case "PeterHan.AutoEject": if(text=="Auto-Eject")return "自动弹出复制人"; break;
                case "PeterHan.ShowRange": if(text=="Show Building Ranges")return "显示建筑范围"; break;
                case "pether-pg.CombinedConduitDisplay": if(text=="[Vanilla + DLC] Combined Conduit Display")return "管线合并显示（本体及 DLC）"; break;
                case "Element Capture Capsule": if(text=="Element Capture Capsule")return "元素捕获胶囊"; break;
                case "Aze.SuppressNotifications": if(text=="Suppress Notifications")return "隐藏提示"; break;
                case "PeterHan.ResearchQueue": if(text=="Research Queue")return "研究队列"; break;
                case "PeterHan.SweepByType": if(text=="Sweep By Type")return "分类清扫"; break;
                case "Sanchozz.ONIMods.NoManualDelivery": if(text=="No Manual Delivery")return "禁止手动搬运"; break;
                case "Sanchozz.ONIMods.DontCrabWildCritters": if(text=="Don't Crab my Wild Ecosystem")return "保护野生小动物"; break;
                case "Blueprints": if(text=="Blueprints fixed")return "蓝图（修复版）"; break;
                case "PeterHan.BulkSettingsChange": if(text=="Settings Change Tool")return "批量修改设置工具"; break;
            }
            return text;
        }

        internal static void TranslateTitles(IList rows,IList<KMod.Mod> mods) {
            if(rows.Count==0 || Localization.GetCurrentLanguageCode()!="zh_klei") return;
            var type=rows[0].GetType();
            var index=type.GetField("mod_index");
            var rect=type.GetField("rect_transform");
            if(index==null || index.FieldType!=typeof(int) || rect==null) return;
            foreach(object row in rows) {
                if(row==null || row.GetType()!=type) continue;
                int i=(int)index.GetValue(row);
                if(i<0 || i>=mods.Count || mods[i]==null) continue;
                var mod=mods[i];
                string original=mod.title,translated=Title(mod.staticID,original);
                if(translated==original) continue;
                var root=rect.GetValue(row) as RectTransform;
                var refs=root==null?null:root.GetComponent<HierarchyReferences>();
                var title=refs==null?null:refs.GetReference<LocText>("Title");
                if(title!=null && title.text==original) title.text=translated;
            }
        }
    }
}
