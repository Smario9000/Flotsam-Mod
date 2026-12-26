using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using MelonLoader;
using MelonLoader.InternalUtils;
using MelonLoader.Utils;

[assembly: MelonInfo(typeof(FlotsamMod.Main), "Flotsam Mod", "0.0.1",
    "Smario9000", "https://github.com/Smario9000/Flotsam-Mod/releases")]
[assembly: MelonGame("Pajama Llama Games", "Flotsam")]

namespace FlotsamMod
{
    public sealed class Main : MelonMod
    {
        public override void OnInitializeMelon()
        {
            LoggerInstance.Msg("Mod " + typeof(Main).Assembly.GetName().Version +
                " | Flotsam " + UnityInformationHandler.GameVersion);
            try
            {
                string data = MelonEnvironment.UserDataDirectory;
                bool female = Settings.Read(data);
                var game = Assembly.Load("Assembly-CSharp");
                // Install before the profile enumerates saves. A partial redirect
                // could make a community visible in one place and save it elsewhere.
                Saves.Install(game, data);
                LoggerInstance.Msg("Save folder = " + Saves.Root);
                if (female) Drifters.Install(game);
                LoggerInstance.Msg("FemaleOnly = " + female);
            }
            catch (Exception error)
            {
                LoggerInstance.Error("Setup incomplete. Check the save folder before playing. " + error);
            }
        }
    }

    internal static class Settings
    {
        internal static bool Read(string data)
        {
            Directory.CreateDirectory(data);
            string file = Path.Combine(data, "FlotsamMod.cfg");
            if (!File.Exists(file))
                File.WriteAllText(file, "# Change to false for normal drifter generation. Restart after editing.\nFemaleOnly = true\n");
            foreach (string raw in File.ReadLines(file))
            {
                var pair = raw.Split('#')[0].Split('=');
                if (pair.Length == 2 && pair[0].Trim().Equals("FemaleOnly", StringComparison.OrdinalIgnoreCase)
                    && bool.TryParse(pair[1].Trim(), out bool enabled)) return enabled;
            }
            // Never send the player back to vanilla saves over a config typo.
            MelonLogger.Warning("Missing or invalid FemaleOnly. Using false until corrected.");
            return false;
        }
    }

    internal static class Saves
    {
        internal static string Root;
        private static FieldInfo player, legacy;

        internal static void Install(Assembly game, string data)
        {
            Root = Path.GetFullPath(Path.Combine(data, "FlotsamMod", "Saves")) + Path.DirectorySeparatorChar;
            Directory.CreateDirectory(Root);
            // A directory can exist but be read-only under Program Files.
            using (var probe = new FileStream(Path.Combine(Root, Guid.NewGuid() + ".tmp"),
                FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose))
                probe.WriteByte(0);

            player = game.GetType("PajamaLlama.Persistence.SaveInfo", true).GetField("PLAYER_SAVES_DIRECTORY");
            legacy = game.GetType("SaveFileMigration", true).GetField("OLD_AUTOSAVES_DIRECTORY");
            if (player == null || legacy == null) throw new MissingFieldException("Save directories changed");
            // Epic 1.0.1f10. PlayerRun concatenates the community name directly,
            // hence the trailing separator. EpicUser delegates listing to DefaultUser.
            // Keep migration's old autosave search AND cleanup away from vanilla.
            var harmony = new HarmonyLib.Harmony("Smario9000.FlotsamMod.Saves");
            try
            {
                foreach (string target in new[] {
                    "M4.Session.PlatformEpic:get_SavesDirectory",
                    "M4.Session.PlatformDefault:get_SavesDirectory",
                    "M4.Session.DefaultUser:DefaultLoadPlayerRuns",
                    "LoadWindow:OpenSaveFolder", "SaveMigrationPanel:ShowSaveExplorer",
                    "SaveMetaInfo:TryReturnDirectory", "SaveFileMigration:Initialize",
                    "SaveFileMigration:MigrateFiles" })
                {
                    var parts = target.Split(':');
                    var type = game.GetType(parts[0], true);
                    var method = parts[1] == "MigrateFiles"
                        ? AccessTools.DeclaredMethod(type, parts[1], Type.EmptyTypes)
                        : AccessTools.DeclaredMethod(type, parts[1]);
                    harmony.Patch(method, transpiler: new HarmonyMethod(typeof(Saves), nameof(Paths)));
                }
            }
            catch { harmony.UnpatchSelf(); throw; }
        }

        // Replace just the two save constants. Unity settings and screenshots
        // still use their own paths. Never write to readonly fields via reflection.
        internal static IEnumerable<CodeInstruction> Paths(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            int count = 0;
            foreach (var op in instructions)
            {
                if (op.opcode == OpCodes.Ldsfld && (op.operand as FieldInfo == player || op.operand as FieldInfo == legacy))
                {
                    op.opcode = OpCodes.Ldstr;
                    op.operand = op.operand as FieldInfo == player ? Root : Root + "Autosaves/";
                    count++;
                }
                yield return op;
            }
            int expected = original.Name == "Initialize" || original.Name == "OpenSaveFolder" ? 2 : 1;
            if (count != expected) throw new InvalidOperationException("Unexpected save path references in " + original);
        }
    }

    internal static class Drifters
    {
        private static MethodInfo setGender, setLook;
        private static PropertyInfo gender, past;
        private static FieldInfo forced, backgroundGender, oldGender;
        private static object female;

        internal static void Install(Assembly game)
        {
            var descriptor = game.GetType("AgentDescriptor", true);
            var background = game.GetType("DrifterAttributesEffect", true);
            gender = descriptor.GetProperty("Gender");
            past = descriptor.GetProperty("PastBackground");
            female = Enum.Parse(gender.PropertyType, "Female");
            if (Convert.ToInt32(female) != 0 || Enum.GetUnderlyingType(gender.PropertyType) != typeof(int))
                throw new InvalidOperationException("Unexpected Agent.EGender layout");
            forced = background.GetField("ForceGender");
            backgroundGender = background.GetField("Gender");
            oldGender = game.GetType("AgentPersistentData", true).GetField("Gender");
            if (forced == null || backgroundGender == null || oldGender == null || past == null)
                throw new MissingMemberException("Drifter metadata changed");
            setGender = AccessTools.DeclaredMethod(descriptor, "SetGender");
            setLook = AccessTools.DeclaredMethod(descriptor, "SetLookProperties");
            var harmony = new HarmonyLib.Harmony("Smario9000.FlotsamMod.Drifters");
            try
            {
                harmony.Patch(setGender, transpiler: new HarmonyMethod(typeof(Drifters), nameof(ChooseFemale)));
                harmony.Patch(AccessTools.DeclaredMethod(descriptor, "SetPastBackground",
                    new[] { background, gender.PropertyType }), postfix: new HarmonyMethod(typeof(Drifters), nameof(Background)));
                harmony.Patch(AccessTools.DeclaredMethod(game.GetType("AgentDescriptor+PersistentData", true), "Restore"),
                    postfix: new HarmonyMethod(typeof(Drifters), nameof(Restored)));
                harmony.Patch(AccessTools.DeclaredMethod(descriptor, "Restore"),
                    postfix: new HarmonyMethod(typeof(Drifters), nameof(OlderSave)));
            }
            catch { harmony.UnpatchSelf(); throw; }
        }

        // AgentDescriptor.SetPastBackground applies story overrides AFTER the
        // initial roll. SetGender is the last stop before voice and name selection.
        // Change its enum argument, leaving the game's own randomization intact.
        internal static IEnumerable<CodeInstruction> ChooseFemale(IEnumerable<CodeInstruction> instructions)
        {
            yield return new CodeInstruction(OpCodes.Ldc_I4_0);
            yield return new CodeInstruction(OpCodes.Starg_S, (byte)1);
            foreach (var op in instructions) yield return op;
        }

        private static void Background(object __instance)
        {
            var effect = past.GetValue(__instance);
            if (effect != null && (bool)forced.GetValue(effect) && !female.Equals(backgroundGender.GetValue(effect)))
                FreshLook(__instance);
        }

        // PersistentData.Restore assigns stored assets directly. Don't reroll an
        // already female drifter every time the crew comes back aboard.
        private static void Restored(object __result)
        {
            if (__result == null || female.Equals(gender.GetValue(__result))) return;
            setGender.Invoke(__result, new[] { female });
            FreshLook(__result);
        }

        // The older loader uses Initialize (already patched), then overwrites
        // the look. SetVoicePack indexes the female pool using the new gender.
        private static void OlderSave(object __0, object __result)
        {
            if (__result != null && !female.Equals(oldGender.GetValue(__0))) FreshLook(__result);
        }

        private static void FreshLook(object descriptor)
        {
            // Passing null asks Flotsam to select matching properties AND indices.
            setLook.Invoke(descriptor, new object[] { null });
        }
    }
}
