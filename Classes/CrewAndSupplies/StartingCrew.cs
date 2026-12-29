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
    internal static class StartingCrew
    {
        private static FieldInfo manager;
        private static MethodInfo create, spawn;

        internal static void Install(Assembly game)
        {
            var descriptor = game.GetType("AgentDescriptor", true);
            manager = game.GetType("GameManager", true).GetField("AgentManager");
            create = descriptor.GetMethod("CreateInstance", Type.EmptyTypes);
            spawn = manager?.FieldType.GetMethod("SpawnStartingAgent", new[] { descriptor });
            if (create == null || spawn == null) throw new MissingMethodException("Starting crew API changed");

            var harmony = new HarmonyLib.Harmony("Smario9000.FlotsamMod.StartingCrew");
            try
            {
                harmony.Patch(AccessTools.DeclaredMethod(game.GetType("CharacterSelector", true), "Initialize"),
                    postfix: new HarmonyMethod(typeof(CrewBrowser), nameof(CrewBrowser.Open)));
                harmony.Patch(AccessTools.DeclaredMethod(game.GetType("NewGamePanel", true), "StartGame"),
                    prefix: new HarmonyMethod(typeof(CrewBrowser), nameof(CrewBrowser.Confirm)),
                    transpiler: new HarmonyMethod(typeof(StartingCrew), nameof(Normal)));
                harmony.Patch(AccessTools.DeclaredMethod(game.GetType("PajamaLlama.Flotsam.Narrative.TutorialScenario", true),
                    "SpawnStartingDrifters"), postfix: new HarmonyMethod(typeof(StartingCrew), nameof(FeedTutorial)),
                    transpiler: new HarmonyMethod(typeof(StartingCrew), nameof(Tutorial)));
            }
            catch { harmony.UnpatchSelf(); throw; }
        }

        // Epic 1.0.1f10 CharacterSelector.Initialize throws if Inhabitants
        // differs from the prefab's preview count. Keep three live cards.
        // Remember the actual array length, then fill the remaining places after
        // the preview loop, before projects and NewGamePanelClosed listeners run.
        internal static IEnumerable<CodeInstruction> Normal(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
        {
            var selected = generator.DeclareLocal(typeof(int));
            bool counted = false, spawned = false, filled = false;
            foreach (var op in instructions)
            {
                yield return op;
                if (!(op.operand is MethodInfo method)) continue;
                if (method.DeclaringType.Name == "CharacterSelector" && method.Name == "get_AgentPreviews"
                    && method.ReturnType.IsArray)
                {
                    yield return new CodeInstruction(OpCodes.Dup);
                    yield return new CodeInstruction(OpCodes.Ldlen);
                    yield return new CodeInstruction(OpCodes.Conv_I4);
                    yield return new CodeInstruction(OpCodes.Stloc, selected);
                    counted = true;
                }
                if (counted && method == spawn) spawned = true;
                if (spawned && !filled && method.DeclaringType.Name == "Community" && method.Name == "get_PlayerCommunity")
                {
                    yield return new CodeInstruction(OpCodes.Ldloc, selected);
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(StartingCrew), nameof(Fill)));
                    filled = true;
                }
            }
            if (!filled) throw new InvalidOperationException("New game spawn loop changed");
        }

        private static void Fill(int selected)
        {
            object agents = manager.GetValue(null);
            var roster = CrewBrowser.TakeRoster();
            for (int i = selected; i < Settings.StartingCharacters; i++)
                spawn.Invoke(agents, new[] { roster!=null && i<roster.Length ? roster[i] : create.Invoke(null,null) });
            StartingSupplies.Grant(manager.DeclaringType.Assembly);
        }

        private static void FeedTutorial() => StartingSupplies.Grant(manager.DeclaringType.Assembly);

        // TutorialScenario already spawns its scripted profiles first and fills
        // remaining slots randomly. Change this one read, never the shared asset.
        internal static IEnumerable<CodeInstruction> Tutorial(IEnumerable<CodeInstruction> instructions)
        {
            int reads = 0;
            foreach (var op in instructions)
            {
                yield return op;
                if (op.opcode != OpCodes.Ldfld || !(op.operand is FieldInfo field)
                    || field.DeclaringType.Name != "StartingScenarioProperties" || field.Name != "Inhabitants") continue;
                reads++;
                yield return new CodeInstruction(OpCodes.Pop);
                yield return new CodeInstruction(OpCodes.Call, AccessTools.PropertyGetter(typeof(Settings),nameof(Settings.StartingCharacters)));
            }
            if (reads != 1) throw new InvalidOperationException("Tutorial starting count changed");
        }
    }
}
