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
        private static int SelectGender(int original) => Settings.FemaleOnly ? 0 : original;

        internal static IEnumerable<CodeInstruction> ChooseFemale(IEnumerable<CodeInstruction> instructions)
        {
            yield return new CodeInstruction(OpCodes.Ldarg_1);
            yield return new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(Drifters),nameof(SelectGender)));
            yield return new CodeInstruction(OpCodes.Starg_S, (byte)1);
            foreach (var op in instructions) yield return op;
        }

        private static void Background(object __instance)
        {
            if (!Settings.FemaleOnly) return;
            var effect = past.GetValue(__instance);
            if (effect != null && (bool)forced.GetValue(effect) && !female.Equals(backgroundGender.GetValue(effect)))
                FreshLook(__instance);
        }

        // PersistentData.Restore assigns stored assets directly. Don't reroll an
        // already female drifter every time the crew comes back aboard.
        private static void Restored(object __result)
        {
            if (!Settings.FemaleOnly || __result == null || female.Equals(gender.GetValue(__result))) return;
            setGender.Invoke(__result, new[] { female });
            FreshLook(__result);
        }

        // The older loader uses Initialize (already patched), then overwrites
        // the look. SetVoicePack indexes the female pool using the new gender.
        private static void OlderSave(object __0, object __result)
        {
            if (Settings.FemaleOnly && __result != null && !female.Equals(oldGender.GetValue(__0))) FreshLook(__result);
        }

        private static void FreshLook(object descriptor)
        {
            // Passing null asks Flotsam to select matching properties AND indices.
            setLook.Invoke(descriptor, new object[] { null });
        }
    }
}
