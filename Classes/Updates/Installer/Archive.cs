using System;
using System.IO;
using System.Linq;
using System.Reflection;

namespace FlotsamModInstaller
{
    internal static class Archive
    {
        // Always inspect the outgoing assembly. The offered tag belongs to
        // tomorrow's boat, and a backup named after it is a nasty surprise.
        internal static string Save(string source, string updates)
        {
            var old = AssemblyName.GetAssemblyName(source);
            if (old.Name != "FlotsamMod") throw new InvalidDataException("Unexpected backup assembly.");
            var dir = Directory.CreateDirectory(Path.Combine(updates, "Backups")).FullName;
            var stem = Path.Combine(dir, "FlotsamMod-" + ReleaseId.Read(source));
            var bytes = File.ReadAllBytes(source);
            for (int i = 0; ; i++)
            {
                var path = stem + (i == 0 ? "" : "-" + i) + ".dll";
                if (File.Exists(path))
                {
                    if (bytes.SequenceEqual(File.ReadAllBytes(path))) return path;
                    continue;
                }
                // Never replace an archive, even after a downgrade and retry.
                File.Copy(source, path, false);
                if (!bytes.SequenceEqual(File.ReadAllBytes(path)))
                    throw new IOException("Backup verification failed. Update cancelled.");
                return path;
            }
        }
    }
}
