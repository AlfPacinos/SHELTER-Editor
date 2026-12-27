using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    public sealed partial class GameFileSystem
    {
        public static GameFileSystem OpenProject(string projectFolder, IEnumerable<string> sources, IEnumerable<string> disabledSources = null, IDictionary<string, string> filters = null)
        {
            if (string.IsNullOrEmpty(projectFolder)) throw new DirectoryNotFoundException("The project folder is empty.");
            string full = Path.GetFullPath(projectFolder).TrimEnd('\\', '/');
            if (!Directory.Exists(full)) Directory.CreateDirectory(full);
            Directory.CreateDirectory(Path.Combine(full, "data"));
            Directory.CreateDirectory(Path.Combine(full, "data", "maps"));

            var vfs = new GameFileSystem();
            vfs.GameRoot = full;
            vfs.projectMode = true;

            // The project's own files come first, so writes and edits are seen.
            vfs.AddLooseDir(Path.Combine(full, "data"));
            vfs.AddLooseDir(full);

            var allRequested = new List<string>();
            if (sources != null) allRequested.AddRange(sources);
            if (disabledSources != null) allRequested.AddRange(disabledSources);
            foreach (string src in allRequested)
                if (!string.IsNullOrWhiteSpace(src) && !Directory.Exists(src) && !vfs.MissingSources.Contains(src.Trim()))
                    vfs.MissingSources.Add(src.Trim());

            var sourceList = (sources ?? Enumerable.Empty<string>()).Where(s => !string.IsNullOrWhiteSpace(s) && Directory.Exists(s)).ToList();
            bool primary = true;
            foreach (string src in sourceList)
            {
                string filter = null;
                if (filters != null) filters.TryGetValue(src, out filter);
                vfs.AddGameInstall(src, primary, filter);
                primary = false;
            }

            if (sourceList.Count == 0)
            {
                vfs.IsFallout1 = true;
            }

            int count = sourceList.Count;
            int missing = vfs.MissingSources.Count;
            vfs.ArchiveSummary = count + " source(s)" + (missing > 0 ? " (" + missing + " missing)" : "") + (vfs.ModNames.Count > 0 ? " + " + vfs.ModNames.Count + " mod(s)" : "");
            return vfs;
        }
    }
}