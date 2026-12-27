using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using MelonLoader;

namespace FlotsamMod
{
    internal static class ConsoleInfo
    {
        private static readonly Dictionary<string,bool> flags = new Dictionary<string,bool>(StringComparer.OrdinalIgnoreCase);
        private static Action<string> print;
        private static string latest;
        private static bool warned;
        internal static void Init(string data, Action<string> output)
        {
            print = output;
            latest = Path.GetFullPath(Path.Combine(data,"..","MelonLoader","Latest.log"));
            try
            {
                Directory.CreateDirectory(data);
                var file = Path.Combine(data,"FlotsamMod.Console.cfg");
                if (!File.Exists(file)) File.WriteAllText(file,
@"# Only controls console information. Restart after editing.
# Warnings and errors always appear. Latest.log keeps all info.
[ConsoleLogging]
MainMod = true
Update = true
TownSteering = false
TownPhysics = false
TownEffects = false
TownheartLiquids = false
TownheartStorage = false
MiniMap = false
Performance = false

[ConsoleLogging.Config]
FemaleOnly = true
StartingCharacters = true
FoodPerExtraDrifter = true
FreshWaterPerExtraDrifter = true
TownViewArrowKeys = true
CoastSeconds = true
TownMiniMap = true
ShowFPS = true
AdvancedFPS = true
");
                flags.Clear();
                string prefix = "";
                foreach (var line in File.ReadLines(file))
                {
                    var raw = line.Split('#')[0].Trim();
                    if (raw.StartsWith("[")) prefix = raw.Equals("[ConsoleLogging.Config]",StringComparison.OrdinalIgnoreCase) ? "Config." : "";
                    var pair = raw.Split('=');
                    if (pair.Length == 2 && bool.TryParse(pair[1].Trim(), out var enabled))
                        flags[prefix+pair[0].Trim()] = enabled;
                }
            }
            catch (Exception e) { MelonLogger.Warning("Console settings unavailable. " + e.Message); }
        }

        internal static void Config(string key,object value) => Info("Config."+key,key+" = "+value);
        internal static void Info(string category,string text)
        {
            var line = "["+category+"] "+text;
            if (flags.TryGetValue(category,out bool enabled) && !enabled)
            {
                // MelonLoader 0.7.5 Bootstrap/Logging/MelonLogger.cs uses
                // shared read/write handles and seeks to EOF on every line.
                try
                {
                    byte[] bytes = System.Text.Encoding.UTF8.GetBytes(
                        $"[{DateTime.Now:HH:mm:ss.fff}] [FlotsamMod] {line}"+Environment.NewLine);
                    using (var stream = new FileStream(latest,FileMode.Append,FileAccess.Write,FileShare.ReadWrite))
                        stream.Write(bytes,0,bytes.Length);
                    return;
                }
                catch (Exception e)
                {
                    if (!warned) MelonLogger.Warning("File-only logging unavailable. Using console. "+e.Message);
                    warned = true;
                }
            }
            print?.Invoke(line);
        }
    }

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
            if (Input.GetKeyDown(KeyCode.F8))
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
