using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using MelonLoader;
using MelonLoader.InternalUtils;
using MelonLoader.Utils;

[assembly: MelonInfo(typeof(FlotsamMod.Main), "FlotsamMod", "0.0.1",
    "Smario9000", "https://github.com/Smario9000/Flotsam-Mod/releases")]
[assembly: MelonGame("Pajama Llama Games", "Flotsam")]

namespace FlotsamMod
{
    public sealed class Main : MelonMod
    {
        public override void OnLateUpdate() => TownEffects.ApplySpin();

        public override void OnUpdate()
        {
            StartingSupplies.CheckStorage();
            Updater.Tick();
            Meter.Tick();
            CoastPanel.Tick();
        }

        public override void OnGUI() { CrewBrowser.Draw(); Updater.Draw(); MiniMap.Draw(); Meter.Draw(); CoastPanel.Draw(); }

        public override void OnInitializeMelon()
        {
            ConsoleInfo.Init(MelonEnvironment.UserDataDirectory, message => LoggerInstance.Msg(message));
            Updater.RepairStartup(MelonEnvironment.UserDataDirectory);
            try { Updater.Start(Assembly.Load("Assembly-CSharp"), message => ConsoleInfo.Info("Update",message)); }
            catch (Exception error) { LoggerInstance.Warning("Update check unavailable. " + error.Message); }
            ConsoleInfo.Info("MainMod","Mod " + typeof(Main).Assembly.GetName().Version +
                " | Flotsam " + UnityInformationHandler.GameVersion);
            try
            {
                string data = MelonEnvironment.UserDataDirectory;
                bool female = Settings.Read(data);
                var game = Assembly.Load("Assembly-CSharp");
                // Install before the profile enumerates saves. A partial redirect
                // could make a community visible in one place and save it elsewhere.
                Saves.Install(game, data);
                ConsoleInfo.Info("MainMod","Save folder = " + Saves.Root);
                if (female) Drifters.Install(game);
                ConsoleInfo.Config("FemaleOnly",female);
                StartingSupplies.Log = message => ConsoleInfo.Info("MainMod",message);
                StartingSupplies.Warning = message => LoggerInstance.Warning(message);
                StartingSupplies.Install(game);
                try { TownSteering.InstallSupplies(game); }
                catch (Exception e) { LoggerInstance.Warning("F7 unavailable. " + e.Message); }
                StartingCrew.Install(game);
                ConsoleInfo.Config("TownViewArrowKeys",Settings.TownViewArrowKeys);
                ConsoleInfo.Config("CoastSeconds",CoastPanel.Seconds);
                if (Settings.TownViewArrowKeys)
                {
                    try { TownSteering.Install(game, message => LoggerInstance.Warning(message)); }
                    catch (Exception e) { LoggerInstance.Warning("Town steering unavailable. " + e); }
                }
                ConsoleInfo.Config("StartingCharacters",Settings.StartingCharacters);
                ConsoleInfo.Config("TownMiniMap",Settings.TownMiniMap);
                if (Settings.TownMiniMap)
                {
                    try { MiniMap.Install(game, message => LoggerInstance.Warning(message)); }
                    catch (Exception e) { LoggerInstance.Warning("Minimap unavailable. " + e); }
                }
                ConsoleInfo.Config("FoodPerExtraDrifter",Settings.FoodPerExtraDrifter);
                ConsoleInfo.Config("FreshWaterPerExtraDrifter",Settings.FreshWaterPerExtraDrifter);
                ConsoleInfo.Config("ShowFPS",Meter.Show);
                ConsoleInfo.Config("AdvancedFPS",Meter.Advanced);
                ConsoleInfo.Info("MiniMap",Settings.TownMiniMap ? "Chart enabled" : "Chart disabled");
                Updater.ConfirmStartup(data);
            }
            catch (Exception error)
            {
                LoggerInstance.Error("Setup incomplete. Check the save folder before playing. " + error);
            }
        }
    }

    internal static class Settings
    {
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
                File.WriteAllText(file, "# Restart after editing.\nFemaleOnly = true\n" + CrewDefault + FoodDefault + WaterDefault + KeysDefault + MapDefault);

            bool? female = null;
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
            if (!hasCrew || !hasKeys || !hasMap || !hasFood || !hasWater || !hasShow || !hasAdvanced || !hasCoast)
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
            return female ?? false;
        }

        // Guard against accidental giant spawn loops. 100 is a mod safeguard,
        // not a tested capacity guarantee for the starting raft.
        internal static int ParseCount(string value) =>
            int.TryParse(value, out int count) && count >= 3 && count <= 100 ? count : 3;
    }

    internal static class StartingCrew
    {
        private static FieldInfo manager;
        private static MethodInfo create, spawn;

        internal static void Install(Assembly game)
        {
            if (Settings.StartingCharacters == 3) return;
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
                spawn.Invoke(agents, new[] { roster?[i] ?? create.Invoke(null, null) });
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
                yield return new CodeInstruction(OpCodes.Ldc_I4, Settings.StartingCharacters);
            }
            if (reads != 1) throw new InvalidOperationException("Tutorial starting count changed");
        }
    }

    // Epic 1.0.1f10 Inventory.RestoreItem performs the same bookkeeping as
    // AddItem, but explicitly permits overflow. Only the one-time supply grant
    // gets this privilege. No edits to the prefab, limits or save format.
    internal static class StartingSupplies
    {
        internal static Action<string> Log;
        internal static Action<string> Warning;
        private static PropertyInfo town, buildable, inventory, count, capacity, hasRoom, player;
        private static MethodInfo getStorage, hasStorage, route, restore, available, matching, unreserved;
        private static PropertyInfo locked, destination, project;
        private static FieldInfo providerInventory, properties;
        private static object storageType, liquidType, foodTag, drinkTag, liquidTag;
        private static readonly Dictionary<object, object> tracked = new Dictionary<object, object>();
        private static readonly HashSet<object> announced = new HashSet<object>();
        private static DateTime nextCheck;
        private static bool checkLoad;

        internal static void Install(Assembly game)
        {
            var inv = game.GetType("Inventory", true);
            var sub = game.GetType("SubInventory", true);
            var item = game.GetType("Item", true);
            var kind = game.GetType("SubInventoryType", true);
            var community = game.GetType("Community", true);
            storageType = Enum.Parse(kind, "Storage");
            liquidType = Enum.Parse(kind, "Liquid");
            var tags = game.GetType("ItemProperties", true).GetField("Tags").FieldType;
            foodTag = Enum.Parse(tags, "Food");
            drinkTag = Enum.Parse(tags, "Drink");
            liquidTag = Enum.Parse(tags, "Liquid");
            hasStorage = inv.GetMethod("HasSubInventory", new[] { kind });
            route = inv.GetMethod("ReturnCorrectItemSubInventory", new[] { item, kind });
            town = game.GetType("Construction", true).GetProperty("Townheart");
            buildable = town.PropertyType.GetProperty("Buildable");
            inventory = buildable.PropertyType.GetProperty("Inventory");
            player = community.GetProperty("PlayerCommunity");
            count = sub.GetProperty("Count");
            capacity = sub.GetProperty("Capacity");
            hasRoom = sub.GetProperty("HasCapacity");
            getStorage = inv.GetMethod("ReturnInventory", new[] { kind });
            restore = inv.GetMethod("RestoreItem", new[] { item, sub });
            var provider = game.GetType("StorageResourceProvider", true);
            providerInventory = AccessTools.Field(provider, "_subInventory");
            locked = provider.GetProperty("Locked");
            properties = item.GetField("Properties");
            project = item.GetProperty("Project");
            destination = item.GetProperty("MoveToInventory");
            unreserved = sub.GetMethod("ReturnItemCount", new[] { typeof(bool) });
            matching = sub.GetMethod("ReturnItemsWithTags");
            available = community.GetMethod("ReturnAvailableStorages");
            if (restore == null || getStorage == null || count == null || capacity == null || hasRoom == null)
                throw new MissingMemberException("Townheart storage API changed");

            // Install even for a crew of three. A previous save may still be
            // over capacity after the player changes StartingCharacters.
            var h = new HarmonyLib.Harmony("Smario9000.FlotsamMod.Overflow");
            try
            {
                h.Patch(AccessTools.DeclaredMethod(sub, "DecreaseItemCount"),
                    postfix: new HarmonyMethod(typeof(StartingSupplies), nameof(Withdrawn)));
                h.Patch(AccessTools.DeclaredMethod(game.GetType("SubInventoryPersistentData", true), "Restore"),
                    postfix: new HarmonyMethod(typeof(StartingSupplies), nameof(Loaded)));
            }
            catch { h.UnpatchSelf(); throw; }
            try
            {
                if (providerInventory == null || locked == null || properties == null || project == null ||
                    destination == null || unreserved == null || available == null || matching == null)
                    throw new MissingMemberException("Hauling API changed.");
                h.Patch(AccessTools.DeclaredMethod(provider, "TryReturnFirstExportableItem"),
                    transpiler: new HarmonyMethod(typeof(StartingSupplies), nameof(Offer)));
            }
            catch (Exception error) { Report(error); }
        }

        private static object TownInventory()
        {
            var heart = town.GetValue(null);
            if (heart == null) return null;
            var building = buildable.GetValue(heart);
            return building == null ? null : inventory.GetValue(building);
        }

        private static int Excess(object sub) => (int)count.GetValue(sub) - (int)capacity.GetValue(sub);

        // SubInventory.DecreaseItemCount unconditionally sets HasCapacity=true.
        // Taking one ration from 244/100 should not open a space for more cargo.
        private static void Withdrawn(object __instance)
        {
            if (!tracked.ContainsKey(__instance)) return;
            int extra = Excess(__instance);
            if (extra >= 0) hasRoom.SetValue(__instance, false);
            if (extra <= 0)
            {
                var completed = tracked[__instance];
                tracked.Remove(__instance);
                announced.Remove(__instance);
                ConsoleInfo.Info(drinkTag.Equals(completed) ? "TownheartLiquids" : "TownheartStorage","Townheart overflow cleared for " + (drinkTag.Equals(completed) ? "water" : "food"));
            }
        }

        // SubInventoryPersistentData saves all items and restores them regardless
        // of capacity. Wait for the town to finish loading before looking it up.
        private static void Loaded()
        {
            announced.Clear();
            checkLoad = true;
            nextCheck = DateTime.UtcNow.AddSeconds(3);
        }

        internal static void Grant(Assembly game)
        {
            int extra = Math.Max(0, Settings.StartingCharacters - 3);
            if (extra == 0) return;
            tracked.Clear();
            announced.Clear();
            if (Settings.FoodPerExtraDrifter > 0)
                Give(game, extra * Settings.FoodPerExtraDrifter, false);
            if (Settings.FreshWaterPerExtraDrifter > 0)
                Give(game, extra * Settings.FreshWaterPerExtraDrifter, true);
            nextCheck = DateTime.UtcNow.AddSeconds(3);
        }

        // Item.Tags.Liquid also covers non-drinkable liquids. Prefer the fresh
        // water asset or localization key, and only infer water when the
        // scenario has a single drinkable liquid. Never guess between drinks.
        private static bool IsWater(object candidate)
        {
            foreach (string key in new[] { "LocalizedNameTerm", "name" })
            {
                string id = candidate.GetType().GetProperty(key)?.GetValue(candidate) as string;
                if (string.IsNullOrEmpty(id)) continue;
                id = id.Substring(id.LastIndexOf('/') + 1).Replace("_", "").Replace(" ", "").ToLowerInvariant();
                if (id == "water" || id.Contains("freshwater") || id.Contains("drinkingwater") || id.Contains("cleanwater"))
                    return true;
            }
            return false;
        }

        // Reuse the game's own starter assets, routing and overflow tracking.
        // Grant clears the previous world's tracking, so never call it mid-game.
        internal static void Refill(Assembly game)
        {
            Give(game, 10, false, "F7");
            Give(game, 10, true, "F7");
        }

        private static void Give(Assembly game, int bonus, bool water, string reason = "Starting")
        {
            int added = 0;
            string label = water ? "fresh water" : "food";
            try
            {
                var settings = AccessTools.Property(game.GetType("GameManager", true), "Settings").GetValue(null);
                var session = settings.GetType().GetField("SessionSettings").GetValue(settings);
                var scenario = session.GetType().GetField("StartingScenario").GetValue(session);
                var resources = (System.Collections.IEnumerable)scenario.GetType().GetField("StartingResources").GetValue(scenario);
                var tags = game.GetType("ItemProperties", true).GetField("Tags");
                object supply = null;
                var drinks = new HashSet<object>();
                foreach (var entry in resources)
                {
                    if (entry == null || (int)entry.GetType().GetField("Amount").GetValue(entry) <= 0) continue;
                    var candidate = entry.GetType().GetField("ItemProperties").GetValue(entry);
                    if (candidate == null) continue;
                    uint flags = Convert.ToUInt32(tags.GetValue(candidate));
                    if (!water)
                    {
                        if ((flags & Convert.ToUInt32(foodTag)) == 0) continue;
                    }
                    else
                    {
                        if ((flags & Convert.ToUInt32(drinkTag)) == 0) continue;
                        if (!IsWater(candidate))
                        {
                            if ((flags & Convert.ToUInt32(liquidTag)) != 0) drinks.Add(candidate);
                            continue;
                        }
                    }
                    supply = candidate;
                    break;
                }
                if (water && supply == null && drinks.Count == 1)
                    foreach (var only in drinks) supply = only;
                if (supply == null) { Warning?.Invoke($"No unique starter {label} found. Bonus skipped."); return; }
                var inv = TownInventory();
                var item = game.GetType("Item", true);
                var first = Activator.CreateInstance(item, supply);
                // Inventory.RestoreItem bypasses routing as well as capacity.
                // Ask Flotsam where the item belongs before placing it there.
                var kind = route.Invoke(inv, new[] { first, storageType });
                if (!(bool)hasStorage.Invoke(inv, new[] { kind }))
                {
                    Warning?.Invoke($"Townheart lacks {kind} storage. Skipping {label}.");
                    return;
                }
                var sub = getStorage.Invoke(inv, new[] { kind });
                for (; added < bonus; added++)
                    restore.Invoke(inv, new[] { added == 0 ? first : Activator.CreateInstance(item, supply), sub });
                if (Excess(sub) > 0) Track(sub, kind);
                ConsoleInfo.Info(kind.Equals(liquidType) ? "TownheartLiquids" : "TownheartStorage",$"{reason} {label} added = {added}. Townheart {kind} = {count.GetValue(sub)}/{capacity.GetValue(sub)}");
            }
            catch (Exception e) { Warning?.Invoke($"{reason} {label} stopped after {added}. " + e.GetBaseException().Message); }
        }

        // TownheartStorage.Finish registers a separate StorageResourceProvider
        // for each hold. On load, resolve them again after construction finishes.
        internal static void CheckStorage()
        {
            if (!checkLoad || DateTime.UtcNow < nextCheck) return;
            nextCheck = DateTime.UtcNow.AddSeconds(3);
            try
            {
                var source = TownInventory();
                tracked.Clear();
                if (source == null || player.GetValue(null) == null) return;
                foreach (var kind in new[] { storageType, liquidType })
                {
                    if (!(bool)hasStorage.Invoke(source, new[] { kind })) continue;
                    var sub = getStorage.Invoke(source, new[] { kind });
                    if (sub != null && Excess(sub) > 0) Track(sub, kind);
                }
                checkLoad = false;
            }
            catch (Exception e) { Report(e); }
        }

        private static void Track(object sub, object kind)
        {
            tracked[sub] = kind.Equals(liquidType) ? drinkTag : foodTag;
            ConsoleInfo.Info(kind.Equals(liquidType) ? "TownheartLiquids" : "TownheartStorage",$"Townheart {kind} overflow = {Excess(sub)}. Waiting for hauling and storage.");
        }

        private static DateTime nextError;
        private static void Report(Exception error)
        {
            if (DateTime.UtcNow < nextError) return;
            nextError = DateTime.UtcNow.AddSeconds(30);
            Warning?.Invoke("Overflow hauling check failed. " + error.GetBaseException());
        }

        // 0.0.1.5 attempted a direct TakeItem/AddItem. The reported 30/20
        // water case produced a null reference without a stack trace. Even
        // success skipped the crew. Offer the item, never take it here.
        // ReserveResourceProviderItemsToHaul reserves the destination and
        // ProjectAssignment reserves the item before asking for another.
        private static object Candidate(object provider, object sub)
        {
            if (sub == null || !tracked.TryGetValue(sub, out var tag)) return null;
            try
            {
                if ((bool)locked.GetValue(provider)) return null;
                // Subtract pending pickups so several haulers cannot claim the
                // same excess. Recalculate after cancellations and consumption.
                if ((int)unreserved.Invoke(sub, new object[] { false }) <= (int)capacity.GetValue(sub)) return null;
                var owner = player.GetValue(null);
                if (owner == null) return null;
                var supplies = (System.Collections.IEnumerable)matching.Invoke(sub, new[] { tag, null, (object)false });
                var checkedTypes = new HashSet<object>();
                foreach (var item in supplies)
                {
                    if (item == null || destination.GetValue(item) != null || project.GetValue(item) != null) continue;
                    var props = properties.GetValue(item);
                    if (props == null || !checkedTypes.Add(props)) continue;
                    // Community checks each finished storage's filter and free
                    // slots (including incoming reservations). The full source
                    // cannot qualify. Avoid using aggregate free space here.
                    var choices = (System.Collections.ICollection)available.Invoke(owner, new[] { item });
                    if (choices == null || choices.Count == 0) continue;
                    if (announced.Add(sub)) ConsoleInfo.Info(drinkTag.Equals(tag) ? "TownheartLiquids" : "TownheartStorage",$"Townheart {tag} overflow offered for hauling.");
                    return item;
                }
            }
            catch (Exception e) { Report(e); }
            return null;
        }

        // Write the game's exact out Item type. All other providers and the
        // usual exports from disallowed filters keep the original method body.
        internal static IEnumerable<CodeInstruction> Offer(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
        {
            var item = generator.DeclareLocal(properties.DeclaringType);
            var vanilla = generator.DefineLabel();
            yield return new CodeInstruction(OpCodes.Ldarg_0);
            yield return new CodeInstruction(OpCodes.Ldarg_0);
            yield return new CodeInstruction(OpCodes.Ldfld, providerInventory);
            yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(StartingSupplies), nameof(Candidate)));
            yield return new CodeInstruction(OpCodes.Castclass, properties.DeclaringType);
            yield return new CodeInstruction(OpCodes.Stloc, item);
            yield return new CodeInstruction(OpCodes.Ldloc, item);
            yield return new CodeInstruction(OpCodes.Brfalse, vanilla);
            yield return new CodeInstruction(OpCodes.Ldarg_1);
            yield return new CodeInstruction(OpCodes.Ldloc, item);
            yield return new CodeInstruction(OpCodes.Stind_Ref);
            yield return new CodeInstruction(OpCodes.Ldc_I4_1);
            yield return new CodeInstruction(OpCodes.Ret);
            var entry = new CodeInstruction(OpCodes.Nop);
            entry.labels.Add(vanilla);
            yield return entry;
            foreach (var op in instructions) yield return op;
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
