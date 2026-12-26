using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace FlotsamMod
{
    internal static class TownSteering
    {
        private static Action<string> warn;
        private static Type ui, manager, loading, settings, engine;
        private static object blockedFlags;
        private static float nextStep;
        private const float Step = 0.1f;
        private static bool failed;

        internal static void Install(Assembly game, Action<string> warning)
        {
            warn = warning;
            ui = game.GetType("UIManager", true);
            manager = game.GetType("GameManager", true);
            loading = game.GetType("LoadingScreen", true);
            settings = game.GetType("GameplaySettings", true);
            engine = game.GetType("Engine", true);
            var flags = AccessTools.Method(ui, "HasFlagsNotSet").GetParameters()[0].ParameterType;
            blockedFlags = Enum.Parse(flags, "BlockCursorContext, BlockCameraInput, BlockDPadInput, RestrictUINavigation");
            // WorldMapManager handles the toggle in both views. The map's own
            // FixedUpdate is asleep while we're looking at the actual town.
            new HarmonyLib.Harmony("Smario9000.FlotsamMod.Steering").Patch(
                AccessTools.DeclaredMethod(game.GetType("WorldMapManager", true), "Update"),
                postfix: new HarmonyMethod(typeof(TownSteering), nameof(AfterUpdate)));
        }

        private static object Field(object obj, string name) => AccessTools.Field(obj.GetType(), name).GetValue(obj);
        private static object Get(object obj, string name) =>
            AccessTools.Property(obj as Type ?? obj.GetType(), name).GetValue(obj is Type ? null : obj);
        private static object Call(object obj, string name, params object[] args) =>
            AccessTools.Method(obj as Type ?? obj.GetType(), name, AccessTools.GetTypes(args))
                .Invoke(obj is Type ? null : obj, args);

        private static void AfterUpdate(object __instance)
        {
            if (failed) return;
            try
            {
                if (!Application.isFocused || Time.timeScale <= 0 || Time.unscaledTime < nextStep) return;
                int drive = Axis(Input.GetKey(KeyCode.UpArrow), Input.GetKey(KeyCode.DownArrow));
                int turn = Axis(Input.GetKey(KeyCode.RightArrow), Input.GetKey(KeyCode.LeftArrow));
                if (drive == 0 && turn == 0) return;
                nextStep = Time.unscaledTime + Step;
                Move(Field(__instance, "WorldMap"), drive, turn);
            }
            catch (Exception e)
            {
                failed = true;
                warn("Town steering disabled for this session. " + e.GetBaseException());
            }
        }

        private static int Axis(bool positive, bool negative) => (positive ? 1 : 0) - (negative ? 1 : 0);

        private static void Move(object map, int drive, int turn)
        {
            if (!(map is Behaviour view) || !view || view.isActiveAndEnabled ||
                (bool)Get(loading, "IsLoading") || (bool)Get(manager, "Gamepaused") ||
                Get(ui, "State").ToString() != "Normal" || !(bool)Call(ui, "HasFlagsNotSet", blockedFlags) ||
                (bool)Field(map, "_isChangingState")) return;
            // Deactivate adds the map itself. Leave every other movement lock intact.
            foreach (object blocker in (IEnumerable)Field(map, "_movementBlockers"))
                if (!ReferenceEquals(blocker, map)) return;

            var world = Field(map, "_world");
            var community = Field(map, "_playerCommunity");
            if (world == null || community == null) return;
            if (!(bool)Field(map, "_townheartInitialized")) Call(map, "InitializeTownheart");
            var motor = Field(map, "_engine");
            if (motor == null || (bool)Get(engine, "IsCoolingDown")) return;
            var heart = Get(map, "Townheart");
            var start = (Vector3)Get(world, "TownheartWorldPosition");
            var rotation = (Quaternion)Get(world, "TownheartRotation");
            rotation = Quaternion.AngleAxis(turn * Step * (float)Get(map, "RotationSpeed"), Vector3.up) * rotation;
            float distance = 0;
            if (drive != 0)
            {
                float desired = Math.Min(4f, Step * (float)Get(map, "MovementSpeed"));
                distance = Math.Min((float)Call(motor, "ReturnEnergyRange"),
                    (float)Call(motor, "ReturnMoveableDistance", desired));
                if (!(distance > 0)) return;
            }
            var end = start + rotation * Vector3.forward * (drive * distance);
            if (!(bool)Call(world, "IsPositionInWorldBounds", end)) return;
            var target = new Vector2(end.x, end.z);
            if (distance > 0)
            {
                // Small steps and a swept segment check while the map's 2D
                // colliders are inactive. Use map mode for close manoeuvres.
                var from = new Vector2(start.x, start.z);
                foreach (var obstacle in (IEnumerable)Get(map, "Obstacles"))
                    if ((bool)AccessTools.Method(obstacle.GetType(), "IsIntersecting")
                        .Invoke(obstacle, new object[] { from, target, null })) return;
                float radius = (float)Call(settings, "ReturnConstructionRadius");
                if ((bool)Call(map, "HasLandmarkInSquareRadius", target, radius * radius)) return;
                Call(world, "UpdateTiles", target);
                Call(community, "StopNonInteractableProjects", end, Call(settings, "ReturnInteractionRadius"));
            }
            // World.RepositionTownheart sends TownheartMoved to the game's
            // listeners. Keep the map marker in sync before the next map open.
            if (!(bool)Call(world, "RepositionTownheart", end, rotation, distance)) return;
            if (distance > 0) Call(motor, "ConsumeEnergy", distance);
            Call(heart, "Teleport", end, rotation);
            if (distance > 0)
            {
                // The sleeping map normally updates scouting in Update and
                // WorldManager follows its moving marker in LateUpdate.
                Call(AccessTools.Field(manager, "WorldManager").GetValue(null), "OnTownheartMoved", target);
                Call(map, "UpdateGlobalShaderVariables");
                Call(map, "UpdateScouting");
            }
        }
    }
}
