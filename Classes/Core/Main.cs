using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using MelonLoader;
using MelonLoader.InternalUtils;
using MelonLoader.Utils;

[assembly: MelonInfo(typeof(FlotsamMod.Main), "FlotsamMod", "0.0.2",
    "Smario9000", "https://github.com/Smario9000/Flotsam-Mod/releases")]
[assembly: MelonGame("Pajama Llama Games", "Flotsam")]

namespace FlotsamMod
{
    public sealed class Main : MelonMod
    {
        internal static readonly string ReleaseName = typeof(Main).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>().InformationalVersion;
        public override void OnLateUpdate() => TownEffects.ApplySpin();

        private Assembly catalogGame;
        private float nextCatalogCheck;
        private int attempts;

        private void CheckCatalog()
        {
            if (catalogGame==null || UnityEngine.Time.unscaledTime<nextCatalogCheck) return;
            nextCatalogCheck=UnityEngine.Time.unscaledTime+2;
            try
            {
                var catalog=ItemCatalog.Read(catalogGame);
                if (catalog==null && ++attempts<60) return;
                if (catalog==null) LoggerInstance.Warning("Item catalog not ready within two minutes.");
                else LoggerInstance.Msg("Item catalog • "+catalog.Count+" distinct IDs, "+
                    catalog.RepeatedIds+" repeated entries, "+catalog.Missing+" missing definitions.");
            }
            catch (Exception e) { LoggerInstance.Warning("Item catalog check skipped. "+e.GetBaseException().Message); }
            catalogGame=null;
        }

        public override void OnUpdate()
        {
            DebugMenu.Tick();
            Updater.Tick();
            CheckCatalog();
            StartingSupplies.CheckStorage();
            Meter.Tick();
            CoastPanel.Tick();
        }

        public override void OnGUI() { CrewBrowser.Draw(); Updater.Draw(); MiniMap.Draw(); Meter.Draw(); CoastPanel.Draw(); DebugMenu.Draw(); }

        public override void OnInitializeMelon()
        {
            ConsoleInfo.Init(MelonEnvironment.UserDataDirectory, message => LoggerInstance.Msg(message));
            Updater.RepairStartup(MelonEnvironment.UserDataDirectory);
            try { Updater.Start(Assembly.Load("Assembly-CSharp"), message => ConsoleInfo.Info("Update",message)); }
            catch (Exception error) { LoggerInstance.Warning("Update check unavailable. " + error.Message); }
            ConsoleInfo.Info("MainMod","Mod " + ReleaseName + " | Flotsam " + UnityInformationHandler.GameVersion);
            try
            {
                string data = MelonEnvironment.UserDataDirectory;
                bool female = Settings.Read(data);
                var game = Assembly.Load("Assembly-CSharp");
                catalogGame=game;
                StoryProbe.Game=game;
                try { PlazaContent.Install(game,message => LoggerInstance.Msg(message)); }
                catch(Exception e) { LoggerInstance.Warning("Plaza setup unavailable. "+e); }
                // Install before the profile enumerates saves. A partial redirect
                // could make a community visible in one place and save it elsewhere.
                Saves.Install(game, data);
                try { AutoHistory.Install(game,Saves.Root,message=>LoggerInstance.Warning(message)); }
                catch(Exception e) { LoggerInstance.Warning("Autosave protection incomplete. "+e); }
                ConsoleInfo.Info("MainMod","Save folder = " + Saves.Root);
                try { Drifters.Install(game); }
                catch(Exception e) { LoggerInstance.Warning("Drifter controls unavailable. "+e.Message); }
                ConsoleInfo.Config("FemaleOnly",female);
                StartingSupplies.Log = message => ConsoleInfo.Info("MainMod",message);
                StartingSupplies.Warning = message => LoggerInstance.Warning(message);
                StartingSupplies.Install(game);
                try { TownSteering.InstallSupplies(game); }
                catch (Exception e) { LoggerInstance.Warning("F7 unavailable. " + e.Message); }
                try { StartingCrew.Install(game); }
                catch(Exception e) { LoggerInstance.Warning("Starting crew unavailable. "+e.Message); }
                try { TowerDetection.Install(game); }
                catch(Exception e) { LoggerInstance.Warning("Tower bonus unavailable. "+e); }
                DebugMenu.Initialize(data);
                ConsoleInfo.Config("TownViewArrowKeys",Settings.TownViewArrowKeys);
                ConsoleInfo.Config("CoastSeconds",CoastPanel.Seconds);
                {
                    try { TownSteering.Install(game, message => LoggerInstance.Warning(message)); }
                    catch (Exception e) { LoggerInstance.Warning("Town steering unavailable. " + e); }
                }
                ConsoleInfo.Config("StartingCharacters",Settings.StartingCharacters);
                ConsoleInfo.Config("TownMiniMap",Settings.TownMiniMap);
                ConsoleInfo.Config("ExtraTowerRadius",Settings.TowerBonus);
                // Preserve chart history when a player saves with the overlay disabled.
                try { IslandJournal.Install(game, message => LoggerInstance.Warning(message)); }
                catch (Exception e) { LoggerInstance.Warning("Island journal unavailable. "+e.GetBaseException()); }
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
}
