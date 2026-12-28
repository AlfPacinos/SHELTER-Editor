using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>The games a project takes its files from. They are only read: nothing is ever written into them.</summary>
    public sealed partial class GameFileSystem
    {
        private readonly List<(string Root, string Filter)> sourceGames = new List<(string Root, string Filter)>();
        /// <summary>For each folder or archive, the number of the game it belongs to.</summary>
        private readonly Dictionary<IFileSource, int> gameOfSource = new Dictionary<IFileSource, int>();

        public bool IsProject { get { return projectMode; } }

        /// <summary>The source game that holds this file; null for the project's own files and for any other place.</summary>
        public string SourceOf(string path)
        {
            if (string.IsNullOrEmpty(path) || !projectMode || ModPackage.Inside(path, GameRoot)) return null;
            return sourceGames.Select(g => g.Root).FirstOrDefault(root => ModPackage.Inside(path, root));
        }

        /// <summary>A project takes quests and dialogues from its own folder only, and from each source only what is ticked.</summary>
        private bool Allows(IFileSource source, string relative)
        {
            return !(ProjectOnly(relative) && !IsProjectSource(source)) && SourceAllows(source, relative);
        }

        private bool Gives(IFileSource source, string relative) { return Allows(source, relative) && source.Has(relative); }

        /// <summary>Where music lies: music is read from folders of the game, not from its archives.</summary>
        public List<string> MusicFolders()
        {
            List<string> all = MapMusic.Folders(GameRoot);
            if (GameUnder != null) all.AddRange(MapMusic.Folders(GameUnder));
            foreach (var game in sourceGames.Where(g => CategoryAllowed(g.Filter, "sound/music/x.acm"))) all.AddRange(MapMusic.Folders(game.Root));
            return all;
        }

        /// <summary>The files that more than one game brings. A game's own patches and mods are not a conflict.</summary>
        public string GetSourceConflictReport()
        {
            var from = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
            foreach (IFileSource source in sources)
            {
                if (!gameOfSource.TryGetValue(source, out int game)) game = -1; // The project itself.
                IEnumerable<string> names;
                if (source is LooseSource loose)
                {
                    // The whole folder of a game holds saved games and programs as well: only its data counts.
                    if (SameFolder(loose.Dir, game < 0 ? GameRoot : sourceGames[game].Root)) continue;
                    names = Directory.GetFiles(loose.Dir, "*", SearchOption.AllDirectories).Select(f => f.Substring(loose.Dir.Length));
                }
                else names = ((ArchiveSource)source).Archive.Keys;
                foreach (string rel in names.Select(n => n.Replace('\\', '/').TrimStart('/')).Where(n => n.Length > 0 && Allows(source, n)))
                {
                    if (!from.TryGetValue(rel, out List<int> games)) from[rel] = games = new List<int>();
                    if (!games.Contains(game)) games.Add(game);
                }
            }
            List<string> twice = from.Where(p => p.Value.Count > 1).Select(p => p.Key).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
            if (twice.Count == 0) return "No files are provided by more than one source.";
            var lines = new List<string> { twice.Count + " file(s) are provided by more than one source. The first source wins." };
            string Name(int game) { return game < 0 ? "this project" : sourceGames[game].Root; }
            lines.AddRange(twice.Take(50).Select(n => n + "  <-  " + string.Join(", ", from[n].Select(Name).ToArray())));
            if (twice.Count > 50) lines.Add("... and " + (twice.Count - 50) + " more.");
            return string.Join("\n", lines.ToArray());
        }
    }
}
