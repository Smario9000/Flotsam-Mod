using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;

namespace FlotsamModInstaller
{
    // Shared by the in-game checker and the out-of-process installer. A hotfix
    // belongs to its base version. Compare numbers so hotfix-10 follows hotfix-9.
    internal sealed class ReleaseId : IComparable<ReleaseId>
    {
        private readonly Version number;
        private readonly int fix;
        private ReleaseId(Version number, int fix) { this.number = number; this.fix = fix; }

        internal static bool TryParse(string text, out ReleaseId result)
        {
            result = null;
            var match = Regex.Match(text ?? "", @"\A([0-9]+(?:\.[0-9]+){3})(?:_hotfix-([1-9][0-9]*))?\z");
            int suffix = 0;
            if (!match.Success || !Version.TryParse(match.Groups[1].Value, out var value) ||
                (match.Groups[2].Success && !int.TryParse(match.Groups[2].Value, out suffix))) return false;
            var parsed = new ReleaseId(value, suffix);
            if (parsed.ToString() != text) return false;
            result = parsed;
            return true;
        }

        internal static ReleaseId Parse(string text)
        {
            if (!TryParse(text, out var parsed)) throw new InvalidDataException("Invalid mod release name.");
            return parsed;
        }

        internal static ReleaseId Read(string path)
        {
            var assembly = AssemblyName.GetAssemblyName(path);
            if (assembly.Name != "FlotsamMod") throw new InvalidDataException("Wrong mod assembly.");
            var product = FileVersionInfo.GetVersionInfo(path).ProductVersion;
            // Early builds have only numeric metadata or an appended commit hash.
            if (string.IsNullOrEmpty(product)) return new ReleaseId(assembly.Version, 0);
            var release = Parse(product.Split('+')[0]);
            if (release.number != assembly.Version)
                throw new InvalidDataException("Mod product and assembly versions disagree.");
            return release;
        }

        public int CompareTo(ReleaseId other)
        {
            int order = number.CompareTo(other.number);
            return order != 0 ? order : fix.CompareTo(other.fix);
        }

        public override string ToString() => number + (fix == 0 ? "" : "_hotfix-" + fix);
    }
}
