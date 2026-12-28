using System;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    public static partial class FalloutMapSelfTest
    {
        /// <summary>Taking over all dialogues and quests of a source, and the two screens for projects.</summary>
        private static void TestProjectImport()
        {
            string root = Path.Combine(Path.GetTempPath(), "of_project_import");
            if (Directory.Exists(root)) Directory.Delete(root, true);
            string source = Path.Combine(root, "Mod"), project = Path.Combine(root, "Project"), data = Path.Combine(project, "data");
            string At(string rel) { return Path.Combine(data, rel.Replace('/', Path.DirectorySeparatorChar)); }
            string Read(string rel) { return File.Exists(At(rel)) ? File.ReadAllText(At(rel)) : "-"; }
            try
            {
                foreach (string rel in new[] { "text/english/dialog/one.msg", "text/english/dialog/two.msg", "text/english/dialog/zed.msg",
                    "text/english/game/quests.msg", "data/quests.txt", "maps/town.map" }) WriteTestText(Path.Combine(source, "data", rel), "MOD");
                WriteTestText(At("text/english/dialog/two.msg"), "MINE");
                ProjectFile.Write(project, "Project", new[] { source });
                var import = new ProjectImport(source, data);
                Check(import.Dialogues.Count == 2 && import.KeptDialogues == 1 && import.Quests.Count == 2 && !import.KeptQuests && Read("text/english/dialog/one.msg") == "-",
                    "Project import: counts what is new and writes nothing before it is told to");

                Directory.CreateDirectory(At("text/english/dialog/zed.msg"));
                bool failed = false;
                try { import.Copy(); } catch (Exception) { failed = true; }
                Check(failed && Read("text/english/dialog/one.msg") == "-" && Read("data/quests.txt") == "-" && Read("text/english/dialog/two.msg") == "MINE",
                    "Project import: when one file fails, nothing stays behind");
                Directory.Delete(At("text/english/dialog/zed.msg"));

                new ProjectImport(source, data).Copy();
                using (GameFileSystem fs = GameFileSystem.OpenProject(project, ProjectFile.ReadSources(project)))
                    Check(fs.ListDialogueNames().Count == 3 && fs.FileExists("data/quests.txt") && Read("text/english/dialog/one.msg") == "MOD"
                        && Read("text/english/dialog/two.msg") == "MINE" && Read("maps/town.map") == "-",
                        "Project import: the project has all dialogues and the quests, its own ones stay, and maps are not copied");
                var again = new ProjectImport(source, data);
                Check(again.Count == 0 && again.KeptDialogues == 3 && again.KeptQuests, "Project import: a second time there is nothing to do");
                File.Delete(At("data/quests.txt"));
                Check(new ProjectImport(source, data).Quests.Count == 0, "Project import: quests are never mixed with those of the project");
            }
            finally { Directory.Delete(root, true); }

            using (var hand = new EditorHand(FalloutMap.CreateNew("P.MAP", FalloutGame.Fallout2), null, null))
            {
                hand.Call("OpenProjects", true);
                bool make = hand.Get<bool>("projectsOpen") && hand.Get<bool>("projectNew");
                hand.Call("OpenProjects", false);
                Check(make && hand.Get<bool>("projectsOpen") && !hand.Get<bool>("projectNew"), "Projects: Start a new project and Open project show two different screens");
            }
        }
    }
}
