using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using MelonLoader;

namespace FlotsamMod
{
    internal static class Meter
    {
        private static readonly float[] times = new float[2048];
        private static int frames;
        private static float elapsed, peak, nextLog;
        private static string display;
        internal static bool Show, Advanced;
        internal static void Sample(float ms) { peak = Math.Max(peak,ms); }
        internal static void Tick()
        {
            if (!DebugMenu.BlockPlain && Input.GetKeyDown(KeyCode.F8))
            {
                Show = !Show;
                elapsed = peak = 0;
                frames = 0;
                display = null;
            }
            if (!Show) return;
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0) return;
            times[frames++] = dt;
            elapsed += dt;
            if (elapsed < 1 && frames < times.Length) return;
            display = $"{frames/elapsed:F0} FPS";
            if (Advanced)
            {
                Array.Sort(times,0,frames);
                int slow = (frames+99)/100;
                float sum = 0;
                for (int j=frames-slow;j<frames;j++) sum += times[j];
                display += $"   {1000*elapsed/frames:F1} ms   1% low {slow/sum:F0}\nManaged {GC.GetTotalMemory(false)/1048576} MB   Map peak {peak:F2} ms";
            }
            if (Time.unscaledTime >= nextLog)
            {
                nextLog = Time.unscaledTime+15;
                ConsoleInfo.Info("Performance",display.Replace("\n","   "));
            }
            frames = 0;
            elapsed = peak = 0;
        }

        internal static void Draw()
        {
            if (Show && display != null && Event.current.type == EventType.Repaint)
                GUI.Box(new Rect(8,36,Advanced ? 280 : 88,Advanced ? 46 : 26),display);
        }
    }
}
