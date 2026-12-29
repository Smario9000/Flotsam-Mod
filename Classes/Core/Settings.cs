using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using MelonLoader;
using MelonLoader.InternalUtils;
using MelonLoader.Utils;


namespace FlotsamMod
{
    internal static class Settings
    {
        internal static int TowerBonus { get; private set; } = LiveOptions.DefaultBonus;
        internal static bool FemaleOnly { get; private set; }
        internal static int StartingCharacters { get; private set; }
        internal static int FoodPerExtraDrifter { get; private set; }
        internal static int FreshWaterPerExtraDrifter { get; private set; }
        private const string FoodDefault = "# Extra food per drifter above three (0-100).\nFoodPerExtraDrifter = 2\n";
        private const string WaterDefault = "# Extra fresh water per drifter above three (0-100).\nFreshWaterPerExtraDrifter = 2\n";
        internal static int ParseRate(string value) =>
            int.TryParse(value, out int rate) && rate >= 0 && rate <= 100 ? rate : 2;
        internal static bool TownViewArrowKeys { get; private set; }
        internal static bool TownMiniMap { get; private set; }
        private const string MapDefault = "# Show the compass and explored waters in town view.\nTownMiniMap = true\n";
        private const string KeysDefault = "# Experimental arrow controls in normal town view.\nTownViewArrowKeys = true\n";
        private const string CrewDefault = "# Total crew for new games (3-100). Scroll to edit extra crew.\nStartingCharacters = 3\n";

        internal static bool Read(string data)
        {
            Directory.CreateDirectory(data);
            string file = Path.Combine(data, "FlotsamMod.cfg");
            CoastPanel.FilePath = file; CoastPanel.Seconds = 2.3f; bool hasCoast = false;
            if (!File.Exists(file))
                File.WriteAllText(file, "# Ctrl+Shift+F8 opens live settings.\nFemaleOnly = true\n" + CrewDefault + FoodDefault + WaterDefault + KeysDefault + MapDefault);

            bool? female = null;
            bool hasBonus=false;
            TowerBonus=LiveOptions.DefaultBonus;
            bool hasShow = false, hasAdvanced = false;
            Meter.Show = Meter.Advanced = true;
            bool hasFood = false, hasWater = false;
            FoodPerExtraDrifter = FreshWaterPerExtraDrifter = 2;
            bool hasCrew = false, hasKeys = false, hasMap = false;
            TownMiniMap = true;
            TownViewArrowKeys = true;
            StartingCharacters = 3;
            foreach (string raw in File.ReadLines(file))
            {
                var pair = raw.Split('#')[0].Split(new[] { '=' }, 2);
                if (pair.Length != 2) continue;
                string key = pair[0].Trim(), value = pair[1].Trim();
                if (key.Equals("ExtraTowerRadius",StringComparison.OrdinalIgnoreCase))
                {
                    hasBonus=true;
                    if(int.TryParse(value,out int bonus) && LiveOptions.ValidBonus(bonus)) TowerBonus=bonus;
                    else MelonLogger.Warning("Invalid ExtraTowerRadius. Using 125.");
                }
                if (key.Equals("CoastSeconds", StringComparison.OrdinalIgnoreCase)) { hasCoast = true; if (CoastPanel.Parse(value,out float seconds)) CoastPanel.Seconds = seconds; else MelonLogger.Warning("Invalid CoastSeconds. Using 2.3 seconds."); }
                if (key.Equals("ShowFPS",StringComparison.OrdinalIgnoreCase)) { hasShow = true; Meter.Show = !bool.TryParse(value,out bool on) || on; }
                if (key.Equals("AdvancedFPS",StringComparison.OrdinalIgnoreCase)) { hasAdvanced = true; Meter.Advanced = !bool.TryParse(value,out bool on) || on; }
                if (key.Equals("FemaleOnly", StringComparison.OrdinalIgnoreCase)
                    && bool.TryParse(value, out bool enabled)) female = enabled;
                if (key.Equals("FoodPerExtraDrifter", StringComparison.OrdinalIgnoreCase))
                {
                    hasFood = true;
                    FoodPerExtraDrifter = ParseRate(value);
                }
                if (key.Equals("FreshWaterPerExtraDrifter", StringComparison.OrdinalIgnoreCase))
                {
                    hasWater = true;
                    FreshWaterPerExtraDrifter = ParseRate(value);
                }
                if (key.Equals("TownMiniMap", StringComparison.OrdinalIgnoreCase))
                {
                    hasMap = true;
                    TownMiniMap = bool.TryParse(value, out bool map) && map;
                }
                if (key.Equals("TownViewArrowKeys", StringComparison.OrdinalIgnoreCase))
                {
                    hasKeys = true;
                    TownViewArrowKeys = bool.TryParse(value, out bool keys) && keys;
                }
                if (!key.Equals("StartingCharacters", StringComparison.OrdinalIgnoreCase)) continue;
                hasCrew = true;
                StartingCharacters = ParseCount(value);
            }
            // Keep supplies beside the crew count on upgrade. Preserve the
            // player's comments, settings and line endings. Don't truncate the
            // existing file if writing the new settings fails.
            if (!hasBonus || !hasCrew || !hasKeys || !hasMap || !hasFood || !hasWater || !hasShow || !hasAdvanced || !hasCoast)
            {
                try
                {
                    var original = File.ReadAllText(file);
                    string nl = original.Contains("\r\n") ? "\r\n" : "\n";
                    string supplies = (hasFood ? "" : FoodDefault) + (hasWater ? "" : WaterDefault);
                    var crew = System.Text.RegularExpressions.Regex.Match(original,
                        @"(?im)^[ \t]*StartingCharacters[ \t]*=[^\r\n]*");
                    string updated = crew.Success
                        ? original.Insert(crew.Index+crew.Length, supplies.Length == 0 ? "" :
                            nl + supplies.TrimEnd('\n').Replace("\n", nl))
                        : original + nl + (CrewDefault + supplies).Replace("\n",nl);
                    if (!hasKeys || !hasMap)
                        updated += nl + ((hasKeys ? "" : KeysDefault) + (hasMap ? "" : MapDefault)).Replace("\n",nl);
                    if (!hasShow) updated += nl + "# F8 toggles the FPS counter for this session." + nl + "ShowFPS = true" + nl;
                    if (!hasAdvanced) updated += nl + "AdvancedFPS = true" + nl;
                    if (!hasBonus) updated += nl + "# Detection radius per enabled watchtower after the first (0 to 1000)." + nl + "ExtraTowerRadius = 125" + nl;
                    if (!hasCoast) updated += nl + "# F9 adjusts town coasting in seconds (0.1 to 10)." + nl + "CoastSeconds = 2.3" + nl;
                    string temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
                    try
                    {
                        File.WriteAllText(temp, updated);
                        File.Replace(temp, file, null);
                    }
                    finally { if (File.Exists(temp)) File.Delete(temp); }
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is NotSupportedException)
                {
                    MelonLogger.Warning("Could not add missing settings. Using defaults. " + e.Message);
                }
            }
            if (!female.HasValue) MelonLogger.Warning("Missing or invalid FemaleOnly. Using false until corrected.");
            FemaleOnly=female ?? false;
            return FemaleOnly;
        }

        // Guard against accidental giant spawn loops. 100 is a mod safeguard,
        // not a tested capacity guarantee for the starting raft.
        internal static int ParseCount(string value) =>
            int.TryParse(value, out int count) && count >= 3 && count <= 100 ? count : 3;
    }
}
