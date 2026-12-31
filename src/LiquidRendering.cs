using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using NewEffects;
using Object=UnityEngine.Object;

namespace OxygenOptional {
    // Render-only. The simulation, shared material and global textures stay native.
    internal static class LiquidRendering {
        static Shader shader;
        static Material material;
        static WaterRegions regions;
        static WaterCubes instance;
        static string warning;
        static bool drawing;
        const string Prefix="[OxygenOptional/Liquids] ";
        // The mod menu may load before elements are registered. Resolve the saved
        // tag names only when the world is ready, including the active DLC.
        static HashSet<string> selected;

        internal static bool HasLegacy(Element e) {
            return e!=null && e.IsLiquid && e.substance!=null &&
                LegacyLiquidCatalog.Supports(e.tag.Name);
        }

        internal static HashSet<string> LegacyTags(IDictionary<string,int> choices) {
            var result=new HashSet<string>(StringComparer.Ordinal);
            foreach(var pair in choices)
                if(pair.Value==1 && LegacyLiquidCatalog.Supports(pair.Key))
                    result.Add(pair.Key);
            return result;
        }

        static string Unsupported() {
            if(!Array.Exists(AppDomain.CurrentDomain.GetAssemblies(),a=>a.GetName().Name=="OniMoono.UnityEngine"))
                return "U58 版本需要 Moono，当前启动方式将跟随最新。";
            var api=SystemInfo.graphicsDeviceType;
            if(api!=GraphicsDeviceType.OpenGLCore && api!=GraphicsDeviceType.Direct3D11 && api!=GraphicsDeviceType.Vulkan)
                return "当前图形接口暂不支持，已跟随最新。Moono 支持 Vulkan、OpenGL 和 Direct3D 11。";
            return null;
        }

        internal static string Hint() {
            return warning ?? Unsupported() ?? "U58 由 Moono 重绘，无需旧版文件。高分辨率、新旧液体相接都会增加绘制开销。";
        }

        internal static void Install(Harmony h,IDictionary<string,int> choices) {
            selected=LegacyTags(choices);
            if(selected.Count==0) return;
            string reason=Unsupported();
            if(reason!=null){Skip(reason,null);return;}
            var init=AccessTools.DeclaredMethod(typeof(WaterCubes),"Init",Type.EmptyTypes);
            var frame=AccessTools.DeclaredMethod(typeof(PropertyTextures),"LateUpdate",Type.EmptyTypes);
            var end=AccessTools.DeclaredMethod(typeof(WaterCubes),"DestroyInstance",Type.EmptyTypes);
            if(init==null || frame==null || end==null) {
                Skip("游戏液体渲染接口发生变化，已跟随最新。",null);
                return;
            }
            h.Patch(end,prefix:new HarmonyMethod(typeof(LiquidRendering),"Release"));
            h.Patch(frame,postfix:new HarmonyMethod(typeof(LiquidRendering),"Frame"){priority=Priority.Last});
            h.Patch(init,postfix:new HarmonyMethod(typeof(LiquidRendering),"Prepare"){priority=Priority.Last});
            UnityEngine.Debug.Log(Prefix+"Installed "+SystemInfo.graphicsDeviceType);
        }

        static void Prepare(WaterCubes __instance) {
            Release();
            warning=null;
            instance=__instance;
        }

        static void Start() {
            var ids=new HashSet<SimHashes>();
            foreach(var e in ElementLoader.elements)
                if(HasLegacy(e) && selected.Contains(e.tag.Name)) ids.Add(e.id);
            if(ids.Count==0) {
                // Absent content may be enabled again in another saved game.
                instance=null;
                return;
            }
            if(!WaterRegions.Supports(instance)) {
                Skip("当前水面未使用兼容的原版着色器，本局保留现有渲染。",null);
                return;
            }
            var renderer=instance.waterRenderer;
            shader=ViewProgram.Create();
            if(shader==null || !shader.isSupported)throw new NotSupportedException("Cannot bind independent material");
            material=new Material(shader){renderQueue=renderer.sharedMaterial.renderQueue};
            regions=new WaterRegions(instance,material,ids);
            UnityEngine.Debug.Log(Prefix+"Bound "+shader.name+" on "+SystemInfo.graphicsDeviceType+" elements="+ids.Count);
        }

        // Read the two frame textures only after the original TextureLerper has
        // advanced. On a failed startup Release clears instance, avoiding retries.
        static void Frame(PropertyTextures __instance) {
            if(instance==null || __instance!=PropertyTextures.instance || CameraController.Instance==null ||
               !Game.Instance || !Game.Instance.baseAlreadyCreated) return;
            try {
                if(regions==null) {
                    if(Shader.GetGlobalTexture("_LiquidTex")==null ||
                       Shader.GetGlobalTexture("_LiquidDataTex")==null) return;
                    Start();
                    if(regions==null) return;
                }
                if(!regions.Refresh()) {
                    Skip("液体网格或着色器已被替换，本局停止 U58 绘制，保留当前渲染。",null);
                    return;
                }
                if(!drawing && regions.SelectedCells>0 && regions.OldRenderer.enabled) {
                    drawing=true;
                    UnityEngine.Debug.Log(Prefix+"Drawing selected cells="+regions.SelectedCells+" quads="+regions.Quads);
                }
            } catch(Exception ex) {
                Skip("U58 版本绘制失败，已跟随最新。详见游戏日志。",ex);
            }
        }

        static void Skip(string message,Exception error) {
            Release();
            warning=message;
            UnityEngine.Debug.LogWarning(Prefix+message+(error!=null?" "+error.ToString():""));
        }

        static void Release() {
            var prevRegions=regions;var prevMaterial=material;var prevShader=shader;
            regions=null;material=null;shader=null;instance=null;drawing=false;
            if(prevRegions!=null) Clean(prevRegions.Dispose);
            if(prevMaterial!=null) Clean(delegate{Object.Destroy(prevMaterial);});

            if(prevShader!=null) {
                Clean(delegate{Object.Destroy(prevShader);});
                UnityEngine.Debug.Log(Prefix+"Released");
            }
        }
        static void Clean(System.Action action) {
            try { action(); }
            catch(Exception ex){UnityEngine.Debug.LogWarning(Prefix+"Cleanup: "+ex);}
        }
    }
}
