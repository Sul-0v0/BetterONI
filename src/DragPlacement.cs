using UnityEngine;

namespace OxygenOptional {
    internal static class DragPlacement {
        // Retain a visible native centre. If clipped, centre on the intersection
        // with the viewport, without changing the size reported by DragTool.
        static float Axis(float lo,float hi,float centre,float radius,float margin) {
            float min=lo+margin,max=hi-margin;
            if(min>=max) return (lo+hi)*.5f;
            if(centre>=min && centre<=max) return centre;
            float first=Mathf.Max(lo,centre-radius);
            float last=Mathf.Min(hi,centre+radius);
            return Mathf.Clamp(first<last?(first+last)*.5f:centre,min,max);
        }
        internal static Vector2 Fit(Rect safe,Vector2 centre,Vector2 radius,Vector2 half,Vector2 mouse) {
            float x=Axis(safe.xMin,safe.xMax,centre.x,radius.x,half.x);
            float y=Axis(safe.yMin,safe.yMax,centre.y,radius.y,half.y);
            // The game's two-line tool hint opens below and to the right of
            // the pointer. A short backwards drag often lands inside this hint.
            if(x+half.x>mouse.x-15 && x-half.x<mouse.x+165 &&
               y+half.y>mouse.y-150 && y-half.y<mouse.y+12) {
                float above=mouse.y+half.y+20,below=mouse.y-half.y-158;
                if(above<=safe.yMax-half.y) y=above;
                else if(mouse.x-half.x-20>=safe.xMin+half.x) x=mouse.x-half.x-20;
                else if(below>=safe.yMin+half.y) y=below;
                else if(mouse.x+half.x+170<=safe.xMax-half.x) x=mouse.x+half.x+170;
            }
            return new Vector2(x,y);
        }
    }
}
