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
}
