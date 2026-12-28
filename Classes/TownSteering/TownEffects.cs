using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace FlotsamMod
{
    internal static class TownEffects
    {
        private static object sound;
        private static DateTime nextLog, nextSearch, nextSoundCheck;
        private static Func<float,float,float> surface;
        private static Func<bool> playing;
        private static bool running, lastReverse, wakeFailed, visualFailed, audioFailed;
        private static readonly List<Action> restore = new List<Action>();
        private static readonly List<Action<bool>> direction = new List<Action<bool>>();
        private static Transform rotor, hull;
        private static ParticleSystem foam;
        private static float residue;
        private static string visualNames;

        // WorldMapTownheart.OnStartMove uses MovingAudio. Its emitter is attached
        // to the sleeping map. Use the map event without a 3D source and
        // never interrupt Engine._engineEventEmitter (the game's idle sound).
        private static void StartSound(Component source, object marker)
        {
            var clip = AccessTools.Field(marker.GetType(),"MovingAudio")?.GetValue(marker);
            if (!(clip is UnityEngine.Object asset) || !asset) return;
            var type = marker.GetType().Assembly.GetType("FMODEvent",true);
            sound = Activator.CreateInstance(type, clip);
            if (!(bool)type.GetMethod("Start").Invoke(sound,new object[]{null}))
                sound = null;
            else
            {
                var query = type.GetMethod("ReturnIsPlaying", Type.EmptyTypes);
                if (query != null) playing = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>),sound,query);
                nextSoundCheck = DateTime.UtcNow.AddSeconds(1);
            }
        }

        internal static void Travel(object engine, object marker, bool reverse, float distance, float dt, float speed)
        {
            var source = engine as Component;
            if (!source) return;
            bool start = !running;
            running = true;
            if (start)
            {
                // Keep the phase across taps. A replacement engine gets its own bind pose.
                if (hull != source.transform) rotor=null;
                hull = source.transform;
                if (!audioFailed)
                    try { StartSound(source, marker); }
                    catch (Exception e) { audioFailed = true; Failure("audio",e); }
                if (!visualFailed && !rotor)
                    try
                    {
                        var visual = AccessTools.Field(engine.GetType(),"_visual")?.GetValue(engine) as Component;
                        if (!visual)
                        {
                            var building = AccessTools.Property(engine.GetType(),"Buildable")?.GetValue(engine);
                            if (building != null)
                                visual = AccessTools.Property(building.GetType(),"Visual")?.GetValue(building) as Component;
                        }
                        StartVisuals(visual ? visual : source);
                    }
                    catch (Exception e) { visualFailed = true; Failure("visual search",e); }
            }
            // Check once per second. A short event can finish during a long trip.
            // Do not layer a second copy over a loop that is still playing.
            if (!audioFailed && playing != null && DateTime.UtcNow >= nextSoundCheck)
            {
                nextSoundCheck = DateTime.UtcNow.AddSeconds(1);
                try
                {
                    if (!playing())
                    {
                        playing = null;
                        sound.GetType().GetMethod("Stop").Invoke(sound,null);
                        sound = null;
                        StartSound(source,marker);
                    }
                }
                catch (Exception e) { audioFailed = true; Failure("audio check",e); }
            }
            if (!visualFailed)
                try
                {
                    if (start || lastReverse != reverse)
                        foreach (var change in direction) change(reverse);
                    // Positive rotation about forward is clockwise looking from astern.
                    // No animation on a blocked move, turn in place or stationary town.
                    if (rotor && hull)
                        phase = (phase + (reverse ? -1 : 1) * 720f * dt * speed) % 360f;
                }
                catch (Exception e) { visualFailed = true; Failure("propeller",e); }
            lastReverse = reverse;
            if (!wakeFailed)
                try { Wake(engine.GetType().Assembly, reverse, distance, speed); }
                catch (Exception e) { wakeFailed = true; Failure("wake",e); }
            if (start && DateTime.UtcNow >= nextLog)
            {
                nextLog = DateTime.UtcNow.AddSeconds(15);
                ConsoleInfo.Info("TownEffects","Town effects: movement audio " + (sound != null) +
                    ", propeller " + (rotor ? rotor.name : direction.Count > 0 ? "animator" : "unconfirmed") +
                    ", wake " + (foam ? "native material" : "unavailable") + ", visual controls " + restore.Count +
                    (rotor ? "" : ", engine children " + visualNames));
            }
        }

        // An animator can write the bind pose between Update and LateUpdate.
        // Reapply absolute phase after animation instead of losing each step.
        private static Quaternion rest;
        private static float phase;
        internal static void ApplySpin()
        {
            if (visualFailed || !rotor || !hull) return;
            try
            {
                rotor.localRotation = rest;
                rotor.Rotate(hull.forward, phase, Space.World);
            }
            catch (Exception e) { visualFailed = true; Failure("shaft",e); }
        }

        private static void Failure(string part, Exception e) =>
            MelonLoader.MelonLogger.Warning("Town " + part + " unavailable. " + e.GetBaseException().Message);

        private static bool Shaft(string name)
        {
            string n = name.ToLowerInvariant();
            return n.Contains("propeller") || n.Contains("propellor") || n.Contains("propell") ||
                n.Contains("schroef") || n.Contains("propeler") || n == "prop" || n.Contains("rotor");
        }

        private static void StartVisuals(Component visual)
        {
            // A town prefab may have no map-style animator. Restrict direct
            // rotation to a named part under the engine, never the building root.
            var names = new System.Text.StringBuilder();
            foreach (var node in visual.GetComponentsInChildren<Transform>())
            {
                if (node == visual.transform || node == hull) continue;
                if (names.Length < 1200) names.Append(node.name).Append(' ');
                if (rotor || node.GetComponent<ParticleSystem>()) continue;
                var filter = node.GetComponent<MeshFilter>();
                if (!Shaft(node.name) && !(filter && filter.sharedMesh && Shaft(filter.sharedMesh.name))) continue;
                if (node.GetComponentInChildren<Renderer>() == null) continue;
                rotor = node;
                rest = rotor.localRotation;
                phase = 0;
            }
            visualNames = names.ToString();
            if (rotor) return;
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
        }

        // Borrow only the game's wake material. Navigator boats own their
        // emitters, so starting or reparenting one would steal another boat's wake.
        private static void FindWake(System.Reflection.Assembly game)
        {
            nextSearch = DateTime.UtcNow.AddSeconds(10);
            var water = game.GetType("WorldManager")?.GetMethod("WaterHeight",new[]{typeof(float),typeof(float)});
            if (water != null && water.IsStatic && water.ReturnType == typeof(float))
                surface = (Func<float,float,float>)Delegate.CreateDelegate(typeof(Func<float,float,float>),water);
            var controller = game.GetType("BoatWakeController");
            if (controller == null) return;
            foreach (Component boat in Resources.FindObjectsOfTypeAll(controller))
            foreach (var template in boat.GetComponentsInChildren<ParticleSystemRenderer>(true))
            {
                if (!template.sharedMaterial) continue;
                if (!template.GetComponent(game.GetType("RateOverDistance",true)) &&
                    template.name.IndexOf("wake",StringComparison.OrdinalIgnoreCase)<0) continue;
                var obj = new GameObject("FlotsamMod Town Wake");
                obj.layer = template.gameObject.layer;
                foam = obj.AddComponent<ParticleSystem>();
                foam.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = foam.main;
                main.playOnAwake = false;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 384;
                main.startLifetime = 1.65f;
                main.startSize = new ParticleSystem.MinMaxCurve(.38f,.85f);
                main.startSpeed = 0;
                var emission = foam.emission; emission.enabled = false;
                var shape = foam.shape; shape.enabled = false;
                var render = obj.GetComponent<ParticleSystemRenderer>();
                render.sharedMaterial = template.sharedMaterial;
                render.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
                var gradient = new Gradient();
                gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                    new[]{new GradientAlphaKey(.05f,0),new GradientAlphaKey(.75f,.12f),new GradientAlphaKey(0,1)});
                var color = foam.colorOverLifetime;
                color.enabled = true;
                color.color = gradient;
                // A material can ignore particle alpha. Also shrink each ripple.
                var size = foam.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f,
                    new AnimationCurve(new Keyframe(0,.6f),new Keyframe(.3f,1f),new Keyframe(1,0)));
                foam.Play(false);
                return;
            }
        }

        private static void Wake(System.Reflection.Assembly game, bool reverse, float distance, float speed)
        {
            if (!hull) return;
            if (!foam && DateTime.UtcNow >= nextSearch) FindWake(game);
            if (!foam) return;
            residue = Math.Min(2, residue + distance * 1.8f);
            while (residue >= 1)
            {
                residue -= 1;
                // Sample both axes of the assembled raft. Outermost crossings
                // skip shared deck seams. Stagger cuts so thin docks get turns.
                var shapes = TownSteering.hulls;
                if (shapes.Count == 0) { Ripple(hull.position,hull.right,reverse,speed); continue; }
                offset = (offset + .382f) % 1f;
                for (int axis=0; axis<2; axis++)
                {
                    bool swap = axis == 1;
                    float min = float.MaxValue, max = float.MinValue;
                    foreach (var poly in shapes)
                    foreach (var v in poly)
                    {
                        float u = swap ? v.y : v.x;
                        min = Math.Min(min,u);
                        max = Math.Max(max,u);
                    }
                    for (int i=0;i<5;i++)
                    {
                        float cut = min + (max-min)*(i+offset)/5;
                        if (!Span(swap,cut,out float low,out float high)) continue;
                        for (int sign=-1;sign<=1;sign+=2)
                        {
                            float edge = sign<0 ? low : high;
                            var normal = swap ? new Vector3(sign,0,0) : new Vector3(0,0,sign);
                            Ripple(swap ? new Vector3(edge,0,cut) : new Vector3(cut,0,edge),normal,reverse,speed);
                        }
                    }
                }
            }
        }

        private static float offset;
        private static bool Span(bool swap,float cut,out float low,out float high)
        {
            low = float.MaxValue;
            high = float.MinValue;
            foreach (var poly in TownSteering.hulls)
            for (int i=0,j=poly.Length-1;i<poly.Length;j=i++)
            {
                var a=poly[j]; var b=poly[i];
                float u=swap?a.y:a.x, v=swap?b.y:b.x;
                if ((u>cut)==(v>cut)) continue;
                float t=(cut-u)/(v-u);
                float cross=swap?a.x+t*(b.x-a.x):a.y+t*(b.y-a.y);
                low=Math.Min(low,cross);
                high=Math.Max(high,cross);
            }
            return high>low;
        }

        private static void Ripple(Vector3 point,Vector3 outward,bool reverse,float speed)
        {
            point += outward * .18f;
            point.y = (surface?.Invoke(point.x,point.z) ?? 0) + .08f;
            foam.Emit(new ParticleSystem.EmitParams {
                position = point,
                velocity = (Vector3.forward * (reverse ? 2f : -2f) + outward * 1.35f) * (.35f + speed)
            },1);
        }

        internal static void Clear()
        {
            Stop();
            rotor=hull=null;
            phase=0;
            if (foam) UnityEngine.Object.Destroy(foam.gameObject);
            foam = null;
            audioFailed = visualFailed = wakeFailed = false;
            nextSearch = DateTime.MinValue;
        }

        internal static void Stop()
        {
            if (!running) return;
            running = false;
            // Leave the last emitted foam to fade out naturally.
            // Unity may restore the bind pose at idle. LateUpdate holds the last angle.
            residue = 0;
            playing = null;
            if (sound != null)
            {
                try { sound.GetType().GetMethod("Stop").Invoke(sound,null); }
                catch (Exception e) { Failure("audio stop",e); }
                sound = null;
            }
            foreach (var reset in restore)
                try { reset(); } catch (Exception e) { Failure("animation reset",e); }
            restore.Clear();
            direction.Clear();
        }
    }
}
