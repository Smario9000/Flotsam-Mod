using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace FlotsamMod
{
    // Epic 1.0.1f10 CharacterPreview.Initialize allocates a 1024² portrait
    // texture and a camera. Three cameras are plenty, even for a hundred hats.
    internal static class CrewBrowser
    {
        private static Behaviour selector;
        private static Array cards;
        private static object[] roster, biases, confirmed;
        private static int[] choices;
        private static int first;
        private static PropertyInfo descriptor, value, expanded, camera;
        private static FieldInfo bias, dropdown, offset;
        private static MethodInfo setChoice, mesh, info, navigate;
        private static bool broken;

        internal static void Open(Behaviour __instance)
        {
            selector = null;
            confirmed = roster = null;
            broken = false;
            first = 0;
            try
            {
                cards = (Array)AccessTools.Property(__instance.GetType(), "AgentPreviews").GetValue(__instance);
                if (cards.Length != 3 || Settings.StartingCharacters <= 3) return;
                var type = cards.GetType().GetElementType();
                descriptor = AccessTools.Property(type, "AgentDescriptor");
                camera = AccessTools.Property(type, "Camera");
                bias = AccessTools.Field(type, "_attributeBias");
                offset = AccessTools.Field(type, "_cameraOffset");
                dropdown = AccessTools.Field(type, "_preferenceDropdown");
                var tmp = dropdown.GetValue(cards.GetValue(0)).GetType();
                value = AccessTools.Property(tmp, "value");
                expanded = AccessTools.Property(tmp, "IsExpanded");
                setChoice = AccessTools.Method(tmp, "SetValueWithoutNotify", new[] { typeof(int) });
                mesh = AccessTools.Method(type, "GenerateCharacterMesh");
                info = AccessTools.Method(type, "SetInfo");
                navigate = AccessTools.Method(type, "InitializeHorizontalNavigation");
                if (setChoice == null || mesh == null || info == null || navigate == null ||
                    camera == null || offset == null || descriptor.GetSetMethod(true) == null)
                    throw new MissingMemberException("Crew preview API changed");
                var make = descriptor.PropertyType.GetMethod("CreateInstance", Type.EmptyTypes);
                int count = Settings.StartingCharacters;
                roster = new object[count];
                biases = new object[count];
                choices = new int[count];
                Capture();
                for (int i = 3; i < count; ++i)
                {
                    roster[i] = make.Invoke(null, null);
                    biases[i] = biases[0];
                    choices[i] = choices[0];
                }
                selector = __instance;
                StartingSupplies.Log?.Invoke("Crew browser ready for " + count + " drifters.");
            }
            catch (Exception e)
            {
                roster = null;
                MelonLoader.MelonLogger.Warning("Using three previews and automatic extras. " + e.GetBaseException());
            }
        }

        private static void Capture()
        {
            for (int i = 0; i < 3; ++i)
            {
                var card = cards.GetValue(i);
                roster[first + i] = descriptor.GetValue(card);
                biases[first + i] = bias.GetValue(card);
                choices[first + i] = (int)value.GetValue(dropdown.GetValue(card));
            }
        }

        // TMP option indexes can differ from the game's enum. Preserve both.
        // Repaint with the same methods as Reroll, without rolling again.
        private static void Show(int index)
        {
            int next = Math.Max(0, Math.Min(index, roster.Length - 3));
            if (next == first) return;
            Capture();
            first = next;
            for (int i = 0; i < 3; ++i)
            {
                var card = cards.GetValue(i);
                int slot = first + i;
                descriptor.SetValue(card, roster[slot]);
                bias.SetValue(card, biases[slot]);
                setChoice.Invoke(dropdown.GetValue(card), new object[] { choices[slot] });
                var parent = ((Component)camera.GetValue(card)).transform;
                mesh.Invoke(card, new[] { roster[slot], parent, offset.GetValue(card) });
                info.Invoke(card, null);
            }
            for (int i = 0; i < 3; ++i)
                navigate.Invoke(cards.GetValue(i), new[] { i == 0 ? null : cards.GetValue(i-1),
                    i == 2 ? null : cards.GetValue(i+1) });
        }

        // Unity IMGUI reports wheel-down as a positive delta. Keep an open
        // skill list in control of its own scrolling.
        internal static int Wheel(int index, float delta) =>
            index + (delta > 0 ? 1 : delta < 0 ? -1 : 0);

        internal static void Draw()
        {
            if (!selector || !selector.isActiveAndEnabled || broken) return;
            try
            {
                foreach (var card in cards)
                    if (expanded != null && (bool)expanded.GetValue(dropdown.GetValue(card))) return;
                float s = Mathf.Clamp(Mathf.Min(Screen.width / 1920f, Screen.height / 1080f), .5f, 3f);
                float left = Screen.width * .15f;
                float width = Screen.width * .7f;
                GUI.Box(new Rect(left, 6*s, width, 50*s), "");
                var label = new GUIStyle(GUI.skin.label) { fontSize = (int)(20*s), alignment = TextAnchor.MiddleCenter };
                GUI.Label(new Rect(left, 6*s, 184*s, 50*s), $"Crew {first+1}–{first+3} / {roster.Length}", label);
                var area = new Rect(left + 186*s, 18*s, width - 202*s, 26*s);
                int next = Mathf.RoundToInt(GUI.HorizontalScrollbar(area, first, 3, 0, roster.Length));
                var e = Event.current;
                if (e.type == EventType.ScrollWheel && e.delta.y != 0)
                {
                    next = Wheel(first, e.delta.y);
                    e.Use();
                }
                Show(next);
            }
            catch (Exception e)
            {
                broken = true;
                MelonLoader.MelonLogger.Warning("Crew scrolling stopped. " + e.GetBaseException());
            }
        }

        // StartGame disables the panel before reading its three descriptors.
        // Restore slots 1–3 before that loop, even when the player ends on 6–8.
        internal static void Confirm(object ____characterSelector)
        {
            confirmed = null;
            if (roster == null || !ReferenceEquals(selector, ____characterSelector)) return;
            if (!broken) Capture();
            for (int i = 0; i < 3; ++i) descriptor.SetValue(cards.GetValue(i), roster[i]);
            confirmed = roster;
            selector = null;
            cards = roster = biases = null;
            choices = null;
        }

        internal static object[] TakeRoster()
        {
            var result = confirmed;
            confirmed = null;
            return result;
        }
    }
}
