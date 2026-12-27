using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Maps from the game's archives only. A loose map in data\maps can be the user's own, so nothing is learned from those.
    /// A big mod brings its own version of most maps; the original one is still in master.dat, so every version is listed.
    /// </summary>
    public sealed partial class GameFileSystem
    {
        public IEnumerable<(string name, byte[] data)> EveryArchiveMap(Func<string, bool> wanted = null)
        {
            foreach (IArchive archive in archives.Where(ArchiveAllowsMaps))
                foreach (string key in archive.Keys.Where(k => k.StartsWith("maps/", StringComparison.Ordinal) && k.EndsWith(".map", StringComparison.Ordinal) && k.IndexOf('/', 5) < 0).OrderBy(k => k, StringComparer.Ordinal))
                {
                    if (wanted != null && !wanted(key.Substring(5))) continue;
                    byte[] data;
                    // One damaged map in a mod must not stop the others.
                    try { data = archive.Read(key); } catch (Exception) { continue; }
                    if (data != null) yield return (key.Substring(5), data);
                }
        }
    }
}
