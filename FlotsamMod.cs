using System;
using System.Reflection;
using MelonLoader;
using MelonLoader.InternalUtils;

// MelonInfoAttribute uses SemVer. Keep the fourth number in the DLL's
// assembly and file versions, including zero, so Windows identifies hotfixes.
[assembly: MelonInfo(typeof(FlotsamMod.Diagnostics), "Flotsam Mod", "0.0.1",
    "Smario9000", "https://github.com/Smario9000/Flotsam-Mod/releases")]

namespace FlotsamMod
{
    public sealed class Diagnostics : MelonMod
    {
        public override void OnLateInitializeMelon()
        {
            // MelonLoader v0.7.3, InternalUtils/UnityInformationHandler.cs reads
            // Unity's player metadata. Don't guess the publisher's exact casing.
            if (!string.Equals(UnityInformationHandler.GameName, "Flotsam",
                               StringComparison.OrdinalIgnoreCase)) return;

            LoggerInstance.Msg("Mod " + typeof(Diagnostics).Assembly.GetName().Version +
                " | Flotsam " + UnityInformationHandler.GameVersion);

            // Wait for Unity startup, then inspect already loaded metadata only.
            // No save access, class instantiation, or recurring per-frame scan.
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (assembly.GetName().Name != "Assembly-CSharp") continue;
                Type[] types;
                try { types = assembly.GetTypes(); }
                catch (ReflectionTypeLoadException ex)
                {
                    // Missing dependencies can leave holes. Keep the readable names.
                    types = ex.Types;
                    LoggerInstance.Warning("Partial scan. Some types could not load.");
                }
                catch (Exception ex)
                {
                    LoggerInstance.Warning("Scan unavailable. " + ex.GetType().Name);
                    return;
                }

                int matches = 0;
                foreach (Type type in types)
                {
                    if (type == null || !IsCandidate(type.FullName)) continue;
                    // Keep the ship's log afloat even if a build has hundreds of hits.
                    if (++matches <= 30) LoggerInstance.Msg("Candidate " + type.FullName);
                }
                LoggerInstance.Msg("Assembly-CSharp weather candidates = " + matches +
                    " (first 30 shown). Names alone cannot confirm active weather.");
                return;
            }
            LoggerInstance.Warning("Assembly-CSharp unavailable. Weather scan skipped.");
        }

        // Zone names from Pajama Llama's Steam 1.1.0 announcement, post
        // 1852363463725159. These are search terms, not verified game API names.
        // Bare 'rain' would also match 'terrain' and 'training'.
        internal static bool IsCandidate(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string key = name.Replace("_", "").ToLowerInvariant();
            return key.Contains("weather") || key.Contains("freezingwind") ||
                   key.Contains("coldfog") || key.Contains("heavyrain") ||
                   key.Contains("tropicalrain") || key.Contains("heatwave");
        }
    }
}
