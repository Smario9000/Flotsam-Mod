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
            var hooks = new HarmonyLib.Harmony("Smario9000.FlotsamMod.Steering");
            var map = game.GetType("WorldMap", true);
            hooks.Patch(AccessTools.DeclaredMethod(map, "Activate"),
                prefix: new HarmonyMethod(typeof(TownSteering), nameof(BeforeMap)));
            hooks.Patch(AccessTools.DeclaredMethod(game.GetType("WorldMapTownheartPhycis2D", true), "OnEnable"),
                postfix: new HarmonyMethod(typeof(TownSteering), nameof(Ready)));
            hooks.Patch(AccessTools.DeclaredMethod(map, "Deactivate"),
                postfix: new HarmonyMethod(typeof(TownSteering), nameof(ReturnToTown)));
            hooks.Patch(
                AccessTools.DeclaredMethod(game.GetType("WorldMapManager", true), "Update"),
                postfix: new HarmonyMethod(typeof(TownSteering), nameof(AfterUpdate)));
        }

        private static object Field(object obj, string name) => AccessTools.Field(obj.GetType(), name).GetValue(obj);
        private static object Get(object obj, string name) =>
            AccessTools.Property(obj as Type ?? obj.GetType(), name).GetValue(obj is Type ? null : obj);
        private static object Call(object obj, string name, params object[] args) =>
            AccessTools.Method(obj as Type ?? obj.GetType(), name, AccessTools.GetTypes(args))
                .Invoke(obj is Type ? null : obj, args);

        // Epic's Teleport passes a 3D transform to a 2D body. A raw XY cast
        // loses world Z. OnEnable then queues MovePosition, which may take a
        // physics tick and count the correction as additional travel.
        private static object pendingMap;
        private static void BeforeMap(object __instance)
        {
            if (!ReferenceEquals(pendingMap, __instance)) return;
            try
            {
                var world = Field(__instance, "_world");
                Call(Get(__instance, "Townheart"), "Teleport", Get(world, "TownheartWorldPosition"),
                    Get(world, "TownheartRotation"));
            }
            catch (Exception e) { warn("Map marker sync failed. " + e.GetBaseException()); }
        }

        private static void Ready(object __instance)
        {
            if (pendingMap == null || !ReferenceEquals(Field(__instance, "_worldMap"), pendingMap)) return;
            try
            {
                var world = Field(pendingMap, "_world");
                var p = (Vector3)Get(world, "TownheartWorldPosition");
                var q = (Quaternion)Get(world, "TownheartRotation");
                var xy = new Vector2(p.x, p.z);
                var body = Field(__instance, "_rigidbody");
                Call(__instance, "StopMouseMovement");
                AccessTools.Property(body.GetType(), "position").SetValue(body, xy);
                AccessTools.Property(body.GetType(), "rotation").SetValue(body, -q.eulerAngles.y);
                AccessTools.Field(__instance.GetType(), "_position").SetValue(__instance, xy);
                AccessTools.Property(__instance.GetType(), "DistanceMoved").SetValue(__instance, 0f);
                pendingMap = null;
            }
            catch (Exception e) { warn("Map physics sync failed. " + e.GetBaseException()); }
        }

        private static void ReturnToTown(object __instance)
        {
            try
            {
                // Deactivate normally commits movement and adjusts the landing
                // position near islands. A turn without travel skips that path.
                if ((float)Field(__instance, "_distanceMoved") != 0f) return;
                var world = Field(__instance, "_world");
                var q = ((Component)Get(__instance, "Townheart")).transform.rotation;
                if (Quaternion.Angle(q, (Quaternion)Get(world, "TownheartRotation")) > .01f)
                    Call(world, "RepositionTownheart", Get(world, "TownheartWorldPosition"), q, 0f);
            }
            catch (Exception e) { warn("Town heading sync failed. " + e.GetBaseException()); }
        }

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

        private static string lastReason;
        private static DateTime nextReport;

        private static void Report(string reason)
        {
            if (reason == lastReason && DateTime.UtcNow < nextReport) return;
            nextReport = DateTime.UtcNow.AddSeconds(15);
            lastReason = reason;
            StartingSupplies.Log?.Invoke("Town steering: " + reason);
        }

        // Epic 1.0.1f10 uses ConstructionRadius for planned mouse destinations.
        // It can contain the whole island while the actual raft is still clear.
        // The keyboard physics instead uses WorldMapConstruction.Polygon.
        // In town view the body sleeps, so sweep those same hulls over the step.
        private static float Cross(Vector2 a, Vector2 b, Vector2 c) =>
            (b.x-a.x)*(c.y-a.y) - (b.y-a.y)*(c.x-a.x);

        private static bool Crosses(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            // Starting exactly on a boundary is OK when pulling away.
            float start = Cross(c,d,a);
            return start != 0 && start*Cross(c,d,b) <= 0 && Cross(a,b,c)*Cross(a,b,d) <= 0;
        }

        private static bool Inside(Vector2[] shape, Vector2 point)
        {
            bool inside = false;
            for (int i=0,j=shape.Length-1; i<shape.Length; j=i++)
            {
                var a=shape[j]; var b=shape[i];
                if ((a.y>point.y) != (b.y>point.y) &&
                    point.x < (b.x-a.x)*(point.y-a.y)/(b.y-a.y)+a.x) inside = !inside;
            }
            return inside;
        }

        // Check both directions. A thin spit of land can catch the middle of
        // a long walkway without ever touching one of its corners.
        private static bool Enters(Vector2[] moving, Vector2[] stationary, float dx, float dz)
        {
            foreach (var p in moving)
            {
                var q = new Vector2(p.x+dx,p.y+dz);
                if (Inside(stationary,p)) continue;
                if (Inside(stationary,q)) return true;
                for (int i=0,j=stationary.Length-1; i<stationary.Length; j=i++)
                    if (Crosses(p,q,stationary[j],stationary[i])) return true;
            }
            return false;
        }

        private static bool Blocked(object world, object heart, Vector2 start, Vector2 target, Quaternion rotation)
        {
            float dx = target.x-start.x, dz = target.y-start.y;
            var direction = rotation * Vector3.forward;
            var hulls = new System.Collections.Generic.List<Vector2[]>();
            float extent = 0;
            foreach (var construction in (IEnumerable)Field(heart,"_constructions"))
            {
                var local = (Vector2[])Get(Get(construction,"Polygon"),"Polygon2D");
                if (local == null || local.Length < 3) continue;
                var hull = new Vector2[local.Length];
                for (int i=0; i<local.Length; ++i)
                {
                    var p = local[i];
                    float x = p.x*direction.z+p.y*direction.x;
                    float z = p.y*direction.z-p.x*direction.x;
                    hull[i] = new Vector2(start.x+x,start.y+z);
                    extent = Math.Max(extent,Math.Max(Math.Abs(x),Math.Abs(z)));
                }
                hulls.Add(hull);
            }
            // The town center also needs clearance if a construction is
            // temporarily absent during setup.
            hulls.Add(new[] { start });
            extent += Math.Max(Math.Abs(dx),Math.Abs(dz));
            foreach (var tile in (IEnumerable)Get(world,"Tiles"))
            foreach (var landmark in (IEnumerable)Get(tile,"Landmarks"))
            {
                if (landmark == null || !(bool)Get(landmark,"Enabled")) continue;
                var polygon = Get(landmark,"TileSpacePolygon");
                if (polygon == null) continue;
                var vertices = (Vector2[])Get(polygon,"Polygon2D");
                if (vertices == null || vertices.Length < 3) continue;
                // TileSpacePolygon is local to the biome, unlike the Townheart.
                var offset = (Vector2)Get(tile,"Offset");
                float minX=float.MaxValue, maxX=float.MinValue, minZ=float.MaxValue, maxZ=float.MinValue;
                foreach (var p in vertices)
                {
                    minX=Math.Min(minX,p.x); maxX=Math.Max(maxX,p.x);
                    minZ=Math.Min(minZ,p.y); maxZ=Math.Max(maxZ,p.y);
                }
                if (minX+offset.x>start.x+extent || maxX+offset.x<start.x-extent ||
                    minZ+offset.y>start.y+extent || maxZ+offset.y<start.y-extent) continue;
                var land = new Vector2[vertices.Length];
                for (int i=0;i<vertices.Length;i++)
                    land[i] = new Vector2(vertices[i].x+offset.x, vertices[i].y+offset.y);
                foreach (var hull in hulls)
                    if (Enters(hull,land,dx,dz) || (hull.Length>2 && Enters(land,hull,-dx,-dz))) return true;
            }
            return false;
        }

        private static void Move(object map, int drive, int turn)
        {
            if (!(map is Behaviour view) || !view || view.isActiveAndEnabled) return;
            if ((bool)Get(loading, "IsLoading") || (bool)Get(manager, "Gamepaused") ||
                Get(ui, "State").ToString() != "Normal" || (bool)Field(map, "_isChangingState"))
            { Report("paused, loading or outside normal town view"); return; }
            if (!(bool)Call(ui, "HasFlagsNotSet", blockedFlags))
            { Report("input captured by a panel"); return; }
            // Deactivate adds the map itself. Leave every other movement lock intact.
            foreach (object blocker in (IEnumerable)Field(map, "_movementBlockers"))
                if (!ReferenceEquals(blocker, map)) { Report("movement locked by " + blocker?.GetType().Name); return; }

            var world = Field(map, "_world");
            var community = Field(map, "_playerCommunity");
            if (world == null || community == null) { Report("world not ready"); return; }
            if (!(bool)Field(map, "_townheartInitialized")) Call(map, "InitializeTownheart");
            var motor = Field(map, "_engine");
            if (motor == null || (bool)Get(engine, "IsCoolingDown"))
            { Report("engine unavailable or cooling down"); return; }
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
                if (!(distance > 0)) { Report($"no travel range (requested {desired:F2}, available {distance:F2})"); return; }
            }
            var end = start + rotation * Vector3.forward * (drive * distance);
            if (!(bool)Call(world, "IsPositionInWorldBounds", end)) { Report("world boundary"); return; }
            var target = new Vector2(end.x, end.z);
            if (distance > 0)
            {
                // IsPositionInWorldBounds checks position.y in this build.
                // Also validate the actual map plane (X,Z) before committing.
                if (!(bool)AccessTools.Method(world.GetType(), "TryReturnTileContainingPosition")
                    .Invoke(world, new object[] { null, target }))
                { Report("outside world tile"); return; }
                if (Blocked(world, heart, new Vector2(start.x,start.z), target, rotation))
                { Report("raft would cross a landmark"); return; }
                Call(world, "UpdateTiles", target);
                Call(community, "StopNonInteractableProjects", end, Call(settings, "ReturnInteractionRadius"));
            }
            // World.RepositionTownheart sends TownheartMoved to the game's
            // listeners. Keep the map marker in sync before the next map open.
            if (!(bool)Call(world, "RepositionTownheart", end, rotation, distance))
            { Report("game rejected the new position"); return; }
            pendingMap = map;
            if (distance > 0) Call(motor, "ConsumeEnergy", distance);
            Call(heart, "Teleport", end, rotation);
            if (distance > 0)
            {
                // The sleeping map normally updates scouting in Update and
                // WorldManager follows its moving marker in LateUpdate.
                Call(AccessTools.Field(manager, "WorldManager").GetValue(null), "OnTownheartMoved", target);
                Call(map, "UpdateGlobalShaderVariables");
                Call(map, "UpdateScouting");
                Report(drive > 0 ? "moving forward" : "moving backward");
            }
        }
    }
}
