using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

namespace FlotsamMod
{
    internal static class CoastPanel
    {
        internal static string FilePath;
        internal static float Seconds = 2.3f;
        internal static bool Open;
        internal static float Remaining;
        private static string edit, message;
        private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

        internal static bool Parse(string text, out float value) =>
            float.TryParse(text.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint,
                Culture, out value) && value >= .1f && value <= 10f;

        internal static void Tick()
        {
            if (!Settings.TownViewArrowKeys || !Application.isFocused) { Open = false; return; }
            if (DebugMenu.BlockPlain || !Input.GetKeyDown(KeyCode.F9)) return;
            Open = !Open;
            Editing = false;
            edit = Seconds.ToString(Culture);
            message = "Change takes effect on the next release.";
        }

        internal static void Save(float value)
        {
            // Preserve the player's other settings and inline comments.
            string text = File.ReadAllText(FilePath);
            string line = "CoastSeconds = " + value.ToString(Culture);
            var pattern = new Regex(@"(?im)^[ \t]*CoastSeconds[ \t]*=[^#\r\n]*");
            string updated = pattern.IsMatch(text) ? pattern.Replace(text, line + " ") :
                text + Environment.NewLine + line + Environment.NewLine;
            string temp = FilePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, updated);
                File.Replace(temp, FilePath, null);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
            Seconds = value;
            ConsoleInfo.Config("CoastSeconds", value);
        }

        internal static void Draw()
        {
            if (!Open) return;
            GUI.Box(new Rect(10,90,320,164),"Town coasting  •  F9 to close");
            GUI.Label(new Rect(24,117,294,24),"Seconds after releasing ↑ or ↓   (0.1–10)");
            GUI.SetNextControlName("FlotsamModSeconds");
            edit = GUI.TextField(new Rect(24,144,92,28),edit,10);
            if (GUI.Button(new Rect(124,144,96,28),"Apply & save"))
            {
                GUI.FocusControl(null);
                if (!Parse(edit,out float value)) message = "Enter a number from 0.1 to 10.";
                else try { Save(value); message = "Saved. Release ↑ or ↓ to test."; }
                catch (Exception e) { message = "Could not save. See Latest.log."; MelonLoader.MelonLogger.Warning(e.Message); }
            }
            if (GUI.Button(new Rect(228,144,86,28),"Close")) Open = false;
            GUI.Label(new Rect(24,180,296,25),message);
            GUI.Label(new Rect(24,211,296,25),"Set " + Seconds.ToString(Culture) +
                " s     •     Coast left " + Remaining.ToString("0.00",Culture) + " s");
            if (Event.current.type == EventType.Repaint)
                Editing = GUI.GetNameOfFocusedControl()=="FlotsamModSeconds";
        }
        private static bool Editing;
        internal static bool Typing => Open && Editing;
    }
}
