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
        internal static Dictionary<string,bool> Snapshot() => new Dictionary<string,bool>(flags,StringComparer.OrdinalIgnoreCase);
        internal static void Reload(string data) => Init(data,print);
        internal static void Init(string data, Action<string> output)
        {
            print = output;
            latest = Path.GetFullPath(Path.Combine(data,"..","MelonLoader","Latest.log"));
            try
            {
                Directory.CreateDirectory(data);
                var file = Path.Combine(data,"FlotsamMod.Console.cfg");
                if (!File.Exists(file)) File.WriteAllText(file,
@"# Only controls console information. Ctrl+Shift+F8 opens live settings.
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
ExtraTowerRadius = true
ShowFPS = true
AdvancedFPS = true
");
                var existing = File.ReadAllText(file);
                const string section = "[ConsoleLogging.Config]";
                int pos = existing.IndexOf(section,StringComparison.OrdinalIgnoreCase);
                if (pos >= 0 && !System.Text.RegularExpressions.Regex.IsMatch(existing, @"(?im)^\s*ExtraTowerRadius\s*="))
                    File.WriteAllText(file,existing.Insert(pos+section.Length,Environment.NewLine+"ExtraTowerRadius = true"+Environment.NewLine));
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
}
