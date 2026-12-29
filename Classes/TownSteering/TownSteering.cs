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
        private static readonly Helm helm = new Helm();
        private static object owner;
        private static float elapsed;
        private static float maxSpeed = float.PositiveInfinity;
        private static void Stop()
        {
            elapsed = 0;
            helm.Stop();
            TownEffects.Stop();
        }
        private static bool failed;

        // Install independently so disabling arrow steering leaves F7 available.
        internal static void InstallSupplies(Assembly game)
        {
            var hooks = new HarmonyLib.Harmony("Smario9000.FlotsamMod.Supplies");
            hooks.Patch(AccessTools.DeclaredMethod(game.GetType("WorldMapManager",true),"Update"),
                postfix: new HarmonyMethod(typeof(TownSteering),nameof(SuppliesKey)));
        }

        private static void SuppliesKey(object __instance)
        {
            if (DebugMenu.BlockPlain || !Input.GetKeyDown(KeyCode.F7) || !Application.isFocused || CoastPanel.Typing) return;
            try
            {
                var game = __instance.GetType().Assembly;
                var map = Field(__instance,"WorldMap");
                if (!(map is Behaviour view) || !view || view.isActiveAndEnabled ||
                    (bool)Field(map,"_isChangingState") || Field(map,"_playerCommunity") == null ||
                    (bool)Get(game.GetType("LoadingScreen"),"IsLoading") ||
                    Get(game.GetType("UIManager"),"State").ToString() != "Normal") return;
                StartingSupplies.Refill(game);
            }
            catch (Exception e) { MelonLoader.MelonLogger.Warning("F7 supplies unavailable. " + e.GetBaseException().Message); }
        }

        internal static void Install(Assembly game, Action<string> warning)
        {
            warn = warning;
            ui = game.GetType("UIManager", true);
            manager = game.GetType("GameManager", true);
            loading = game.GetType("LoadingScreen", true);
            settings = game.GetType("GameplaySettings", true);
            engine = game.GetType("Engine", true);
            var physicsAPI = Type.GetType("UnityEngine.Physics2D, UnityEngine.Physics2DModule");
            if (physicsAPI?.GetProperty("maxTranslationSpeed")?.GetValue(null) is float limit && limit > 0)
                maxSpeed = limit;
            var flags = AccessTools.Method(ui, "HasFlagsNotSet").GetParameters()[0].ParameterType;
            blockedFlags = Enum.Parse(flags, "BlockCursorContext, BlockCameraInput, BlockDPadInput, RestrictUINavigation");
            // WorldMapManager handles the toggle in both views. The map's own
            // FixedUpdate is asleep while we're looking at the actual town.
            var hooks = new HarmonyLib.Harmony("Smario9000.FlotsamMod.Steering");
            InstallWaterHooks(game, hooks);
            var terrain = game.GetType("TerrainManager");
            if (terrain != null)
                try
                {
                    spawnPoint = AccessTools.Method(terrain,"GetTileSpawnPosition");
                    regionAt = AccessTools.Method(terrain,"GetRegionFromTileSpawnPositon");
                    var cell = AccessTools.Field(terrain,"_tiles").FieldType.GetElementType();
                    tileObject = AccessTools.Field(cell,"Tile");
                    tileRegion = AccessTools.Field(cell,"RegionType");
                    if (spawnPoint == null || regionAt == null || tileObject == null || tileRegion == null)
                        throw new MissingMemberException("Terrain grid changed");
                    hooks.Patch(AccessTools.DeclaredMethod(terrain,"InitializeTileAtPosition"),
                        prefix: new HarmonyMethod(typeof(TownSteering),nameof(RefreshTile)));
                }
                catch (Exception e) { warn("Terrain stabilization unavailable. " + e.Message); }
            try
            {
                hooks.Patch(AccessTools.DeclaredMethod(game.GetType("Marker",true),"OnTownheartMoved"),
                    prefix: new HarmonyMethod(typeof(TownSteering),nameof(BeforeBuoy)),
                    postfix: new HarmonyMethod(typeof(TownSteering),nameof(AfterBuoy)));
            }
            catch (Exception e) { warn("Marker hook unavailable. " + e.Message); }
            var map = game.GetType("WorldMap", true);
            hooks.Patch(AccessTools.DeclaredMethod(game.GetType("WorldMapManager", true), "OnDestroy"),
                prefix: new HarmonyMethod(typeof(TownSteering), nameof(ClearSession)));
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

        private static MethodInfo spawnPoint, regionAt;
        private static FieldInfo tileObject, tileRegion;
        private static bool sampleRegions, terrainFailed;
        private static DateTime nextRegions;

        // Epic TerrainManager.OnTownheartMoved already updates its coordinate frame.
        // Its inner loop pools and reselects even unchanged seabed prefabs. Keep
        // that frame current, but sample biome changes at most five times a second.
        private static bool RefreshTile(object __instance, int __0, int __1, Array ____tiles)
        {
            if (!movingTown || terrainFailed) return true;
            if (!sampleRegions) return false;
            try
            {
                object cell = ____tiles.GetValue(__0,__1);
                if (!(tileObject.GetValue(cell) is GameObject obj) || !obj) return true;
                var point = spawnPoint.Invoke(__instance,new object[]{__0,__1});
                return !Equals(tileRegion.GetValue(cell),regionAt.Invoke(__instance,new[]{point}));
            }
            catch (Exception e)
            {
                terrainFailed = true;
                warn("Using native terrain updates. " + e.Message);
                return true;
            }
        }

        // Marker.OnTownheartMoved moves a Transform and refreshes its salvage list.
        // A child PhysicsController may still hold the pre-move rigidbody pose.
        // Move it by the same horizontal displacement and yaw, retaining its
        // physics height and tilt. Let the original method do all job updates.
        private struct BuoyPose
        {
            internal Rigidbody body;
            internal Vector3 root, point;
            internal Quaternion facing, rotation;
        }
        private static bool skipBuoys;
        private static void BeforeBuoy(Component __instance, out BuoyPose __state)
        {
            __state = default;
            if (!movingTown || skipBuoys || !__instance) return;
            try
            {
                var body = __instance.GetComponentInChildren<Rigidbody>();
                if (!body) return;
                var root = __instance.transform;
                __state = new BuoyPose { body = body, root = root.position, point = body.position,
                    facing = root.rotation, rotation = body.rotation };
            }
            catch (Exception e) { skipBuoys = true; warn("Marker physics unavailable. " + e.Message); }
        }
        private static void AfterBuoy(Component __instance, BuoyPose __state)
        {
            if (!movingTown || skipBuoys || !__state.body || !__instance) return;
            try
            {
                var root = __instance.transform;
                var delta = root.rotation * Quaternion.Inverse(__state.facing);
                var p = root.position + delta * (__state.point - __state.root);
                p.y = __state.point.y;
                __state.body.position = p;
                __state.body.rotation = delta * __state.rotation;
                // Physics remains in charge over the entire raft footprint,
                // including docks. Away from it, remove lateral drift and tilt
                // impulses while leaving vertical wave motion alone.
                if (!OverHull(p.x,p.z)) Steady(__state.body);
                else if (!OverHull(__state.point.x,__state.point.z)) Rock(__state.body);
            }
            catch (Exception e) { skipBuoys = true; warn("Marker sync unavailable. " + e.Message); }
        }

        private static readonly PropertyInfo linear = typeof(Rigidbody).GetProperty("linearVelocity")
            ?? typeof(Rigidbody).GetProperty("velocity");

        private static void Rock(Rigidbody body)
        {
            if (!body.isKinematic)
                body.AddTorque(new Vector3(.45f,0,0),ForceMode.VelocityChange);
        }

        private static void Steady(Rigidbody body)
        {
            if (body.isKinematic) return;
            // Unity 6 renamed velocity to linearVelocity.
            var velocity = (Vector3)linear.GetValue(body);
            velocity.x = velocity.z = 0;
            linear.SetValue(body,velocity);
            body.angularVelocity = Vector3.zero;
        }

        internal static bool OverHull(float x, float z)
        {
            var point = new Vector2(x,z);
            foreach (var shape in hulls) if (Inside(shape,point)) return true;
            return false;
        }

        [ThreadStatic] private static bool movingTown;
        private static Type physicalItem;

        // Epic 1.0.1f10: FlotsamSpawner.ApplyPositionAndRotation supplies the
        // original spawn height. That's fine once after map travel, but during
        // continuous steering it fights OnWaterHeightCalculationCallback.
        // Patch the incoming argument before both transform and _position are
        // written. Never change the spawner, map coordinates or collection state.
        private static void InstallWaterHooks(Assembly game, HarmonyLib.Harmony hooks)
        {
            physicalItem = game.GetType("PhysicsFlotsam");
            foreach (string name in new[] { "NoCollisionBuoyantFlotsam", "NonInteractableFlotsam", "Flotsam" })
            {
                try
                {
                    var type = game.GetType(name, true);
                    var method = AccessTools.DeclaredMethod(type, "UpdatePositionAndRotation",
                        new[] { typeof(Vector3), typeof(Quaternion) });
                    hooks.Patch(method, prefix: new HarmonyMethod(typeof(TownSteering),
                        name == "Flotsam" ? nameof(KeepPhysicsHeight) : nameof(KeepWaveHeight)));
                }
                catch (Exception e) { warn("Wave correction unavailable for " + name + ". " + e.GetBaseException()); }
            }
        }

        private static void KeepWaveHeight(ref Vector3 __0, bool ____buoyant, Vector3 ____position)
        {
            if (movingTown && ____buoyant) __0.y = ____position.y;
        }

        // PhysicsFlotsam inherits Flotsam's setter, but uses a physics
        // controller instead of the queued wave sample. Skip other subclasses.
        private static void KeepPhysicsHeight(Component __instance, ref Vector3 __0)
        {
            if (movingTown && physicalItem != null && physicalItem.IsInstanceOfType(__instance)
                && __instance.gameObject.activeInHierarchy)
                __0.y = __instance.transform.position.y;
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
        private static void ClearSession() { Stop(); TownEffects.Clear(); owner = pendingMap = null; }
        private static void BeforeMap(object __instance)
        {
            Stop();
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
                // Do not inherit velocity left on the sleeping map body.
                AccessTools.Property(body.GetType(), "linearVelocity")?.SetValue(body, new Vector2(0,0));
                AccessTools.Property(body.GetType(), "angularVelocity")?.SetValue(body, 0f);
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
                if (!Settings.TownViewArrowKeys || DebugMenu.Open || CoastPanel.Typing || !Application.isFocused || Time.timeScale <= 0) { Stop(); return; }
                int drive = Axis(Input.GetKey(KeyCode.UpArrow), Input.GetKey(KeyCode.DownArrow));
                int turn = Axis(Input.GetKey(KeyCode.RightArrow), Input.GetKey(KeyCode.LeftArrow));
                if (drive == 0 && turn == 0 && !helm.Moving) { Stop(); return; }
                var map = Field(__instance, "WorldMap");
                if (!ReferenceEquals(map, owner)) { Stop(); owner = map; }
                // A world commit also updates obstacles and spawners. Bound
                // the cost on high refresh displays and discard loading hitches.
                elapsed += Time.unscaledDeltaTime;
                if (elapsed < 1f/60 - .0001f) return;
                float dt = Math.Min(.05f, elapsed);
                elapsed = 0;
                if (!Move(map, drive, turn, dt)) Stop();
            }
            catch (Exception e)
            {
                Stop();
                failed = true;
                warn("Town steering disabled for this session. " + e.GetBaseException());
            }
        }

        private static int Axis(bool positive, bool negative) => (positive ? 1 : 0) - (negative ? 1 : 0);

        private static string lastReason;
        private static DateTime nextReport, nextPhysics;

        private static void Report(string reason)
        {
            if (reason == lastReason && DateTime.UtcNow < nextReport) return;
            nextReport = DateTime.UtcNow.AddSeconds(15);
            lastReason = reason;
            ConsoleInfo.Info("TownSteering","Town steering: " + reason);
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
        // Express each island in raft-local space twice. That also catches
        // a walkway swinging into shore during a turn without forward input.
        private static bool Enters(Vector2 p, Vector2 q, Vector2[] shape)
        {
            if (Inside(shape,p)) return false;
            if (Inside(shape,q)) return true;
            for (int i=0,j=shape.Length-1; i<shape.Length; j=i++)
                if (Crosses(p,q,shape[j],shape[i])) return true;
            return false;
        }

        private static Vector2 Local(float x,float z,Vector3 forward) =>
            new Vector2(x*forward.z-z*forward.x,x*forward.x+z*forward.z);

        internal static readonly System.Collections.Generic.List<Vector2[]> hulls =
            new System.Collections.Generic.List<Vector2[]>();
        private static bool Blocked(object world, object heart, Vector2 start, Vector2 target,
            Vector3 before, Vector3 after)
        {
            hulls.Clear();
            float extent = 0;
            foreach (var construction in (IEnumerable)Field(heart,"_constructions"))
            {
                var local = (Vector2[])Get(Get(construction,"Polygon"),"Polygon2D");
                if (local == null || local.Length < 3) continue;
                hulls.Add(local);
                foreach (var p in local) extent = Math.Max(extent,p.x*p.x+p.y*p.y);
            }
            extent = (float)Math.Sqrt(extent) + Math.Max(Math.Abs(target.x-start.x),Math.Abs(target.y-start.y));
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
                var from = new Vector2[vertices.Length];
                var to = new Vector2[vertices.Length];
                for (int i=0;i<vertices.Length;i++)
                {
                    float x = vertices[i].x+offset.x, z = vertices[i].y+offset.y;
                    land[i] = new Vector2(x,z);
                    from[i] = Local(x-start.x,z-start.y,before);
                    to[i] = Local(x-target.x,z-target.y,after);
                }
                if (Enters(start,target,land)) return true;
                foreach (var hull in hulls)
                {
                    for (int i=0;i<vertices.Length;i++)
                        if (Enters(from[i],to[i],hull)) return true;
                    foreach (var p in hull)
                    {
                        var a = new Vector2(start.x+p.x*before.z+p.y*before.x,
                            start.y+p.y*before.z-p.x*before.x);
                        var b = new Vector2(target.x+p.x*after.z+p.y*after.x,
                            target.y+p.y*after.z-p.x*after.x);
                        if (Enters(a,b,land)) return true;
                    }
                }
            }
            return false;
        }

        private static bool Move(object map, int drive, int turn, float dt)
        {
            if (!(map is Behaviour view) || !view || view.isActiveAndEnabled) return false;
            if ((bool)Get(loading, "IsLoading") || (bool)Get(manager, "Gamepaused") ||
                Get(ui, "State").ToString() != "Normal" || (bool)Field(map, "_isChangingState"))
            { Report("paused, loading or outside normal town view"); return false; }
            if (!(bool)Call(ui, "HasFlagsNotSet", blockedFlags))
            { Report("input captured by a panel"); return false; }
            // Deactivate adds the map itself. Leave every other movement lock intact.
            foreach (object blocker in (IEnumerable)Field(map, "_movementBlockers"))
                if (!ReferenceEquals(blocker, map)) { Report("movement locked by " + blocker?.GetType().Name); return false; }

            var world = Field(map, "_world");
            var community = Field(map, "_playerCommunity");
            if (world == null || community == null) { Report("world not ready"); return false; }
            if (!(bool)Field(map, "_townheartInitialized")) Call(map, "InitializeTownheart");
            var motor = Field(map, "_engine");
            if (motor == null || (bool)Get(engine, "IsCoolingDown"))
            { Report("engine unavailable or cooling down"); return false; }
            var heart = Get(map, "Townheart");
            var start = (Vector3)Get(world, "TownheartWorldPosition");
            var rotation = (Quaternion)Get(world, "TownheartRotation");
            var forward = rotation * Vector3.forward;
            var physics = Field(map,"_townheartPhysics");
            var body = Field(physics,"_rigidbody");
            string mode = Field(physics,"_mode").ToString();
            if (!helm.Moving && DateTime.UtcNow >= nextPhysics)
            {
                nextPhysics = DateTime.UtcNow.AddSeconds(15);
                ConsoleInfo.Info("TownPhysics","Town physics: " + mode +
                    ", mass " + Get(body,"mass") + ", damping " + Get(body,"linearDamping") +
                    ", time scale " + Time.timeScale);
            }
            helm.Tick(mode, dt, Time.timeScale, Time.fixedDeltaTime, maxSpeed,
                (float)Get(body,"mass"), (float)Get(body,"linearDamping"),
                (float)Field(physics, drive*turn == 0 ? "_defaultAngulareDrag" : "_keyAngularDrag"),
                drive*(float)Get(map,"MovementSpeed"), turn*(float)Get(map,"RotationSpeed"),
                forward.x, forward.z, out float dx, out float dz, out float yaw);
            rotation = Quaternion.AngleAxis(yaw, Vector3.up) * rotation;
            float requested = (float)Math.Sqrt(dx*dx+dz*dz);
            if (requested > 0)
            {
                float allowed = Math.Min((float)Call(motor,"ReturnEnergyRange"),
                    (float)Call(motor,"ReturnMoveableDistance",requested));
                if (!(allowed > 0)) { Report("no travel range"); return false; }
                float ratio = Math.Min(1, allowed/requested);
                dx *= ratio;
                dz *= ratio;
            }
            var end = start;
            end.x += dx;
            end.z += dz;
            dx = end.x-start.x;
            dz = end.z-start.z;
            float distance = (float)Math.Sqrt(dx*dx+dz*dz);
            if (distance == 0 && yaw == 0)
            {
                // The final few millimetres may round away at large map coordinates.
                TownEffects.Stop();
                return helm.Moving;
            }
            if (!(bool)Call(world, "IsPositionInWorldBounds", end)) { Report("world boundary"); return false; }
            var target = new Vector2(end.x, end.z);
            if (distance > 0)
            {
                // IsPositionInWorldBounds checks position.y in this build.
                // Also validate the actual map plane (X,Z) before committing.
                if (!(bool)AccessTools.Method(world.GetType(), "TryReturnTileContainingPosition")
                    .Invoke(world, new object[] { null, target }))
                { Report("outside world tile"); return false; }
            }
            if (Blocked(world, heart, new Vector2(start.x,start.z), target, forward, rotation * Vector3.forward))
            { Report("raft would cross a landmark"); return false; }
            if (distance > 0)
            {
                Call(world, "UpdateTiles", target);
                Call(community, "StopNonInteractableProjects", end, Call(settings, "ReturnInteractionRadius"));
            }
            // World.RepositionTownheart sends TownheartMoved to the game's
            // listeners. Keep the map marker in sync before the next map open.
            bool accepted;
            bool previous = movingTown;
            try
            {
                sampleRegions = DateTime.UtcNow >= nextRegions || !helm.Moving;
                if (sampleRegions) nextRegions = DateTime.UtcNow.AddMilliseconds(200);
                movingTown = true;
                accepted = (bool)Call(world, "RepositionTownheart", end, rotation, distance);
            }
            finally { movingTown = previous; }
            if (!accepted)
            { Report("game rejected the new position"); return false; }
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
                bool reverse = dx*forward.x + dz*forward.z < 0;
                TownEffects.Travel(motor, heart, reverse, distance, dt,
                    Math.Min(1f,distance / (dt * Math.Max(.01f,Math.Abs((float)Get(map,"MovementSpeed"))))));
                Report(drive == 0 ? "coasting" : reverse ? "moving backward" : "moving forward");
            }
            else TownEffects.Stop();
            return helm.Moving;
        }
    }
}
