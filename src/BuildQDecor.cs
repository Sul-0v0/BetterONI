using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using KSerialization;
using UnityEngine;

namespace OxygenOptional {
    // The native side screen uses a dictionary indexer for each saved color.
    // Keep only vanilla values in PixelPack.colorSettings, even in a save made
    // while this option is active. Store extended choices as explicit indices.
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class BuildPixelChoice : KMonoBehaviour {
        [Serialize] int[] extra;
        List<PixelPack.ColorPair> live;
        static readonly Color[] colors={
            Controls.RGB(16,22,38),Controls.RGB(39,51,77),Controls.RGB(64,94,125),Controls.RGB(110,149,179),
            Controls.RGB(17,92,91),Controls.RGB(46,183,161),Controls.RGB(113,236,197),Controls.RGB(211,255,229),
            Controls.RGB(99,41,75),Controls.RGB(187,74,117),Controls.RGB(249,140,139),Controls.RGB(255,207,174),
            Controls.RGB(128,84,38),Controls.RGB(209,135,38),Controls.RGB(253,201,75),Controls.RGB(255,243,199),
            Controls.RGB(68,55,107),Controls.RGB(106,90,153),Controls.RGB(165,140,205),Controls.RGB(226,211,255),
            Controls.RGB(59,76,47),Controls.RGB(113,143,61),Controls.RGB(183,211,103),Controls.RGB(234,247,183),
            Controls.RGB(62,50,48),Controls.RGB(118,95,91),Controls.RGB(194,159,141),Controls.RGB(244,221,215)
        };
        internal static void Install(Harmony h) {
            var screen=typeof(PixelPackSideScreen);
            var self=typeof(BuildPixelChoice);
            var receivers=new List<MethodInfo>();
            foreach(string name in new[]{"PopulateColorSelections","HighlightUsedColors","CopyActiveToStandby","CopyStandbyToActive","SwapColors"})
                receivers.Add(AccessTools.Method(screen,name));
            receivers.AddRange(screen.GetNestedTypes(BindingFlags.NonPublic).SelectMany(t=>AccessTools.GetDeclaredMethods(t))
                .Where(m=>m.Name.StartsWith("<PopulateColorSelections>b__")));
            if(receivers.Count!=7 || receivers.Any(m=>m==null)) throw new MissingMethodException("PixelPackSideScreen palette");
            receivers.Add(AccessTools.Method(typeof(PixelPack),"OnCopySettings"));
            h.Patch(AccessTools.Method(typeof(PixelPackConfig),"DoPostConfigureComplete"),postfix:new HarmonyMethod(self,"Attach"));
            foreach(var method in receivers) h.Patch(method,transpiler:new HarmonyMethod(self,"UsePalette"));
            h.Patch(AccessTools.Method(typeof(PixelPack),"UpdateColors"),prefix:new HarmonyMethod(self,"Commit"),transpiler:new HarmonyMethod(self,"UsePalette"));
            h.Patch(AccessTools.Method(screen,"InitializeColorSwatch"),prefix:new HarmonyMethod(self,"Expand"));
        }
        static void Attach(GameObject __0) { __0.AddOrGet<BuildPixelChoice>(); }
        static void Expand(List<Color> ___colorSwatch) {
            foreach(var color in colors) if(!___colorSwatch.Contains(color)) ___colorSwatch.Add(color);
        }
        static IEnumerable<CodeInstruction> UsePalette(IEnumerable<CodeInstruction> instructions) {
            var field=AccessTools.Field(typeof(PixelPack),"colorSettings");
            var view=AccessTools.Method(typeof(BuildPixelChoice),"View");
            bool patched=false;
            foreach(var code in instructions) {
                if(code.opcode==OpCodes.Ldfld && field.Equals(code.operand)) {
                    code.opcode=OpCodes.Call; code.operand=view; patched=true;
                }
                yield return code;
            }
            if(!patched) throw new MissingFieldException("PixelPack.colorSettings");
        }
        static Color Decode(Color raw,int id) { return id>0 && id<=colors.Length?colors[id-1]:raw; }
        internal static List<PixelPack.ColorPair> View(PixelPack pack) {
            var state=pack.GetComponent<BuildPixelChoice>();
            var raw=pack.colorSettings;
            if(state==null || raw==null) return raw;
            if(state.live==null || state.live.Count!=raw.Count) {
                state.live=new List<PixelPack.ColorPair>(raw);
                if(state.extra!=null && state.extra.Length==raw.Count*2) for(int i=0;i<raw.Count;i++) {
                    var pair=raw[i];
                    pair.activeColor=Decode(pair.activeColor,state.extra[i*2]);
                    pair.standbyColor=Decode(pair.standbyColor,state.extra[i*2+1]);
                    state.live[i]=pair;
                }
            }
            return state.live;
        }
        static void Commit(PixelPack __instance) {
            var state=__instance.GetComponent<BuildPixelChoice>();
            var raw=__instance.colorSettings;
            if(state==null || state.live==null || raw==null || state.live.Count!=raw.Count) return;
            for(int i=0;i<raw.Count;i++) {
                var pair=state.live[i];
                int a=Array.IndexOf(colors,pair.activeColor)+1;
                int b=Array.IndexOf(colors,pair.standbyColor)+1;
                if(a>0) pair.activeColor=raw[i].activeColor;
                if(b>0) pair.standbyColor=raw[i].standbyColor;
                if(state.extra!=null || a!=0 || b!=0) {
                    if(state.extra==null || state.extra.Length!=raw.Count*2) state.extra=new int[raw.Count*2];
                    state.extra[i*2]=a; state.extra[i*2+1]=b;
                }
                raw[i]=pair;
            }
        }
    }
}
