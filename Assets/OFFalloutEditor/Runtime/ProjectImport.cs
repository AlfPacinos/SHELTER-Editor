using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Copies all dialogues and quests of one source into a project. Files the project has already stay as they are.</summary>
    public sealed class ProjectImport
    {
        private const string DialogFolder = "text/english/dialog/";
        /// <summary>These belong together: the list points into the texts by number.</summary>
        private static readonly string[] QuestFiles = { "data/quests.txt", "text/english/game/quests.msg", "data/quests.stages" };

        public readonly string Source;
        public readonly List<string> Dialogues = new List<string>();
        public readonly List<string> Quests = new List<string>();
        public int KeptDialogues;
        public bool KeptQuests;
        private readonly string target;

        public int Count { get { return Dialogues.Count + Quests.Count; } }

        /// <summary>Looks what there is to copy. Writes nothing.</summary>
        public ProjectImport(string source, string projectData)
        {
            Source = source;
            target = projectData;
            using (GameFileSystem fs = OpenSource(source))
            {
                foreach (string name in fs.ListDialogueNames())
                {
                    string rel = DialogFolder + name.ToLowerInvariant();
                    if (File.Exists(PathOf(rel))) KeptDialogues++;
                    else Dialogues.Add(rel);
                }
                List<string> has = QuestFiles.Where(fs.FileExists).ToList();
                KeptQuests = has.Count > 0 && QuestFiles.Any(q => File.Exists(PathOf(q)));
                if (!KeptQuests) Quests.AddRange(has);
            }
        }

        private static GameFileSystem OpenSource(string source)
        {
            return GameFolder.Holds(source) ? GameFileSystem.Open(source) : GameFileSystem.OnlyMod(source);
        }

        private string PathOf(string rel) { return Path.Combine(target, rel.Replace('/', Path.DirectorySeparatorChar)); }

        /// <summary>Copies all files, or none when one of them fails.</summary>
        public void Copy()
        {
            var made = new List<string>();
            try
            {
                using (GameFileSystem fs = OpenSource(Source))
                    foreach (string rel in Dialogues.Concat(Quests))
                    {
                        byte[] data = fs.ReadFile(rel);
                        if (data == null) throw new IOException("Could not read " + rel + " of the source.");
                        string path = PathOf(rel);
                        Directory.CreateDirectory(Path.GetDirectoryName(path));
                        using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
                        {
                            made.Add(path);
                            file.Write(data, 0, data.Length);
                        }
                    }
            }
            catch (Exception)
            {
                foreach (string path in made) try { File.Delete(path); } catch (IOException) { }
                throw;
            }
        }
    }
}
