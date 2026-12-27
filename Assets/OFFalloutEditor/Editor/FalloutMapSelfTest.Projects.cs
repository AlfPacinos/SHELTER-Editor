using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Projects with more than one source, quest notes and stages, and work on several selected objects.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestProjects(string game)
        {
            TestQuestNotes();
            TestRulerDistance();
            TestDialogueCopies();
            string root = Path.Combine(Path.GetTempPath(), "of_projects_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            try { TestProjectSources(root); TestSourcesAreSafe(root); }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
            if (!Directory.Exists(game)) { Lines.Add("SKIP: several selected objects, no game"); return; }
            using (GameFileSystem fs = GameFileSystem.Open(game)) TestSeveralObjects(ProtoDatabase.Load(fs), new GameArt(fs));
        }

        private static void TestQuestNotes()
        {
            var book = new QuestBook { QuestTexts = DialogueDocument.CreateNew("QUESTS.MSG") };
            var q = new Quest { Description = "Notes", DescriptionId = 901, Gvar = 7, Display = 1, Completed = 6, Failed = 5, StarterDialogue = "ACBOB" };
            q.Stages.Add(new QuestStage { Value = 3, Name = "Middle", Journal = "Half way." });
            q.Prerequisites.Add(4);
            q.Objectives.Add(new QuestObjective { Text = "Find\tthe key", DoneAt = 3 });
            q.Rewards.Add(new QuestReward { Xp = 100, Caps = 50, ItemPid = 127, ItemCount = 2, Gvar = 8, Amount = -3, Text = "Thanks" });
            book.Quests.Add(q);
            var back = new QuestBook { QuestTexts = DialogueDocument.CreateNew("QUESTS.MSG") };
            var r = new Quest { Description = "Notes", DescriptionId = 901, Gvar = 7, Display = 1, Completed = 6 };
            back.Quests.Add(r);
            back.ReadStages(book.WriteStages());
            QuestReward w = r.Rewards.Count == 1 ? r.Rewards[0] : new QuestReward();
            Check(r.Failed == 5 && r.StarterDialogue == "ACBOB" && r.Prerequisites.SequenceEqual(new[] { 4 }) && r.Stages.Count == 1
                && r.Stages[0].Journal == "Half way." && r.Objectives.Count == 1 && r.Objectives[0].Text == "Find the key" && r.Objectives[0].DoneAt == 3
                && w.Xp == 100 && w.Caps == 50 && w.ItemPid == 127 && w.ItemCount == 2 && w.Gvar == 8 && w.Amount == -3 && w.Text == "Thanks",
                "Quest notes: failed stage, starter, goals, rewards and prerequisites come back after saving");
            Check(back.WriteStages() == book.WriteStages(), "Quest notes: saving again writes the same file");

            var paths = new QuestPaths(null);
            var script = new ScriptFacts { Name = "bob" };
            foreach (int value in new[] { 0, 1, 2, 3, 6, 9 }) script.Sets.Add((7, value));
            script.Asks.Add((7, ">=", 4));
            paths.Scripts.Add(script);
            int added = paths.AddStages(back);
            Check(added == 2 && r.Stages.Select(s => s.Value).OrderBy(v => v).SequenceEqual(new[] { 2, 3, 4 }) && paths.AddStages(back) == 0,
                "Find stages names only new stages between shown and done (" + string.Join(",", r.Stages.Select(s => s.Value)) + ")");
        }

        /// <summary>The ruler against steps really walked from hex to hex.</summary>
        private static void TestRulerDistance()
        {
            MethodInfo ruler = typeof(FalloutMapPlayEditor).GetMethod("HexDistance", BindingFlags.Static | BindingFlags.NonPublic);
            int wrong = 0, seen = 0;
            foreach (int start in new[] { 100 * 200 + 100, 100 * 200 + 101 })
            {
                var steps = new Dictionary<int, int> { [start] = 0 };
                var queue = new Queue<int>();
                queue.Enqueue(start);
                while (queue.Count > 0)
                {
                    int at = queue.Dequeue();
                    if (steps[at] == 12) continue;
                    for (int d = 0; d < 6; d++)
                    {
                        int next = TestHexStep(at, d);
                        if (steps.ContainsKey(next)) continue;
                        steps[next] = steps[at] + 1;
                        queue.Enqueue(next);
                    }
                }
                foreach (KeyValuePair<int, int> hex in steps) { seen++; if ((int)ruler.Invoke(null, new object[] { start, hex.Key }) != hex.Value) wrong++; }
            }
            Check(seen > 900 && wrong == 0, "Ruler: the distance is the number of steps the game walks (" + seen + " hexes, " + wrong + " wrong)");
        }

        // The game's own table of steps: the first row for even columns, the second for odd ones.
        private static int TestHexStep(int tile, int direction)
        {
            int[] even = { -1, 199, 200, 201, 1, -200 }, odd = { -201, -1, 200, 1, -199, -200 };
            return tile + (tile % 200 % 2 == 0 ? even : odd)[direction];
        }

        private static void TestDialogueCopies()
        {
            MethodInfo copy = typeof(FalloutMapPlayEditor).GetMethod("CopyName", BindingFlags.Static | BindingFlags.NonPublic);
            string Of(string name) { return (string)copy.Invoke(null, new object[] { name }); }
            string[] names = { "BOB", "ACMYNOCX", "BOB2", "BOB9", "ABCDEFG9" };
            Check(names.All(n => Of(n).Length <= 8 && Of(n) != n && Of(n).Length > 0) && Of(Of("BOB")) != "BOB",
                "Duplicate dialogue: the copy gets a new name of up to 8 letters (" + string.Join(", ", names.Select(Of)) + ")");
        }

        private static void TestProjectSources(string root)
        {
            string a = Path.Combine(root, "A"), b = Path.Combine(root, "B"), project = Path.Combine(root, "My project");
            void Put(string folder, string rel, string text)
            {
                string path = Path.Combine(folder, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, text);
            }
            foreach (string source in new[] { a, b })
            {
                string mark = Path.GetFileName(source);
                Put(source, "master.dat/data/maps.txt", mark);
                Put(source, "data/sound/music/one.acm", mark);
                Put(source, "data/art/tiles/x.frm", mark);
                Put(source, "data/data/quests.txt", mark);
            }
            string Read(GameFileSystem fs, string rel) { byte[] d = fs.FileExists(rel) ? fs.ReadFile(rel) : null; return d == null ? "-" : Encoding.ASCII.GetString(d); }

            HashSet<string> allowed = ProjectFile.Allowed("");
            allowed.Clear();
            Check(ProjectFile.FilterText(allowed) == "none" && ProjectFile.Allowed("none").Count == 0 && ProjectFile.Allowed("").Count == 5
                && ProjectFile.FilterText(ProjectFile.Allowed("maps,art")) == "maps,art", "Project filters: no tick means nothing, all ticks mean everything");

            string plain, filtered;
            ProjectFile.Write(project, "My project", new[] { a, b });
            using (GameFileSystem fs = GameFileSystem.OpenProject(project, ProjectFile.ReadSources(project), null, ProjectFile.ReadFilters(project)))
            {
                plain = fs.Fingerprint();
                Check(Read(fs, "art/tiles/x.frm") == "A" && Read(fs, "data/quests.txt") == "-", "Project: the first source wins, and quests are the project's own");
                byte[] quests = fs.ReadFromSources("data/quests.txt");
                Put(project, "data/data/quests.txt", "mine");
                byte[] still = fs.ReadFromSources("data/quests.txt");
                Check(quests != null && Encoding.ASCII.GetString(quests) == "A" && Encoding.ASCII.GetString(still) == "A",
                    "Project: import reads the source, not the project's own file");
            }
            var filters = new Dictionary<string, string> { [a] = "art", [b] = "none" };
            ProjectFile.Write(project, "My project", new[] { a, b }, null, filters);
            using (GameFileSystem fs = GameFileSystem.OpenProject(project, ProjectFile.ReadSources(project), null, ProjectFile.ReadFilters(project)))
            {
                filtered = fs.Fingerprint();
                Check(Read(fs, "art/tiles/x.frm") == "A" && Read(fs, "sound/music/one.acm") == "-", "Project: a source gives only what is ticked");
            }
            Check(plain != filtered, "Project: other ticks make the learned data new");
            Check(ProjectFile.IsProjectFolder(project) && GameFileSystem.FindGameRootOf(Path.Combine(project, "data", "maps", "X.MAP")) == project,
                "Project: a map in the project belongs to the project");
        }

        private static void TestSeveralObjects(ProtoDatabase db, GameArt art)
        {
            FalloutMap map = FalloutMap.CreateNew("SEVERAL.MAP", FalloutGame.Fallout2);
            ProtoInfo stim = db.Catalog.First(p => p.Name == "Stimpak");
            int home = BuildingGeometry.Tile(100, 100);
            using (var hand = new EditorHand(map, db, art))
            {
                MapObject one = hand.Place(stim, home), two = hand.Place(stim, home), three = hand.Place(stim, BuildingGeometry.Tile(104, 100));
                Check(one.Tile == home && two.Tile == home && one != two, "Place object: it lies on the hex that was clicked, also beside another one");
                var chosen = hand.Get<List<MapObject>>("selectedObjects");
                chosen.Clear();
                chosen.AddRange(new[] { one, two });
                hand.Set("selectedObject", three);
                hand.Call("SyncSelection");
                Check(chosen.Count == 1 && chosen[0] == three, "Selection: picking another object leaves the old ones out");
                chosen.Clear();
                chosen.AddRange(new[] { one, two });
                hand.Set("selectedObject", two);
                hand.Call("SyncSelection");
                hand.Call("DeleteSelectedObjects");
                hand.Call("CommitPendingEdit");
                int left = hand.Map.Objects[0].Count;
                hand.Undo();
                hand.Call("SyncSelection");
                Check(left == 1 && hand.Map.Objects[0].Count == 3 && chosen.Count == 0, "Selection: all selected objects go together and one Undo brings them back");
                var at = new Rect(500f, 300f, 150f, 90f);
                Vector2 topLeft = (Vector2)hand.Call("MiniMapToWorld", at, new Vector2(510f, 310f)), below = (Vector2)hand.Call("MiniMapToWorld", at, new Vector2(510f, 370f));
                Check(below.y > topLeft.y && Vector2.Distance((Vector2)hand.Call("WorldToMiniMap", at, topLeft), new Vector2(510f, 310f)) < 0.1f,
                    "Mini map: a click goes to the place under the mouse, and down is down");
            }
        }
    }
}
