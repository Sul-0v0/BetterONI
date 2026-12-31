using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace OxygenOptional {
    internal static class DragEdgePan {
        static float range, speed;
        static FieldInfo screenStack;
        static bool disabled;

        internal static void Install(Harmony h,int rangePercent,int speedPercent) {
            range=Mathf.Clamp(rangePercent,1,10)/100f;
            speed=Mathf.Clamp(speedPercent,25,200)/100f;
            screenStack=AccessTools.Field(typeof(KScreenManager),"screenStack");
            if(screenStack==null || screenStack.FieldType!=typeof(List<KScreen>))
                throw new System.MissingFieldException("KScreenManager.screenStack");
            h.Patch(AccessTools.DeclaredMethod(typeof(CameraController),"NormalCamUpdate"),
                postfix:new HarmonyMethod(typeof(DragEdgePan),"AfterCamera"));
        }

        // NormalCamUpdate runs before ConstrainToWorld and the cursor/visible-area update.
        // Keep the extra movement out of the keyboard flags and their inertia accumulator.
        static void AfterCamera(CameraController __instance,bool ___panning,bool ___panLeft,
            bool ___panRight,bool ___panUp,bool ___panDown) {
            if(disabled || ReferenceEquals(DragAssist.Active,null) || ___panning || ___panLeft || ___panRight ||
                ___panUp || ___panDown || !KInputManager.isFocused || KInputManager.currentControllerIsGamepad ||
                KInputManager.isMousePosLocked || !Input.GetMouseButton(0) || !CameraController.IsMouseOverGameWindow)
                return;
            try { TryPan(__instance,KInputManager.GetMousePos(),Screen.width,Screen.height,Time.unscaledDeltaTime); }
            catch(System.Exception e) {
                disabled=true;
                Debug.LogWarning("[OxygenOptional] Edge panning disabled for this session: "+e);
            }
        }

        static bool TryPan(CameraController camera,Vector3 mouse,int width,int height,float dt) {
            if(ReferenceEquals(DragAssist.Active,null) || width<2 || height<2 || !(dt>0f) ||
                mouse.x<0f || mouse.y<0f || mouse.x>=width || mouse.y>=height) return false;
            float x=Axis(mouse.x,width),y=Axis(mouse.y,height);
            if(x==0f && y==0f) return false;
            if(camera==null || camera.DisableUserCameraControl || camera.FreeCameraEnabled ||
                camera.isTargetPosSet || camera.followTarget!=null || camera.activeFadeRoutine!=null ||
                camera.baseCamera==null || ClusterManager.Instance==null || ModalOpen()) return false;
            var world=ClusterManager.Instance.activeWorld;
            if(world==null) return false;

            // Match native key travel at the current zoom, including its ten-frame hitch cap.
            float step=camera.keyPanningSpeed*camera.OrthographicSize/20f*Mathf.Min(dt*60f,10f)*speed;
            float length2=x*x+y*y;
            if(length2>1f) step/=Mathf.Sqrt(length2);
            var cursor=camera.baseCamera.ViewportToWorldPoint(new Vector3(mouse.x/width,mouse.y/height,0f));
            var min=world.minimumBounds;
            var max=world.maximumBounds;
            x=Limit(x*step,cursor.x,min.x,max.x);
            y=Limit(y*step,cursor.y,min.y,max.y);
            if(x==0f && y==0f) return false;
            camera.SetPosition(camera.transform.position+new Vector3(x,y,0f));
            return true;
        }

        // Accelerate smoothly from the inner edge of the band to the outermost pixel.
        static float Axis(float cursor,int dimension) {
            float distance=Mathf.Min(cursor,dimension-1f-cursor);
            float t=Mathf.Clamp01(1f-distance/(dimension*range));
            float amount=t*t*(3f-2f*t);
            return cursor<dimension*0.5f ? -amount : amount;
        }

        // Stop each axis independently at the same bounds as DragTool.ClampPositionToWorld.
        static float Limit(float delta,float cursor,float min,float max) {
            return delta>0f ? Mathf.Min(delta,Mathf.Max(0f,max-cursor)) :
                Mathf.Max(delta,Mathf.Min(0f,min-cursor));
        }

        static bool ModalOpen() {
            var manager=KScreenManager.Instance;
            if(manager==null) return true;
            var screens=(List<KScreen>)screenStack.GetValue(manager);
            if(screens==null) return true;
            for(int i=screens.Count-1;i>=0;i--) {
                var screen=screens[i];
                if(screen!=null && screen.IsModal() && screen.IsScreenActive()) return true;
            }
            return false;
        }
    }
}
