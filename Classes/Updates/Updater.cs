using System;
using FlotsamModInstaller;
using System.Collections;
using System.IO;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using HarmonyLib;
using MelonLoader.Utils;
using UnityEngine;
using Process = System.Diagnostics.Process;

namespace FlotsamMod
{
    internal static class Updater
    {
        private const string Repo = "Smario9000/Flotsam-Mod";
        private const string Api = "https://api.github.com/repos/" + Repo + "/releases?per_page=100";
        private const string Download = "https://github.com/" + Repo + "/releases/download/";
        private static readonly ReleaseId Installed = ReleaseId.Parse(Main.ReleaseName);

        [DataContract] internal class Release
        {
            [DataMember] public string tag_name { get; set; }
            [DataMember] public bool draft { get; set; }
            [DataMember] public bool prerelease { get; set; }
            [DataMember] public Asset[] assets { get; set; }
        }
        [DataContract] internal class Asset
        {
            [DataMember] public string name { get; set; }
            [DataMember] public string browser_download_url { get; set; }
            [DataMember] public string digest { get; set; }
            [DataMember] public long size { get; set; }
            internal ReleaseId Version;
            internal bool Preview;
        }

        // All early builds are marked as previews, so /releases/latest misses them.
        // Compare the product version including any hotfix suffix. MelonInfo omits the hotfix number.
        internal static Asset Select(byte[] json, ReleaseId installed)
        {
            Asset best = null;
            using (var stream = new MemoryStream(json))
            {
                var releases = (Release[])new DataContractJsonSerializer(typeof(Release[])).ReadObject(stream);
                foreach (var release in releases)
                {
                    if (release == null || release.draft || release.assets == null ||
                        !(release.tag_name ?? "").StartsWith("v", StringComparison.Ordinal) ||
                        !ReleaseId.TryParse(release.tag_name.Substring(1), out var v) ||
                        v.CompareTo(installed) <= 0 || (best != null && v.CompareTo(best.Version) <= 0)) continue;
                    foreach (var asset in release.assets)
                    {
                        if (asset == null || asset.name != "FlotsamMod.dll" ||
                            asset.browser_download_url != Download + release.tag_name + "/FlotsamMod.dll" ||
                            asset.size <= 0 || asset.size > 16777216 ||
                            !Regex.IsMatch(asset.digest ?? "", @"\Asha256:[0-9a-fA-F]{64}\z")) continue;
                        asset.Version = v;
                        asset.Preview = release.prerelease;
                        best = asset;
                        break;
                    }
                }
            }
            return best;
        }

        private static byte[] Get(string address, long limit)
        {
            var uri = new Uri(address);
            for (int hop = 0; hop < 5; hop++)
            {
                if (uri.Scheme != "https" || !uri.IsDefaultPort ||
                    (uri.Host != "api.github.com" && uri.Host != "github.com" &&
                     uri.Host != "release-assets.githubusercontent.com" && uri.Host != "objects.githubusercontent.com"))
                    throw new InvalidDataException("Unexpected release host.");
                var request = (HttpWebRequest)WebRequest.Create(uri);
                request.UserAgent = "FlotsamMod/" + Installed;
                request.Timeout = request.ReadWriteTimeout = 15000;
                request.AllowAutoRedirect = false;
                using (var response = (HttpWebResponse)request.GetResponse())
                {
                    if ((int)response.StatusCode >= 300 && (int)response.StatusCode < 400)
                    {
                        uri = new Uri(uri, response.Headers["Location"]);
                        continue;
                    }
                    if (response.StatusCode != HttpStatusCode.OK || response.ContentLength > limit)
                        throw new InvalidDataException("Unexpected GitHub response.");
                    using (var input = response.GetResponseStream())
                    using (var output = new MemoryStream())
                    {
                        var buffer = new byte[16384];
                        int n;
                        while ((n = input.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            if (output.Length + n > limit) throw new InvalidDataException("Download too large.");
                            output.Write(buffer, 0, n);
                        }
                        return output.ToArray();
                    }
                }
            }
            throw new InvalidDataException("Too many redirects.");
        }

        internal static void Verify(byte[] bytes, Asset asset)
        {
            using (var sha = SHA256.Create())
            {
                string hash = BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "");
                if (asset.size != bytes.Length || !hash.Equals(asset.digest.Substring(7), StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("GitHub download checksum mismatch.");
            }
        }

        private const string InstallerName = "FlotsamMod.Installer.exe";
        private static string retryData;
        private static DateTime retryAt;
        private static int retries;

        private static string PrepareFolders(string data, Action<string> report)
        {
            var root = Path.Combine(data, "FlotsamMod", "Updates");
            var dir = Path.Combine(root, "Updater");
            foreach (string path in new[] { root, Path.Combine(root, "Backups"), dir })
            {
                if (Directory.Exists(path)) continue;
                Directory.CreateDirectory(path);
                report?.Invoke("Created " + path);
            }
            return dir;
        }

        private static FileStream LockFolder(string dir) =>
            File.Open(Path.Combine(dir, "active.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);

        // Caller owns active.lock. The bundled copy works offline. Only replace
        // the helper, never archived DLLs or a restart handshake.
        private static string EnsureInstaller(string dir)
        {
            using (var resource = typeof(Updater).Assembly.GetManifestResourceStream(InstallerName))
            using (var buffer = new MemoryStream())
            {
                if (resource == null) throw new InvalidDataException("Missing embedded installer.");
                resource.CopyTo(buffer);
                var expected = buffer.ToArray();
                string path = Path.Combine(dir, InstallerName);
                bool exists = File.Exists(path);
                if (exists && new FileInfo(path).Length == expected.Length &&
                    System.Linq.Enumerable.SequenceEqual(expected, File.ReadAllBytes(path)))
                    return "Updater verified. Installer unchanged.";

                string temp = path + ".tmp";
                File.WriteAllBytes(temp, expected);
                if (exists) File.Replace(temp, path, null);
                else File.Move(temp, path);
                return (exists ? "Repaired " : "Created ") + InstallerName;
            }
        }

        internal static void RepairStartup(string data)
        {
            retryData = null;
            try
            {
                var dir = PrepareFolders(data, message => ConsoleInfo.Info("Update", message));
                FileStream guard;
                try { guard = LockFolder(dir); }
                catch (IOException e) when ((e.HResult & 65535) == 32 || (e.HResult & 65535) == 33 ||
                                             (e.HResult & 65535) == 11)
                {
                    // The installer waits for ConfirmStartup. Never block that
                    // acknowledgment by waiting for its lock on the main thread.
                    if (++retries > 10) throw;
                    if (retries == 1) ConsoleInfo.Info("Update", "Updater busy. Retrying after restart.");
                    retryAt = DateTime.UtcNow.AddSeconds(2);
                    retryData = data;
                    return;
                }
                retries = 0;
                using (guard) ConsoleInfo.Info("Update", EnsureInstaller(dir));
            }
            catch (Exception e)
            {
                MelonLoader.MelonLogger.Warning("[Update] Startup repair failed. " + e.Message);
            }
        }

        private static string Stage(Asset asset, string data)
        {
            var bytes = Get(asset.browser_download_url, asset.size);
            Verify(bytes, asset);
            var dir = PrepareFolders(data, null);
            using (LockFolder(dir))
            {
                foreach (var flag in new[]{"ready","install","pending","loaded"})
                    File.Delete(Path.Combine(dir,flag));
                var path = Path.Combine(dir, "FlotsamMod.download");
                File.WriteAllBytes(path, bytes);
                if (ReleaseId.Read(path).CompareTo(asset.Version) != 0)
                    throw new InvalidDataException("The DLL does not match its release tag.");
                EnsureInstaller(dir);
            }
            return dir;
        }

        // Only the new mod can acknowledge a replacement. A window appearing
        // is insufficient since vanilla Flotsam can also reach the main menu.
        internal static void ConfirmStartup(string data)
        {
            try
            {
                var path = Path.Combine(data, "FlotsamMod", "Updates");
                if (!Directory.Exists(path) || !Directory.Exists(Saves.Root)) return;
                foreach (var dir in Directory.GetDirectories(path))
                {
                    var request = Path.Combine(dir, "pending");
                    // The old installer can still be running on the first
                    // launch of .11. Preserve its handshake and archive now.
                    if (Guid.TryParseExact(Path.GetFileName(dir),"N",out _) &&
                        (File.GetAttributes(dir) & FileAttributes.ReparsePoint) == 0)
                    {
                        try { Migrate(dir,path); }
                        catch (Exception e) { MelonLoader.MelonLogger.Warning("Old update retained. " + e.Message); }
                    }
                    if (File.Exists(request) && File.ReadAllText(request) == Installed.ToString() &&
                        DateTime.UtcNow - File.GetLastWriteTimeUtc(request) < TimeSpan.FromMinutes(4))
                        File.WriteAllText(Path.Combine(dir, "loaded"), Installed.ToString());
                }
            }
            catch (Exception e) { MelonLoader.MelonLogger.Warning("Cannot confirm restart. " + e.Message); }
        }

        private static void Migrate(string dir,string updates)
        {
            var previous = Path.Combine(dir,"FlotsamMod.previous");
            if (!File.Exists(previous) || !File.Exists(Path.Combine(dir,"FlotsamMod.Installer.exe"))) return;
            FlotsamModInstaller.Archive.Save(previous,updates);
            if (File.Exists(Path.Combine(dir,"pending"))) return;
            // .5 and .6 predate startup acknowledgement. Only retire their
            // completed install directories after the helper has exited.
            if (!File.Exists(Path.Combine(dir,"loaded")) &&
                !(File.Exists(Path.Combine(dir,"install")) && File.Exists(Path.Combine(dir,"ready")) &&
                  !File.Exists(Path.Combine(dir,"restart.log")))) return;
            var known = new[]{"FlotsamMod.previous","FlotsamMod.Installer.exe","restart.log","ready","install","loaded"};
            foreach (string entry in Directory.GetFileSystemEntries(dir))
                if (Array.IndexOf(known, Path.GetFileName(entry)) < 0) return;
            File.Delete(Path.Combine(dir,"FlotsamMod.Installer.exe"));
            foreach (string name in known) File.Delete(Path.Combine(dir,name));
            Directory.Delete(dir,false);
        }

        private static Action<string> log;
        private static Task<Asset> check;
        private static Task<string> download;
        private static Asset offer;
        private static Behaviour menu, consentMenu;
        private static PropertyInfo loading;
        private static MethodInfo quit;
        private static Process helper;
        private static string folder;
        private static DateTime deadline;
        private static bool failed, quitting;

        internal static void Start(Assembly game, Action<string> logger)
        {
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) return;
            log = logger;
            var type = game.GetType("MainMenu", true);
            loading = game.GetType("LoadingScreen", true).GetProperty("IsLoading");
            quit = AccessTools.DeclaredMethod(game.GetType("GameManager", true), "QuitToDesktop");
            if (loading == null || quit == null) throw new MissingMemberException("Main menu API changed.");
            var h = new HarmonyLib.Harmony("Smario9000.FlotsamMod.Updates");
            h.Patch(AccessTools.DeclaredMethod(type, "Start"), postfix: new HarmonyMethod(typeof(Updater), nameof(WrapStart)));
            foreach (var method in new[] { "OnGameStart", "OnDestroy" })
                h.Patch(AccessTools.DeclaredMethod(type, method), prefix: new HarmonyMethod(typeof(Updater), nameof(Leave)));
            // Start runs once for each newly loaded MainMenu, including
            // Return to Menu. Wait for its coroutine before querying GitHub.
        }

        private static void Refresh()
        {
            offer = null;
            failed = false;
            check = Task.Run(() =>
            {
                var latest = Select(Get(Api, 4194304), ReleaseId.Parse("0.0.0.0"));
                if (latest == null) throw new InvalidDataException("No verifiable releases.");
                return latest.Version.CompareTo(Installed) > 0 ? latest : null;
            });
        }

        // MainMenu.Start is a coroutine. A normal postfix would run before
        // settings load. Wait for its final yield and the loading overlay.
        private static void WrapStart(Behaviour __instance, ref IEnumerator __result)
            => __result = AfterStart(__instance, __result);

        private static IEnumerator AfterStart(Behaviour instance, IEnumerator original)
        {
            while (original.MoveNext()) yield return original.Current;
            if (instance)
            {
                menu = instance;
                Refresh();
            }
        }

        private static void Leave(Behaviour __instance)
        {
            if (ReferenceEquals(menu, __instance))
            {
                menu = null;
                offer = null;
                // Observe an abandoned request without applying stale results.
                check?.ContinueWith(t => { _ = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
                check = null;
            }
            if (ReferenceEquals(consentMenu, __instance)) consentMenu = null;
        }

        private static bool Visible() => menu && menu.isActiveAndEnabled && !(bool)loading.GetValue(null);

        internal static void Tick()
        {
            if (retryData != null && DateTime.UtcNow >= retryAt) RepairStartup(retryData);
            if (quitting) return;
            try
            {
                if (check != null && check.IsCompleted)
                {
                    var finished = check;
                    check = null;
                    offer = finished.GetAwaiter().GetResult();
                    log(offer == null ? "No newer eligible GitHub release." : "Update available: " + offer.Version);
                }
                if (download != null && download.IsCompleted)
                {
                    var finished = download;
                    download = null;
                    folder = finished.GetAwaiter().GetResult();
                    if (ReferenceEquals(consentMenu, null) || !ReferenceEquals(menu, consentMenu) || !Visible()) return;
                    var start = new System.Diagnostics.ProcessStartInfo(Path.Combine(folder, "FlotsamMod.Installer.exe"),
                        Process.GetCurrentProcess().Id + " " + offer.Version + " " + offer.digest.Substring(7))
                        { UseShellExecute = false, WorkingDirectory = folder };
                    start.EnvironmentVariables.Remove("MELONLOADER_LOADED");
                    helper = Process.Start(start);
                    deadline = DateTime.UtcNow.AddSeconds(20);
                }
                if (helper == null) return;
                if (helper.HasExited || DateTime.UtcNow > deadline) throw new IOException("Installer did not start.");
                if (!File.Exists(Path.Combine(folder, "ready"))) return;
                helper.Dispose();
                helper = null;
                // Never quit into an update if the player began a game meanwhile.
                if (ReferenceEquals(consentMenu, null) || !ReferenceEquals(menu, consentMenu) || !Visible()) return;
                File.WriteAllText(Path.Combine(folder, "install"), "confirmed");
                try { quit.Invoke(null, null); quitting = true; }
                catch { File.Delete(Path.Combine(folder, "install")); throw; }
            }
            catch (Exception error)
            {
                helper?.Dispose();
                helper = null;
                failed = true;
                MelonLoader.MelonLogger.Warning("Update unavailable. " + error.GetBaseException().Message);
            }
        }

        [DllImport("user32.dll")] private static extern IntPtr GetActiveWindow();
        [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int MessageBoxW(IntPtr owner, string text, string caption, uint flags);

        internal static void Draw()
        {
            if (quitting || !Visible()) return;
            float scale = Mathf.Clamp(Mathf.Min(Screen.width / 1920f, Screen.height / 1080f), .65f, 2f);
            var area = new Rect(Screen.width - 354 * scale, Screen.height * .68f, 326 * scale, 94 * scale);
            var style = new GUIStyle(GUI.skin.button) { fontSize = (int)(21 * scale), fontStyle = FontStyle.Bold };
            var busy = download != null || helper != null;
            if (offer == null)
            {
                var status = check != null ? "Checking for updates…" :
                    failed ? "Update check unavailable" : "You have the latest version";
                style.alignment = TextAnchor.MiddleCenter;
                style.fontSize = (int)(19 * scale);
                GUI.Box(area, "FlotsamMod " + Main.ReleaseName + "\n" + status, style);
                return;
            }
            var title = busy ? "Preparing update…" : failed ? "Retry download" : "Download update";
            var previous = GUI.backgroundColor;
            GUI.backgroundColor = new Color(.49f, .96f, .76f);
            bool clicked = GUI.Button(area, title + "\nFlotsamMod " + offer.Version, style);
            GUI.backgroundColor = previous;
            if (!clicked || busy) return;
            // Native modal owns input so a Yes click cannot also start a game.
            var question = "Do you want to install the latest version of FlotsamMod?\n\n" +
                Main.ReleaseName + " → " + offer.Version + (offer.Preview ? " (preview)" : "") +
                "\n\nFlotsam will close and restart after the download is verified.";
            if (MessageBoxW(GetActiveWindow(), question, "FlotsamMod update", 0x124) != 6) return;
            consentMenu = menu;
            failed = false;
            string data = MelonEnvironment.UserDataDirectory;
            var chosen = offer;
            download = Task.Run(() => Stage(chosen, data));
        }
    }
}
