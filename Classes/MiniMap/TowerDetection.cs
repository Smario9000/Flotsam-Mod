using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace FlotsamMod
{
    internal static class TowerDetection
    {
        static FieldInfo instances,watch,normal;
        static MethodInfo enabled;
        static bool installed, warned;
        static object current;
        internal static void Install(Assembly game)
        {
            var tower=game.GetType("WatchTower",true);
            var map=game.GetType("WorldMap",true);
            instances=AccessTools.Field(tower,"_instances");
            enabled=AccessTools.Method(tower,"IsEnabled",Type.EmptyTypes);
            watch=AccessTools.Field(map,"_watchFOWRange");
            normal=AccessTools.Field(map,"_defaultFOWRange");
            if(instances==null || enabled==null || watch?.FieldType!=typeof(float) || normal?.FieldType!=typeof(float))
                throw new MissingMemberException("Watchtower API changed");
            var h=new HarmonyLib.Harmony("Smario9000.FlotsamMod.Detection");
            try
            {
                h.Patch(AccessTools.DeclaredMethod(map,"UpdateScouting"),
                    prefix:new HarmonyMethod(typeof(TowerDetection),nameof(Observe)),
                    transpiler:new HarmonyMethod(typeof(TowerDetection),nameof(Expand)));
                // Ensure the game can populate the additional strip near a world tile boundary.
                h.Patch(AccessTools.DeclaredMethod(game.GetType("WorldMapManager",true),"ReturnTileSpawningRange"),
                    transpiler:new HarmonyMethod(typeof(TowerDetection),nameof(Expand)));
                installed=true;
            }
            catch { h.UnpatchSelf(); throw; }
        }

        static void Observe(object __instance) => current=__instance;

        // Only extend the tower branch. Keep the original serialized ranges,
        // the landmark scout gate and the minimap's zoom calculation intact.
        static IEnumerable<CodeInstruction> Expand(IEnumerable<CodeInstruction> instructions,MethodBase __originalMethod)
        {
            int matches=0;
            foreach(var op in instructions)
            {
                yield return op;
                if(__originalMethod.Name=="UpdateScouting" ?
                    op.opcode==OpCodes.Ldfld && Equals(op.operand,watch) :
                    op.operand is MethodInfo m && m.Name=="ReturnTileSpawningRange" && m.DeclaringType==watch.DeclaringType)
                {
                    matches++;
                    yield return new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(TowerDetection),nameof(Extended)));
                }
            }
            if(matches!=1) throw new InvalidOperationException("Unexpected detection range reads");
        }

        static int Count()
        {
            int count=0;
            if(instances.GetValue(null) is IEnumerable list)
                foreach(var t in list)
                    if(t is Component live && live && (bool)enabled.Invoke(t,null)) count++;
            return count;
        }

        static float Extended(float native)
        {
            if(!installed || Settings.TowerBonus==0) return native;
            try { return LiveOptions.Extend(native,Count(),Settings.TowerBonus); }
            catch(Exception e)
            {
                if(!warned) MelonLoader.MelonLogger.Warning("Tower bonus skipped. "+e.GetBaseException().Message);
                warned=true;
                return native;
            }
        }

        internal static string Preview(int bonus)
        {
            if(!installed) return "Detection hook unavailable";
            if(!(current is Component map) || !map) return "Open Map View to sample the game's ranges.";
            try
            {
                int n=Count();
                float radius=LiveOptions.Extend((float)(n>0?watch:normal).GetValue(map),n,bonus);
                return $"Active towers  {n}     Radius  {radius:0.#}     Diameter  {2*radius:0.#}";
            }
            catch { return "Waiting for world data"; }
        }
    }
}
