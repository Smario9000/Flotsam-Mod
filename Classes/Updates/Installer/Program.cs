using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Windows.Forms;

namespace FlotsamModInstaller
{
    // This helper is compiled into the mod, never fetched as a separate script.
    // Unity can keep the running DLL locked until the entire process exits.
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            string folder = AppDomain.CurrentDomain.BaseDirectory;
            bool replaced = false;
            try
            {
                using (File.Open(Path.Combine(folder, "active.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
                using (var game = Process.GetProcessById(int.Parse(args[0])))
                {
                    string exe = game.MainModule.FileName;
                    if (!Path.GetFileName(exe).Equals("Flotsam.exe", StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("Unexpected game executable.");
                    string root = Path.GetDirectoryName(exe);
                    string target = Path.Combine(root, "Mods", "FlotsamMod.dll");
                    string incoming = Path.Combine(folder, "FlotsamMod.download");
                    var version = ReleaseId.Parse(args[1]);
                    Validate(incoming, target, version, args[2]);
                    File.WriteAllText(Path.Combine(folder, "ready"), "ready");
                    if (!game.WaitForExit(120000) || !File.Exists(Path.Combine(folder, "install"))) return;
                    Validate(incoming, target, version, args[2]);
                    var backup = Archive.Save(target, Directory.GetParent(folder.TrimEnd(Path.DirectorySeparatorChar)).FullName);
                    File.Replace(incoming, target, null);
                    replaced = true;
                    try { Verify(target, version, args[2]); }
                    catch
                    {
                        File.Copy(backup, incoming, true);
                        File.Replace(incoming, target, null);
                        replaced = false;
                        throw;
                    }
                    // MelonLoader v0.7.5 LoaderConfig.Initialize treats this
                    // inherited process flag as a second load and disables itself.
                    Environment.SetEnvironmentVariable("MELONLOADER_LOADED", null);
                    var pending = Path.Combine(folder, "pending");
                    var loaded = Path.Combine(folder, "loaded");
                    var log = Path.Combine(folder, "restart.log");
                    File.WriteAllText(pending, version.ToString());
                    try
                    {
                        var route = Relaunch(root, exe);
                        File.WriteAllText(log, route + " requested for " + version + Environment.NewLine);
                        for (int i = 0; i < 360; ++i)
                        {
                            try
                            {
                                if (File.Exists(loaded) && File.ReadAllText(loaded) == version.ToString())
                                {
                                    File.AppendAllText(log, "MelonLoader and mod startup confirmed.");
                                    return;
                                }
                            }
                            catch (IOException) { /* Startup may still be writing. */ }
                            System.Threading.Thread.Sleep(500);
                        }
                        File.AppendAllText(log, "No mod startup confirmation.");
                        throw new TimeoutException("Could not confirm MelonLoader and FlotsamMod " + version +
                            ". Close the game before playing, launch it normally and check MelonLoader/Latest.log.");
                    }
                    finally { File.Delete(pending); }
                }
            }
            catch (Exception e)
            {
                string action = replaced ? "Check the installed DLL and relaunch Flotsam manually." :
                    "The update could not be completed. Check the Mods folder before restarting.";
                MessageBox.Show(action + "\n\n" + e.Message + "\n\nUpdate folder: " + folder,
                    "FlotsamMod", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private static void Validate(string path, string target, ReleaseId version, string digest)
        {
            var old = AssemblyName.GetAssemblyName(target);
            if (old.Name != "FlotsamMod" || ReleaseId.Read(target).CompareTo(version) >= 0)
                throw new InvalidDataException("The installed mod changed or is already current.");
            Verify(path, version, digest);
        }

        private static void Verify(string path, ReleaseId version, string digest)
        {
            using (var stream = File.OpenRead(path))
            using (var sha = SHA256.Create())
                if (!BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").Equals(digest, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("The download checksum changed.");
            var name = AssemblyName.GetAssemblyName(path);
            if (name.Name != "FlotsamMod" || ReleaseId.Read(path).CompareTo(version) != 0)
                throw new InvalidDataException("Incorrect mod or version.");
        }

        [DataContract] private class Catalog { [DataMember] public Entry[] InstallationList { get; set; } }
        [DataContract] private class Entry
        {
            [DataMember] public string InstallLocation { get; set; }
            [DataMember] public string AppName { get; set; }
        }

        private static string Relaunch(string root, string exe)
        {
            // Ask Epic for a fresh launch. Never copy login tickets from the old command line.
            string catalog = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                "Epic", "UnrealEngineLauncher", "LauncherInstalled.dat");
            if (File.Exists(catalog))
            {
                try
                {
                    using (var f = File.OpenRead(catalog))
                    {
                        var data = (Catalog)new DataContractJsonSerializer(typeof(Catalog)).ReadObject(f);
                        foreach (var entry in data.InstallationList)
                        {
                            if (string.IsNullOrEmpty(entry.AppName) ||
                                !string.Equals(entry.InstallLocation?.TrimEnd('\\','/'), root, StringComparison.OrdinalIgnoreCase)) continue;
                            Process.Start(new ProcessStartInfo("com.epicgames.launcher://apps/" +
                                Uri.EscapeDataString(entry.AppName) + "?action=launch&silent=true") { UseShellExecute = true });
                            return "Epic";
                        }
                    }
                }
                catch (Exception) { /* No working Epic protocol. Try the local executable. */ }
            }
            Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = root, UseShellExecute = false });
            return "Direct";
        }
    }
}
