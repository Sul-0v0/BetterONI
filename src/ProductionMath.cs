using System;

namespace OxygenOptional {
    // Pure units and queue policy, also exercised by the offline checks.
    internal static class ProductionMath {
        internal static bool StockRate(float kg,int grams) {
            return Math.Abs(kg-grams/1000f)<0.000001f;
        }
        internal static bool RescaleHeat(ref float direct,ref float exhaust,int stock,int watts) {
            if(stock<=0 || watts<0 || direct<0 || exhaust<0 || !StockRate(direct+exhaust,stock)) return false;
            float factor=watts/(float)stock;
            direct*=factor;
            exhaust*=factor;
            return true;
        }
        internal static float JournalsPerSecond(int perCycle) {
            return perCycle>0 ? perCycle/600f : 1f/60f;
        }
        internal static float TimeRemaining(float mass,int perCycle) {
            return Math.Max(mass,0f)/JournalsPerSecond(perCycle);
        }
        internal static int Complete(int queue,bool produced) {
            return produced && queue>0?queue-1:queue;
        }
        internal static int Adjust(int queue,int delta,int limit) {
            return (int)Math.Max(0,Math.Min(limit,(long)Math.Max(0,queue)+delta));
        }
        internal static float Available(float total,float reserved) {
            return Math.Max(0f,total-Math.Max(0f,reserved));
        }
    }
}
