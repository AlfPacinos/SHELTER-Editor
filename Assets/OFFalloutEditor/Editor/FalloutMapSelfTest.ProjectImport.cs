using System;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    public static partial class FalloutMapSelfTest
    {
        /// <summary>Open project with a mod, a project inside a folder, and an empty folder.</summary>
        private static void TestOpeningMods(EditorHand hand)
        {
            string root = Path.Combine(Path.GetTempPath(), "of_project_open"), mod = Path.Combine(root, "Rising"), nothing = Path.Combine(root, "Empty"), box = Path.Combine(root, "Box");
            if (Directory.Exists(root)) Directory.Delete(root, true);
            try
            {
                WriteTestText(Path.Combine(mod, "art", "tiles", "x.frm"), "x");
                Directory.CreateDirectory(nothing);
                ProjectFile.Write(Path.Combine(box, "Mine"), "Mine", new[] { mod });
                string Title() { return hand.Get<string>("pendingModalTitle"); }
                hand.Call("OpenProject", mod);
                bool offered = Title() == "What do you want to do with it?";
                hand.Get<Action<string>>("pendingModalPick")("Start a new project with this folder");
                string sources = string.Join(";", hand.Get<System.Collections.Generic.List<string>>("newProjectSources"));
                Check(offered && hand.Get<bool>("projectNew") && GameFileSystem.SameFolder(sources, mod) && hand.Get<string>("newProjectName") == "Rising project",
                    "Open project: a mod is offered as the source of a new project (" + sources + ", " + hand.Get<string>("newProjectName") + ")");
                // The mod Own has a folder of its own in the game Plain and is started with its master.dat.
                string plain = Path.Combine(root, "Plain"), own = Path.Combine(plain, "Own"), other = Path.Combine(root, "Other");
                foreach (string g in new[] { plain, other }) WriteTestDat(Path.Combine(g, "master.dat"), "maps/a.map", "GAME");
                WriteTestText(Path.Combine(own, "mods", "mods_order.txt"), "x");
                bool Same(string[] now, params string[] want) { return ProjectOrder.Repaired(now).SequenceEqual(want); }
                Check(Same(new[] { plain, own }, own, plain) && Same(new[] { own, plain }, own, plain)
                    && Same(new[] { other, own }, other, own) && Same(new[] { other, mod }, mod, other)
                    && Same(new[] { mod, own, plain }, mod, own, plain) && Same(new[] { plain, other }, plain, other), "Project sources: a mod goes above its own game, and everything else keeps its place");
                hand.Call("OpenProject", box);
                bool which = Title() == "Which project?";
                hand.Call("OpenProject", nothing);
                Check(which && Title() == "Not a project", "Open project: finds projects in the chosen folder, and says when there is none");
            }
            finally { Directory.Delete(root, true); }
        }

        /// <summary>The empty list of dialogues of a new project fills when the import is clicked there.</summary>
        private static void TestStoryImport(string source, string note)
        {
            string project = Path.Combine(Path.GetTempPath(), "of_story_import");
            if (Directory.Exists(project)) Directory.Delete(project, true);
            ProjectFile.Write(project, "Story", new[] { source });
            GameFileSystem fs = GameFileSystem.OpenProject(project, ProjectFile.ReadSources(project));
            try
            {
                using (var hand = new EditorHand(FalloutMap.CreateNew("P.MAP", FalloutGame.Fallout2), null, null))
                {
                    int Listed() { return hand.Get<System.Collections.IList>("gameDialogues").Count; }
                    hand.Set("gameFs", fs);
                    hand.Set("designerOpen", true);
                    hand.Call("OpenGameDialogues");
                    int before = Listed();
                    hand.Call("AskImportAll", source);
                    hand.Get<Action>("pendingModalYes")();
                    int after = Listed(), quests = hand.Get<QuestBook>("questBook").Quests.Count;
                    Check(before == 0 && after > 100 && quests > 50,
                        "Project import: the empty list of dialogues fills after the import (" + note + ": " + after + " dialogues, " + quests + " quests)");
                    hand.Set("gameFs", null);
                }
            }
            finally { fs.Dispose(); Directory.Delete(project, true); }
        }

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
                TestOpeningMods(hand);
                TestStoryImport(Environment.GetEnvironmentVariable("OF_FALLOUT_GAME") ?? "D:/Games/Fallout 2", "Fallout 2");
                hand.Call("OpenProjects", true);
                bool make = hand.Get<bool>("projectsOpen") && hand.Get<bool>("projectNew");
                hand.Call("OpenProjects", false);
                Check(make && hand.Get<bool>("projectsOpen") && !hand.Get<bool>("projectNew"), "Projects: Start a new project and Open project show two different screens");
            }
        }
    }
}
