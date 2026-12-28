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
        internal static readonly string ReleaseName = typeof(Main).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>().InformationalVersion;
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
            ConsoleInfo.Info("MainMod","Mod " + ReleaseName + " | Flotsam " + UnityInformationHandler.GameVersion);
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
}
