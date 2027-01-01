using HarmonyLib;

namespace OxygenOptional {
    internal static class RailCargoVisibility {
        internal static void Install(Harmony h){
            Entry.Attempt("rail cargo visibility",delegate{
                h.Patch(AccessTools.DeclaredMethod(typeof(SolidConduitSerializer),"Deserialize"),
                    postfix:new HarmonyMethod(typeof(RailCargoVisibility),"Restored"));
            });
        }
        // During deserialization neither the rails nor the item renderers are
        // guaranteed to exist yet. Inspect only occupied rails once both have
        // spawned. Do not intercept normal bridge transfers or retain cargo.
        static void Restored(){
            var game=Game.Instance;
            if(game==null) return;
            game.OnSpawnComplete-=Repair;
            game.OnSpawnComplete+=Repair;
        }
        static void Repair(){
            var game=Game.Instance;
            if(game==null) return;
            game.OnSpawnComplete-=Repair;
            var flow=game.solidConduitFlow;
            if(flow==null) return;
            foreach(int cell in flow.GetSOAInfo().Cells){
                if(!Grid.IsValidCell(cell)) continue;
                var handle=flow.GetContents(cell).pickupableHandle;
                if(!handle.IsValid()) continue;
                var item=flow.GetPickupable(handle);
                if(item==null) continue;
                var anim=item.GetComponent<KBatchedAnimController>();
                if(anim!=null) anim.SetSceneLayer(Grid.SceneLayer.SolidConduitContents);
            }
        }
    }
}
