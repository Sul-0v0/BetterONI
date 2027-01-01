using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace OxygenOptional {
    internal static class HaulingLanguage {
        const string Key="STRINGS.BUILDINGS.PREFABS.HAULINGPOINT.";
        const string Description="Relocate selected items here, then deconstruct to drop them on the ground.";
        const string Effect="A temporary designation to bring items to a specific place.";
        // The native buttons fit six Chinese characters plus the colon and two-character state.
        internal const string DropLabel="满载自动移除：";
        internal const string SpillLabel="移除时释放：";

        // The source verbs say what a click will do, so "Enable" means currently OFF.
        internal static Dictionary<string,string> Actions(bool zh) {
            string drop=zh?DropLabel:"Auto-Drop: ",spill=zh?SpillLabel:"Auto-Spill: ";
            return new Dictionary<string,string> {
                {"Enable Auto-Drop",drop+ModLanguage.State(zh,false)},
                {"Disable Auto-Drop",drop+ModLanguage.State(zh,true)},
                {"Enable Auto-Spill",spill+ModLanguage.State(zh,false)},
                {"Disable Auto-Spill",spill+ModLanguage.State(zh,true)},
                {"When enabled, automatically remove hauling point and drop items when storage is full",
                    zh?"点击开启。装满后自动移除小纸箱，将物品留在原地。":"Click to remove the Hauling Point automatically when full and leave the items here."},
                {"Cancel automatic emptying when full",
                    zh?"点击关闭。装满后保留小纸箱，等待手动移除。":"Click to keep the Hauling Point in place when full."},
                {"When enabled, automatically spill liquids and gasses instead of dropping bottles when hauling point is removed",
                    zh?"点击开启。移除小纸箱时，将瓶内的液体和气体释放到环境中。":"Click to release liquids and gases when the Hauling Point is removed."},
                {"Drop bottles of liquids and gasses rather than spilling into the world",
                    zh?"点击关闭。移除小纸箱时，液体和气体仍保留在瓶中。":"Click to keep liquids and gases bottled when the Hauling Point is removed."}
            };
        }

        internal static void Install(Harmony h,Assembly assembly,bool zh) {
            var point=assembly.GetType("MoveThisHere.HaulingPoint");
            ModLanguage.Literals(h,point,"OnRefreshUserMenu",Actions(zh));
            if(!zh) return;
            ModLanguage.Literals(h,point,"get_SliderTitleKey",new Dictionary<string,string>{{"Maximum Capacity","最大容量"}});
            ModLanguage.Literals(h,point,"GetSliderTooltip",new Dictionary<string,string>{
                {"Maximum mass to bring to this Hauling Point","要搬到这个小纸箱的物品总质量上限。"}
            });
            ModLanguage.Literals(h,assembly.GetType("MoveThisHere.DeconstructableHaulingPoint"),"OnRefreshUserMenu",
                new Dictionary<string,string>{
                    {"Remove","移除小纸箱"},
                    {"Remove this hauling point and drop all items here","移除小纸箱，将物品留在原地。"}
                });
            ModLanguage.Literals(h,assembly.GetType("MoveThisHere.MoveThisHere_Patch+MoveThisHerePatches+ResourceRemainingDisplayScreen_Patch"),
                "Postfix",new Dictionary<string,string>{{"No resources required","无需材料"}});

            // Move This Here registers the linked text in LoadGeneratedBuildings before
            // this config runs. Update the exact entries before the game reads them.
            var config=assembly.GetType("MoveThisHere.HaulingPointConfig");
            var method=config==null?null:config.GetMethod("CreateBuildingDef",Type.EmptyTypes);
            if(method!=null && method.DeclaringType==config && method.ReturnType==typeof(BuildingDef))
                h.Patch(method,prefix:new HarmonyMethod(typeof(HaulingLanguage),"BeforeCreate"){priority=Priority.Last});
        }
        static void BeforeCreate() {
            Entry.Attempt("Move This Here building text",delegate {
                ModLanguage.Registered(Key+"NAME",STRINGS.UI.FormatAsLink("Hauling Point","HaulingPoint"),
                    STRINGS.UI.FormatAsLink("小纸箱","HaulingPoint"));
                ModLanguage.Registered(Key+"DESC",Description,"将选中的物品搬到这里。移除小纸箱后，物品会留在原地。");
                ModLanguage.Registered(Key+"EFFECT",Effect,"临时指定一个接收物品的地点。");
            });
        }
    }
}
