using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NewEffects {
    internal sealed class Signals : IDisposable {
        readonly WaterSignal optics = new WaterSignal();
        readonly FrameBlend pigment=new FrameBlend(), levels=new FrameBlend();
        Texture2D calibration;
        bool disposed, preparing, warned;

        static Texture2D NewInput(Texture2D reference) {
            var result = new Texture2D(reference.width, reference.height, TextureFormat.RGBA32, false);
            result.filterMode = FilterMode.Bilinear;
            result.wrapMode = reference.wrapMode;
            return result;
        }

        bool PrepareInputs(Texture2D input,bool changed,int left,int bottom,int right,int top) {
            bool initialize=calibration == null || calibration.width != input.width || calibration.height != input.height;
            if (!initialize && !changed) return false;
            if (initialize) {
                if (calibration != null) Object.Destroy(calibration);
                calibration = NewInput(input);
                left = bottom = 0; right = input.width; top = input.height;
            }
            var src = input.GetRawTextureData<Color32>();
            var dst = calibration.GetRawTextureData<Color32>();
            bool needsUpload = initialize;
            int width = input.width;
            for (int y=bottom; y<top; y++) for (int i=y*width+left,end=y*width+right;i<end;i++) {
                byte a = src[i].a;
                if (!initialize && dst[i].a == a) continue;
                needsUpload = true;
                // With neutral heat the optical pass has the same response in
                // all channels. Measure unit input and zero input together.
                dst[i] = new Color32(255, 0, 0, a);
            }
            if (needsUpload) calibration.Apply(false, false);
            return needsUpload;
        }

        internal void Suspend() {optics.TrimTargets(false,false);pigment.Suspend();levels.Suspend();}

        internal bool Prepare(Camera main, Mesh original, MeshRenderer parent,
                              Texture2D correctedLiquid,bool changed,Material composite,Texture2D contact,Texture2D styles,int l,int b,int r,int t) {
            if (disposed || preparing || main == null || original == null || parent == null ||
                composite == null || correctedLiquid == null || !correctedLiquid.isReadable ||
                correctedLiquid.width <= 0 || correctedLiquid.height <= 0) return false;
            preparing = true;
            try {
                var state = Shader.GetGlobalTexture("_LiquidDataTex");
                if (state == null) return false;
                optics.TrimTargets(true,contact!=null);
                bool levelsChanged=PrepareInputs(correctedLiquid,changed,l,b,r,t);
                float amount=FrameBlend.NativeAmount();
                var blended=pigment.Next(correctedLiquid,changed,amount);
                var first = optics.Capture(main, original, parent, blended,0);
                if (first == null) return false;
                var second = optics.Capture(main, original, parent, levels.Next(calibration,levelsChanged,amount),1);
                if (second == null) return false;

                // The full native response is only needed at actual contacts.
                // Isolated pools, including all-classic scenes, keep two passes.
                if(contact!=null) {
                    var native=optics.Capture(main, original, parent, blended,2,styles);
                    if(native==null)return false;
                    composite.SetTexture("_Modern",native);
                    composite.SetFloat("_ClearOpacity",parent.sharedMaterial.GetFloat("_Opacity"));
                    composite.SetFloat("_DenseOpacity",parent.sharedMaterial.GetFloat("_OpaqueLiquidsOpacity"));
                } else {
                    composite.SetTexture("_Modern",first);
                }
                composite.SetTexture("_Contact",contact!=null?contact:Texture2D.blackTexture);
                composite.SetTexture("_MainTex", first);
                composite.SetTexture("_Solid", second);

                composite.SetTexture("_State", state);
                composite.SetTexture("_Fill", blended);
                composite.SetFloat("_Transparency", .77f);
                composite.SetFloat("_IceGain", .4f);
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
            if(calibration!=null)Object.Destroy(calibration);
            calibration=null;
        }
    }
}
