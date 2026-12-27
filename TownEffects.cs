using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace FlotsamMod
{
    internal static class TownEffects
    {
        private static object sound;
        private static DateTime nextLog;
        private static bool running, disabled, lastReverse;
        private static readonly List<Action> restore = new List<Action>();
        private static readonly List<Action<bool>> direction = new List<Action<bool>>();

        internal static void Travel(object engine, object marker, bool reverse)
        {
            if (disabled) return;
            try
            {
                if (!running)
                {
                    running = true;
                    var source = engine as Component;
                    if (!source) return;
                    // WorldMapTownheart.OnStartMove also changes map state.
                    // Play only its existing event, attached to the actual engine.
                    var clip = AccessTools.Field(marker.GetType(),"MovingAudio")?.GetValue(marker);
                    if (clip is UnityEngine.Object asset && asset)
                    {
                        var type = marker.GetType().Assembly.GetType("FMODEvent",true);
                        sound = Activator.CreateInstance(type, clip);
                        if (!(bool)type.GetMethod("Start").Invoke(sound,new object[]{source.gameObject}))
                            sound = null;
                    }
                    var visual = AccessTools.Field(engine.GetType(),"_visual")?.GetValue(engine) as Component;
                    if (!visual)
                    {
                        var building = AccessTools.Property(engine.GetType(),"Buildable")?.GetValue(engine);
                        if (building != null)
                            visual = AccessTools.Property(building.GetType(),"Visual")?.GetValue(building) as Component;
                    }
                    if (visual) StartVisuals(visual);
                    if (DateTime.UtcNow >= nextLog)
                    {
                        nextLog = DateTime.UtcNow.AddSeconds(15);
                        ConsoleInfo.Info("TownEffects",$"Town effects: movement audio {sound != null}, active visual controls {restore.Count}");
                    }
                }
                else if (lastReverse == reverse) return;
                lastReverse = reverse;
                foreach (var change in direction) change(reverse);
            }
            catch (Exception e)
            {
                disabled = true;
                MelonLoader.MelonLogger.Warning("Town effects unavailable: " + e.GetBaseException().Message);
                Stop();
            }
        }

        private static void StartVisuals(Component visual)
        {
            // No guessing a propeller axis or rotating the whole town.
            // Use a movement controller only if this prefab advertises one.
            foreach (var animator in visual.GetComponentsInChildren<Animator>())
            {
                if (!animator.isActiveAndEnabled || !animator.runtimeAnimatorController) continue;
                bool moves = false, reverses = false;
                foreach (var p in animator.parameters)
                {
                    if (p.type != AnimatorControllerParameterType.Bool) continue;
                    moves |= p.name == "IsMoving";
                    reverses |= p.name == "IsReversing";
                }
                if (!moves || animator.GetBool("IsMoving")) continue;
                animator.SetBool("IsMoving",true);
                restore.Add(()=>{ if (animator) animator.SetBool("IsMoving",false); });
                if (!reverses) continue;
                bool old = animator.GetBool("IsReversing");
                direction.Add(value=>{ if (animator) animator.SetBool("IsReversing",value); });
                restore.Add(()=>{ if (animator) animator.SetBool("IsReversing",old); });
            }
            // BoatWakeController belongs to navigator boats. Never borrow
            // their emitters or override particle systems already running.
            foreach (var wake in visual.GetComponentsInChildren<ParticleSystem>())
            {
                if (wake.name.IndexOf("wake",StringComparison.OrdinalIgnoreCase)<0 || !wake.isStopped) continue;
                wake.Play(false);
                restore.Add(()=>{ if (wake) wake.Stop(false,ParticleSystemStopBehavior.StopEmitting); });
            }
        }

        internal static void Stop()
        {
            if (!running) return;
            running = false;
            if (sound != null)
            {
                try { sound.GetType().GetMethod("Stop").Invoke(sound,null); }
                catch (Exception e) { MelonLoader.MelonLogger.Warning(e.GetBaseException().Message); }
                sound = null;
            }
            foreach (var reset in restore)
                try { reset(); } catch (Exception e) { MelonLoader.MelonLogger.Warning(e.GetBaseException().Message); }
            restore.Clear();
            direction.Clear();
        }
    }
}
