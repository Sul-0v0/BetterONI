using System;
using UnityEngine;

namespace NewEffects {
    // On Moono each string overload enters the shared shader name table.
    // Resolve these once on the render path, after the game has initialized.
    internal static class WaterProperty {
        internal static readonly int Lerp=Shader.PropertyToID("_Lerp"),
            LiquidTex=Shader.PropertyToID("_LiquidTex"),
            LiquidDataTex=Shader.PropertyToID("_LiquidDataTex"),
            MaterialDataTex=Shader.PropertyToID("_MaterialDataTex"),
            Opacity=Shader.PropertyToID("_Opacity"),
            OpaqueLiquidsOpacity=Shader.PropertyToID("_OpaqueLiquidsOpacity"),
            DistortionStrength=Shader.PropertyToID("_DistortionStrength"),
            MRT0=Shader.PropertyToID("MRT0_Copy"), MRT1=Shader.PropertyToID("MRT1_Copy"),
            Modern=Shader.PropertyToID("_Modern"), Contact=Shader.PropertyToID("_Contact"),
            MainTex=Shader.PropertyToID("_MainTex"), Solid=Shader.PropertyToID("_Solid"),
            State=Shader.PropertyToID("_State"), Fill=Shader.PropertyToID("_Fill"),
            ClearOpacity=Shader.PropertyToID("_ClearOpacity"),
            DenseOpacity=Shader.PropertyToID("_DenseOpacity"),
            Transparency=Shader.PropertyToID("_Transparency"), IceGain=Shader.PropertyToID("_IceGain");
    }

    internal sealed class Signals : IDisposable {
        readonly WaterSignal optics = new WaterSignal();
        readonly FrameBlend pigment=new FrameBlend(), levels=new FrameBlend();
        bool disposed, preparing, warned;

        internal void Suspend() {optics.TrimTargets(false,false);pigment.Suspend();levels.Suspend();}

        internal bool Prepare(Camera main, Mesh original, MeshRenderer parent,
                              Pigments maps,Material composite,Texture2D contact) {
            var correctedLiquid=maps.Input;
            if (disposed || preparing || main == null || original == null || parent == null ||
                composite == null || correctedLiquid == null || !correctedLiquid.isReadable ||
                correctedLiquid.width <= 0 || correctedLiquid.height <= 0) return false;
            preparing = true;
            try {
                var state = Shader.GetGlobalTexture(WaterProperty.LiquidDataTex);
                if (state == null) return false;
                optics.TrimTargets(true,contact!=null);
                float amount=FrameBlend.NativeAmount();
                var blended=pigment.Next(correctedLiquid,maps.Changed,amount);
                var first = optics.Capture(main, original, parent, blended,0);
                if (first == null) return false;
                var second = optics.Capture(main, original, parent, levels.Next(maps.Calibration,maps.LevelsChanged,amount),1);
                if (second == null) return false;

                // The full native response is only needed at actual contacts.
                // Isolated pools, including all-classic scenes, keep two passes.
                if(contact!=null) {
                    var native=optics.Capture(main, original, parent, blended,2,maps.Styles);
                    if(native==null)return false;
                    composite.SetTexture(WaterProperty.Modern,native);
                    composite.SetFloat(WaterProperty.ClearOpacity,parent.sharedMaterial.GetFloat(WaterProperty.Opacity));
                    composite.SetFloat(WaterProperty.DenseOpacity,parent.sharedMaterial.GetFloat(WaterProperty.OpaqueLiquidsOpacity));
                } else {
                    composite.SetTexture(WaterProperty.Modern,first);
                }
                composite.SetTexture(WaterProperty.Contact,contact!=null?contact:Texture2D.blackTexture);
                composite.SetTexture(WaterProperty.MainTex, first);
                composite.SetTexture(WaterProperty.Solid, second);

                composite.SetTexture(WaterProperty.State, state);
                composite.SetTexture(WaterProperty.Fill, blended);
                composite.SetFloat(WaterProperty.Transparency, .77f);
                composite.SetFloat(WaterProperty.IceGain, .4f);
                warned = false;
                return true;
            } catch (Exception error) {
                if (!warned) UnityEngine.Debug.LogWarning("[WaterSignal] Prepare failed: " + error);
                warned = true;
                return false;
            } finally { preparing = false; }
        }

        public void Dispose() {
            if (disposed) return;
            disposed = true;
            optics.Dispose();
            pigment.Dispose();levels.Dispose();
        }
    }
}
