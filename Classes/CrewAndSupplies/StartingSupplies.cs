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
}
