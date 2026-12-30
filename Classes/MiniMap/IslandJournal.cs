using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace FlotsamMod
{
    // Epic 1.0.1f10. Scouted means visible on the chart. It does not mean
    // the player has opened the island. Only Opened may add a new entry.
    internal static class IslandJournal
    {
        internal enum Status { Viewed, Partial, Tools, Complete }
        internal sealed class Note
        {
            internal Status State;
            internal string Text;
        }
        private static readonly Dictionary<string,Note> notes = new Dictionary<string,Note>();
        private static object auditor, hovered;
        private static Type manager, salvage, reveal;
        private static PropertyInfo categoriesProperty;
        private static Action<string> warn;
        private static DateTime retry;
        private static volatile string[] pending;
        private static object pendingSave;
        private static object P(object o,string key) => AccessTools.Property(o.GetType(),key).GetValue(o);
        private static object F(object o,string key) => AccessTools.Field(o.GetType(),key).GetValue(o);
        private static object Invoke(object o,string name,params object[] args) =>
            AccessTools.Method(o.GetType(),name).Invoke(o,args);
        private static void Report(Exception e)
        {
            if (DateTime.UtcNow < retry) return;
            retry = DateTime.UtcNow.AddSeconds(30);
            warn?.Invoke("Island journal skipped an update. " + e.GetBaseException().Message);
        }

        internal static void Install(Assembly game,Action<string> warning)
        {
            warn=warning;
            if (game.GetType("LandmarkPanel")==null) return;
            manager=game.GetType("GameManager",true);
            // Harmony logs failed optional lookups even with ?. after Property.
            // Only the salvage action owns Categories. Scout and rescue do not.
            salvage=game.GetType("LandmarkActionSalvage",true);
            reveal=game.GetType("LandmarkActionRevealMap",true);
            categoriesProperty=salvage.GetProperty("Categories") ?? throw new MissingMemberException("Salvage categories");
            // Category.ReturnCountedItems resets InventoryAuditor.Global. Never
            // clear an audit which the game's UI or job system might be using.
            auditor=Activator.CreateInstance(game.GetType("InventoryAuditor",true));
            var h=new HarmonyLib.Harmony("Smario9000.FlotsamMod.Islands");
            void Hook(string type,string method,string handler,bool before=false,Type[] args=null)
            {
                var patch=new HarmonyMethod(typeof(IslandJournal),handler);
                h.Patch(AccessTools.DeclaredMethod(game.GetType(type,true),method,args),
                    prefix:before?patch:null,postfix:before?null:patch);
            }
            try
            {
                Hook("LandmarkPanel","Open",nameof(Opened));
                Hook("LandmarkSpawner","Despawn",nameof(Leaving),true);
                Hook("PlayerRun","OnGameStart",nameof(Load));
                Hook("PlayerRun","OnGameEnd",nameof(End));
                Hook("PajamaLlama.Flotsam.FlotsamSaveTask","OnQueued",nameof(Queued),true);
                Hook("PlayerRun","OnSaveTaskCompleted",nameof(Saved));
                Hook("WorldMapLandmark","OnMouseEnter",nameof(Enter));
                Hook("WorldMapLandmark","OnMouseExit",nameof(Exit));
                Hook("WorldMapLandmark","OnDisable",nameof(Exit));
            }
            catch { h.UnpatchSelf(); throw; }
            try { Hook("PajamaLlama.Flotsam.FlotsamSaveTask","GetData",nameof(Embed)); }
            catch (Exception e) { warn("Using external island journal only. "+e.GetBaseException().Message); }
        }

        private static IEnumerable Spawners()
        {
            var world=P(AccessTools.Field(manager,"WorldManager").GetValue(null),"World");
            foreach (var tile in (IEnumerable)P(world,"Tiles"))
                foreach (var spawner in (IEnumerable)P(tile,"Landmarks"))
                    if (spawner!=null) yield return spawner;
        }

        private static readonly JournalSave.LegacyIndex legacy=new JournalSave.LegacyIndex();

        private static string Key(object spawner)
        {
            var tile=P(spawner,"WorldTile");
            var local=(Vector2)P(spawner,"TilePosition");
            string key=JournalSave.TileKey((int)P(tile,"Index"),local.x,local.y);
            if(notes.ContainsKey(key) || legacy.Empty) return key;
            var world=P(AccessTools.Field(manager,"WorldManager").GetValue(null),"World");
            var offset=(Vector2)P(tile,"Offset");
            float origin=(float)P(world,"FirstTileOffsetX");
            var pos=(Vector3)P(spawner,"WorldPosition");
            string previous=legacy.Match(pos.z,pos.x,local.x+(origin+offset.x));
            if(previous!=null && notes.TryGetValue(previous,out var note))
            {
                notes.Add(key,note);
                notes.Remove(previous);
            }
            return key;
        }

        private static void Opened(bool __result,object ____actionsBehaviour)
        {
            if (!__result) return;
            try
            {
                var island=____actionsBehaviour;
                // The game checks each mooring point. An island center distance
                // test gives different answers on long shorelines.
                if (!(bool)Invoke(island,"IsSelected") || !(bool)Invoke(island,"IsInBoatRadius") ||
                    !(bool)P(P(island,"Landmark"),"IsInteractable")) return;
                bool usable=(bool)Invoke(island,"ReturnIsCompleted");
                foreach (var action in (IEnumerable)P(island,"Actions"))
                    if ((bool)Invoke(action,"ReturnIsInteractable")) usable=true;
                if (!usable) return;
                foreach (var spawner in Spawners())
                    if (ReferenceEquals(P(spawner,"LandmarkBehaviour"),island))
                    {
                        notes[Key(spawner)]=Read(island,spawner);
                        return;
                    }
            }
            catch (Exception e) { Report(e); }
        }

        private static void Add(SortedDictionary<string,int> bag,object item,int count)
        {
            if (count<=0) return;
            string name=(string)P(item,"LocalizedName");
            bag.TryGetValue(name,out int old);
            bag[name]=old+count;
        }

        private static bool Scouted(object region)
        {
            if (region==null || !(P(region,"Flags") is Enum flags)) return false;
            return flags.HasFlag((Enum)Enum.Parse(flags.GetType(),"Scouted"));
        }

        // RevealMap.RunTaskCoroutine calls VoronoiWorldRegion.Scout. That
        // reveals this region AND its neighbors. The pin alone proves nothing.
        // Never alter a project or dispatch a RegionScouted event ourselves.
        private static bool AlreadyRevealed(object spawner,object action)
        {
            if (P(action,"State").ToString()!="Inactive" || (bool)P(action,"HasProject")) return false;
            var region=P(spawner,"Region");
            if (!Scouted(region) || !(P(region,"Neighbors") is IEnumerable neighbors)) return false;
            foreach (var neighbor in neighbors)
                if (!Scouted(neighbor)) return false;
            return true;
        }

        private static Note Read(object island,object spawner)
        {
            var items=new SortedDictionary<string,int>();
            var tools=new SortedDictionary<string,int>();
            bool rowsDone=false, partial=false, hidden=false, satisfied=false, needsMap=false;
            int left=0;
            foreach (var action in (IEnumerable)P(island,"Actions"))
            {
                if ((bool)P(action,"IsCompleted"))
                {
                    // Scouting alone does not mean any goods were taken.
                    if (salvage.IsInstanceOfType(action)) partial=true;
                    continue;
                }
                left++;
                // Same visibility gate as LandmarkPanel.DisplayLandmarkActionUIs.
                if ((bool)F(action,"RequiresScouting") && !(bool)P(island,"IsScouted"))
                { hidden=true; continue; }
                if (reveal.IsInstanceOfType(action))
                {
                    if (AlreadyRevealed(spawner,action)) { left--; satisfied=true; }
                    else needsMap=true;
                    continue;
                }
                if (!salvage.IsInstanceOfType(action)) continue;
                var categories=categoriesProperty.GetValue(action) as IEnumerable;
                if (categories==null) continue;
                // LandmarkActionSalvageUINew.InitializeCategoryPanels hides
                // assignment/building-only resources (e.g. seed gathering).
                // Match its rows, then use the same check as the green UI tick.
                bool visibleRow=false, allChecked=true;
                foreach (var category in categories)
                {
                    if ((bool)P(category,"RequiresAssignmentType") || (bool)P(category,"RequiresBuildable")) continue;
                    visibleRow=true;
                    if ((bool)Invoke(category,"ReturnIsCompleted")) { partial=true; continue; }
                    allChecked=false;
                    Invoke(auditor,"Reset");
                    Invoke(category,"CountItems",auditor);
                    int remaining=(int)P(auditor,"TotalItemCount");
                    if (remaining<(int)P(category,"TotalItemCount")) partial=true;
                    foreach (var row in (IEnumerable)P(auditor,"CountedItems"))
                        Add(items,F(row,"ItemProperties"),(int)F(row,"ReservedCount")+(int)F(row,"UnreservedCount"));
                    if (!(bool)P(category,"Unlocked") && (bool)P(category,"RequiresItem"))
                    {
                        object[] cost={null,0};
                        if ((bool)Invoke(category,"TryReturnRequiredItemAndCost",cost))
                            Add(tools,cost[0],(int)cost[1]);
                    }
                }
                if (visibleRow && allChecked) { left--; rowsDone=true; }
            }
            bool done=left==0 && (rowsDone || satisfied || (bool)Invoke(island,"ReturnIsCompleted"));
            var state=done ? Status.Complete : tools.Count!=0 ? Status.Tools :
                partial ? Status.Partial : Status.Viewed;
            var text=new StringBuilder((string)P(island,"Name"));
            text.Append(done ? "\nAll tasks complete" : partial ? "\nPartially complete" : "\nInspected");
            if (satisfied) text.Append("\nMap area already revealed");
            if (needsMap) text.Append("\nReveal map");
            if (!done)
            {
                text.Append("  ·  ").Append(left).Append(left==1?" task left":" tasks left");
                if (hidden) text.Append("\nScouting required");
                foreach (var pair in tools) text.Append("\nNeeds ").Append(pair.Value).Append(" × ").Append(pair.Key);
                foreach (var pair in items) text.Append("\n").Append(pair.Value).Append(" × ").Append(pair.Key);
            }
            return new Note{State=state,Text=text.ToString()};
        }

        // Keep the last confirmed list when the island is unloaded. Never
        // interpret missing inventories as an empty island.
        internal static Note Lookup(object spawner)
        {
            if (notes.Count==0) return null;
            Note note=null;
            try
            {
                string key=Key(spawner);
                if (!notes.TryGetValue(key,out note)) return null;
                var island=P(spawner,"LandmarkBehaviour");
                if (island is UnityEngine.Object live && live && P(island,"Landmark") is Component instance && instance)
                    notes[key]=note=Read(island,spawner);
            }
            catch (Exception e) { Report(e); }
            return note;
        }
        private static void Leaving(object __instance) => Lookup(__instance);
        // MouseMovementCursorProperties uses the map's own raycast. Unity's
        // OnMouseEnter alone can miss these colliders in the full map.
        private static int hitFrame=-1;
        internal static void Hit(bool __result,object __0)
        {
            hitFrame=Time.frameCount;
            if (!__result || __0==null) hovered=null;
            else if (!ReferenceEquals(hovered,__0)) Enter(__0);
        }

        private static void Enter(object __instance)
        {
            hovered=__instance;
            try
            {
                if (notes.Count>0) Lookup(P(__instance,"LandmarkSpawner"));
            }
            catch (Exception e) { Report(e); }
        }
        private static void Exit(object __instance) { if (ReferenceEquals(hovered,__instance)) hovered=null; }
        internal static string MapTip()
        {
            if (hovered==null || notes.Count==0) return null;
            if (hitFrame>=0 && Time.frameCount-hitFrame>1) { hovered=null; hitFrame=-1; return null; }
            try
            {
                var spawner=P(hovered,"LandmarkSpawner");
                if (spawner!=null && P(spawner,"ScoutingState").ToString()=="Scouted" &&
                    notes.TryGetValue(Key(spawner),out var note)) return note.Text;
            }
            catch (Exception e) { Report(e); }
            return null;
        }

        // Retain the existing per-community, per-slot backup and import old saves.
        private static string FileName(object run,object save)
        {
            // PlayerRunPersistentData in this build can leave Id at Guid.Empty.
            string slot=P(run,"CommunityName")+"\n"+P(save,"Type")+"\n"+P(save,"Name");
            string id;
            using (var hash=System.Security.Cryptography.SHA256.Create())
                id=BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(slot))).Replace("-","");
            return Path.Combine(Saves.Root,"..","Islands",id+".txt");
        }
        private static string Stamp(object save) =>
            ((DateTime)P(save,"TimeStamp")).Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture);

        private static void End()
        {
            notes.Clear(); legacy.Clear(); hitFrame=-1; hovered=null; pending=null; pendingSave=null;
        }
        private static void Load(object __instance)
        {
            End();
            try
            {
                var save=P(__instance,"LoadedSave");
                if (save==null) return;
                string stamp=Stamp(save);
                try
                {
                    var file=(string)P(save,"Path");
                    if (File.Exists(file))
                        using (var stream=File.OpenRead(file))
                            if (Restore(JournalSave.Read(stream),stamp,true)) return;
                }
                catch (Exception e) { Report(e); }
                var path=FileName(__instance,save);
                if (File.Exists(path)) Restore(File.ReadAllLines(path),stamp,false);
            }
            catch (Exception e) { Report(e); }
        }

        private static bool Restore(string[] rows,string stamp,bool embedded)
        {
            var entries=JournalSave.Decode(rows,stamp,embedded);
            if (entries==null) return false;
            foreach (var entry in entries)
            {
                legacy.Add(entry.Key);
                notes.Add(entry.Key,new Note{State=(Status)entry.State,Text=entry.Text});
            }
            return true;
        }

        // The game's single save task calls OnQueued only for accepted saves.
        // Snapshot on the main thread before the worker serializes the world.
        private static void Queued(object __instance)
        {
            pending=null;
            pendingSave=null;
            try
            {
                var save=P(__instance,"SaveInfo");
                if (notes.Count>0) foreach (var spawner in Spawners()) Lookup(spawner);
                var rows=new List<string>{Stamp(save)};
                foreach (var pair in notes)
                    rows.Add(pair.Key+"|"+(int)pair.Value.State+"|"+Convert.ToBase64String(Encoding.UTF8.GetBytes(pair.Value.Text)));
                pendingSave=save;
                pending=rows.ToArray();
            }
            catch (Exception e) { Report(e); }
        }

        private static void Embed(object __instance,ref byte[] __result)
        {
            try
            {
                var rows=pending;
                if (rows==null || !ReferenceEquals(pendingSave,P(__instance,"SaveInfo"))) return;
                // Assign only after compression succeeds. The game still owns
                // save size, file writing, cloud routing and success reporting.
                __result=JournalSave.Embed(__result,rows);
            }
            catch (Exception e) { Report(e); }
        }

        private static void Saved(object __instance,object __0)
        {
            var rows=pending;
            if (rows==null) return;
            try
            {
                var task=P(__0,"SaveTask");
                if (!ReferenceEquals(pendingSave,P(task,"SaveInfo"))) return;
                var save=pendingSave;
                pending=null;
                pendingSave=null;
                if (!(bool)P(task,"Success")) return;
                var path=FileName(__instance,save);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllLines(path+".new",rows);
                if (File.Exists(path)) File.Replace(path+".new",path,null);
                else File.Move(path+".new",path);
            }
            catch (Exception e) { Report(e); }
        }
    }
}
