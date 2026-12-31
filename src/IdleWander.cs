using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Flags=SafeCellQuery.SafeFlags;

namespace OxygenOptional {
    internal static class IdleWander {
        static int graceSeconds;
        sealed class Window {
            internal double first;
        }
        // One timer per worker, shared by all reachable docks. A different
        // locker or another chore evaluation must not keep extending it.
        static readonly ConditionalWeakTable<ChoreDriver,Window> pending=
            new ConditionalWeakTable<ChoreDriver,Window>();
        static readonly Chore.Precondition pause=new Chore.Precondition {
            id="OO_IdleBeforeSuitReturn",
            description="等待空闲归还气压服",
            sortOrder=100,
            canExecuteOnAnyThread=false,
            fn=CanReturn
        };

        static HarmonyMethod Hook(string name) { return new HarmonyMethod(typeof(IdleWander),name); }
        internal static void Install(Harmony h,int returnSeconds) {
            Entry.Attempt("idle walking destinations",delegate {
                h.Patch(AccessTools.DeclaredMethod(typeof(IdleCellQuery),"Reset"),postfix:Hook("BeginWalk"));
                h.Patch(AccessTools.DeclaredMethod(typeof(IdleCellQuery),"IsMatch",new[]{typeof(int),typeof(int),typeof(int)}),
                    transpiler:new HarmonyMethod(typeof(IdleWander),"PreferComfort"){priority=Priority.Last});
            });
            Entry.Attempt("idle crossing",delegate {
                h.Patch(AccessTools.DeclaredMethod(typeof(SafeCellSensor),"RunSafeCellQuery",new[]{typeof(bool)}),
                    postfix:Hook("Passing"));
            });
            graceSeconds=returnSeconds;
            if(graceSeconds==0) return;
            Entry.Attempt("idle suit return",delegate {
                h.Patch(AccessTools.DeclaredMethod(typeof(ChoreDriver),"SetChore"),postfix:Hook("NewJob"));
                h.Patch(AccessTools.DeclaredMethod(typeof(SuitLocker.ReturnSuitWorkable),"CreateChore"),
                    postfix:Hook("AddDelay"));
            });
        }

        // CreateChore also gets called with the existing pair still alive.
        // Leave the urgent, low-oxygen job and all checkpoint reactions alone.
        static void AddDelay(WorkChore<SuitLocker.ReturnSuitWorkable> ___idleChore) {
            if(___idleChore==null || ___idleChore.choreType!=Db.Get().ChoreTypes.ReturnSuitIdle) return;
            foreach(var current in ___idleChore.GetPreconditions())
                if(current.condition.id==pause.id) return;
            ___idleChore.AddPrecondition(pause,null);
        }
        static bool CanReturn(ref Chore.Precondition.Context context,object data) {
            var worker=context.consumerState;
            var driver=worker==null?null:worker.choreDriver;
            var clock=GameClock.Instance;
            if(driver==null || driver.smi==null || clock==null || driver.GetCurrentChore()==context.chore) return true;
            double now=clock.GetTimeAsDouble();
            Window wait;
            if(!pending.TryGetValue(driver,out wait)) {
                wait=new Window{first=now};
                pending.Add(driver,wait);
            }
            return Allowed(wait.first,now);
        }
        static bool Allowed(double first,double now) {
            return now<first || now-first>=graceSeconds;
        }
        static void NewJob(ChoreDriver __instance,Chore.Precondition.Context __0) {
            if(__0.chore==null || __0.chore is IdleChore || __0.chore is WorkChore<SuitLocker.ReturnSuitWorkable>) return;
            pending.Remove(__instance);
        }

        // Another walker can reserve our current tile just as we cross it.
        // Leave the next idle destination to the normal idle query if occupancy
        // is the only issue. Never relax oxygen, temperature, radiation, liquid,
        // construction, ladder or tube checks, or change a non-idle task.
        static void Passing(bool __0,MinionBrain ___brain,ref int ___cell) {
            if(__0 || ___cell==Grid.InvalidCell || ___brain==null) return;
            var driver=___brain.GetComponent<ChoreDriver>();
            if(driver==null || !(driver.GetCurrentChore() is IdleChore)) return;
            int here=Grid.PosToCell(___brain);
            if(!Grid.IsValidCell(here)) return;
            var flags=SafeCellQuery.GetFlags(here,___brain,false,0);
            if(OnlyOccupied(flags)) ___cell=Grid.InvalidCell;
        }
        static bool OnlyOccupied(Flags flags) {
            return (flags&Flags.AllSafeFlags)==(Flags.AllSafeFlags&~Flags.IsClear);
        }

        // The stock idle query keeps the last legal candidate until its cost
        // budget runs out. Keep that rule among equally comfortable cells, but
        // avoid walking from a safe floor into radiation, heat or cold only to
        // trigger the independent MoveToSafety chore. In a uniformly hot area
        // the original choices remain available. No extra path/temperature query.
        [ThreadStatic] static int best;
        static void BeginWalk() { best=0; }
        static Flags Prefer(Flags flags,bool swim) {
            const Flags required=Flags.IsClear|Flags.IsNotLadder|Flags.IsNotTube|Flags.IsBreathable;
            if((flags&required)!=required || ((flags&Flags.IsNotLiquid)==0 &&
               (!swim || (flags&Flags.IsNotLiquidOnMyFace)==0))) return flags;
            int rank=(int)(flags&(Flags.IsNotRadiated|Flags.CorrectTemperature));
            if(rank<best) return flags&~Flags.IsClear;
            best=rank;
            return flags;
        }
        static IEnumerable<CodeInstruction> PreferComfort(IEnumerable<CodeInstruction> instructions) {
            var code=new List<CodeInstruction>(instructions);
            var get=AccessTools.DeclaredMethod(typeof(SafeCellQuery),"GetFlags");
            var swim=AccessTools.Field(typeof(IdleCellQuery),"canSwim");
            var prefer=AccessTools.DeclaredMethod(typeof(IdleWander),"Prefer");
            if(get==null || get.ReturnType!=typeof(Flags) || swim==null || swim.FieldType!=typeof(bool))
                return Entry.Keep(code,"Idle cell safety checks");
            int at=-1;
            for(int i=0;i<code.Count;i++) {
                if(!code[i].Calls(get)) continue;
                if(at!=-1) return Entry.Keep(code,"Idle cell safety checks");
                at=i;
            }
            if(at<0) return Entry.Keep(code,"Idle cell safety checks");
            code.InsertRange(at+1,new[]{new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Ldfld,swim),new CodeInstruction(OpCodes.Call,prefer)});
            return code;
        }
    }
}
