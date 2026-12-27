using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Faults found in reviews that lost or changed the user's work. Each one has a test, so that it stays fixed.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestWorkIsKept(ProtoDatabase db, GameArt art)
        {
            TestQuestNotesKept();
            TestQuestOfReply();
            var map = FalloutMap.CreateNew("KEPT.MAP", FalloutGame.Fallout2);
            map.EnteringTile = BuildingGeometry.Tile(30, 30);
            using (var hand = new EditorHand(map, db, art)) TestSelectionKept(hand, db, art);
        }

        private static void TestQuestNotesKept()
        {
            var book = new QuestBook();
            Quest one = new Quest { Gvar = 7, DescriptionId = 100 }, two = new Quest { Gvar = 7, DescriptionId = 101 };
            Quest other = new Quest { Gvar = 8, DescriptionId = 102 };
            one.Stages.Add(new QuestStage { Value = 3 });
            two.Stages.Add(new QuestStage { Value = 4, Name = "Four" });
            two.Prerequisites.Add(8);
            other.Stages.Add(new QuestStage { Value = 5 });
            book.Quests.AddRange(new[] { one, two, other });
            string text = book.WriteStages();
            var back = new QuestBook();
            back.Quests.AddRange(new[] { 100, 101, 102 }.Select(d => new Quest { Gvar = d == 102 ? 8 : 7, DescriptionId = d }));
            back.ReadStages(text);
            string Told(Quest q) { return string.Join(",", q.Stages.Select(s => s.Value + s.Name)) + "/" + string.Join(",", q.Prerequisites); }
            string got = string.Join("|", back.Quests.Select(Told));
            Check(got == "3/|4Four/8|5/", "Quest notes: stages without a name are kept, and quests with one variable do not mix (" + got + ")");
            var old = new QuestBook();
            old.Quests.Add(new Quest { Gvar = 7, DescriptionId = 100 });
            old.ReadStages("7\t3\tOld\tText\r\n");
            Check(old.Quests[0].Stages.Count == 1 && old.Quests[0].Stages[0].Name == "Old", "Quest notes: files of older versions are still read");
            Check(string.Join(",", FalloutMapPlayEditor.ParseVars("12, ")) == "12" && string.Join(",", FalloutMapPlayEditor.ParseVars("12, 3,x")) == "12,3",
                "Quest inspector: a comma can be typed in the list of quests");
        }

        private static void TestQuestOfReply()
        {
            var node = new DialogueNode();
            var r = new DialogueReply();
            r.Actions.Add(new DialogueAction { Kind = ActionKind.AddGlobal, Ref = 47, Value = 5 });
            node.Replies.Add(r);
            bool none = QuestFromDialogue.QuestGvar(node, 0) < 0;
            r.Conditions.Add(new DialogueCondition { Kind = CondKind.GlobalVar, Ref = 50, Value = 1 });
            r.Actions.Add(new DialogueAction { Kind = ActionKind.SetQuest, Ref = 300, Value = 1 });
            Check(none && QuestFromDialogue.QuestGvar(node, 0) == 300 && QuestFromDialogue.QuestGvar(node, -1) == 300, "Quest from a node: a reputation is not taken for the quest");
            DialogueGraph g = DialogueGraph.CreateGreeting("KEEPTK");
            g.Nodes[0].NpcText = "Hello {player}, best player of all.";
            int n = g.ReplaceText("player", "friend");
            Check(g.Nodes[0].NpcText == "Hello {player}, best friend of all." && n == 1, "Replace: marks that the game fills in stay whole (" + g.Nodes[0].NpcText + ")");
        }

        private static void TestSelectionKept(EditorHand hand, ProtoDatabase db, GameArt art)
        {
            var selected = hand.Get<List<MapObject>>("selectedObjects");
            MapObject table = hand.Place(ByArt(db, art, "ltable1"), BuildingGeometry.Tile(100, 100));
            hand.Place(ByArt(db, art, "ltable1"), BuildingGeometry.Tile(120, 100));
            int Blocks() { return hand.Map.Objects[0].Count(o => BuildingTemplate.IsBlocker(db, o.Pid)); }
            int each = SceneryBlockers.Of(hand.Map, table, db, art, out _).Count, before = Blocks();
            selected.Clear();
            selected.AddRange(hand.Map.Objects[0]); // As a box does: with their blockers.
            hand.Set("selectedObject", table);
            hand.Call("DuplicateSelectedObject");
            hand.Call("CommitPendingEdit");
            // A copy stands beside the first one, so some hexes are blocked already.
            bool twin = selected.Count == 2 && selected.All(o => SceneryBlockers.Of(hand.Map, o, db, art, out _).Count > 0);
            bool single = hand.Map.Objects[0].Where(o => BuildingTemplate.IsBlocker(db, o.Pid)).GroupBy(o => o.Tile).All(g => g.Count() == 1);
            Check(each > 0 && before == 2 * each && Blocks() > before && twin && single, "Duplicate: copies get blockers of their own, and blockers are not copied twice ("
                + each + ", " + before + ", " + Blocks() + ", " + selected.Count + ")");
            hand.Undo();

            // The map is another copy after Undo: the tables are looked up again.
            List<MapObject> tables = hand.Map.Objects[0].Where(o => o.Pid == table.Pid).ToList();
            foreach (MapObject t in tables)
            {
                hand.Call("ChangeWithBlockers", t, (Action)(() => t.Rotation = (t.Rotation + 1) % 6));
            }
            string alone = Picture(hand.Map);
            hand.Undo();
            hand.Undo();
            selected.Clear();
            selected.AddRange(hand.Map.Objects[0].Where(o => o.Pid == table.Pid));
            hand.Set("selectedObject", selected[0]);
            hand.Call("RotateSelected");
            hand.Call("CommitPendingEdit");
            string Sorted(string picture) { return string.Join(";", picture.Split(';').OrderBy(s => s, StringComparer.Ordinal)); }
            Check(selected.Count == 2 && Sorted(Picture(hand.Map)) == Sorted(alone), "Turn several objects: their blockers turn with them");

            hand.Set("selectDragMap", hand.Map);
            hand.Set("selectDragObject", selected[0]);
            PropertyInfo dragging = typeof(FalloutMapPlayEditor).GetProperty("SelectDragging", BindingFlags.NonPublic | BindingFlags.Instance);
            object editor = hand.Editor;
            bool on = (bool)dragging.GetValue(editor);
            hand.Undo();
            Check(on && !(bool)dragging.GetValue(editor), "Drag: it ends when Undo or another tab brings another map");
            hand.Call("DropSelectDrag");

            hand.Call("NewFrom", (Func<string, DialogueGraph>)(n => DialogueGraph.CreateGreeting(n)), false);
            bool kept = hand.Get<bool>("graphDirty");
            Check(kept, "Dialogue from a template: it counts as work to keep, so Export all writes it");
            hand.Set("graphDirty", false);
        }

        /// <summary>Two small games made of folders, and a project that takes files from both.</summary>
        private static void TestSourcesAreSafe(string root)
        {
            string a = Path.Combine(root, "GameA"), b = Path.Combine(root, "GameB"), project = Path.Combine(root, "Safe project");
            void Put(string folder, string rel, string text)
            {
                string path = Path.Combine(folder, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, text);
            }
            foreach (string game in new[] { a, b })
            {
                Put(game, "master.dat/data/maps.txt", game);
                Put(game, "data/maps/town.map", game);
                Put(game, "data/sound/music/" + Path.GetFileName(game) + ".acm", game);
                Put(game, "data/art/tiles/same.frm", game);
                Put(game, "master.dat/art/tiles/same.frm", game);
            }
            Put(a, "master.dat/art/tiles/twice.frm", "x");
            Put(a, "data/art/tiles/twice.frm", "x");
            var filters = new Dictionary<string, string> { [a] = "art,other", [b] = "" };
            ProjectFile.Write(project, "Safe", new[] { "C:\\None", a, b }, new[] { "C:\\None" }, filters);
            List<ProjectFile.SourceEntry> order = ProjectFile.ReadEntries(project);
            Check(order.Count == 3 && !order[0].Enabled && order[0].Path == "C:\\None" && order[1].Enabled, "Project: a source without a tick keeps its place in the list");
            GameFileSystem fs = GameFileSystem.OpenProject(project, ProjectFile.ReadSources(project), null, ProjectFile.ReadFilters(project));
            byte[] town = fs.ReadMapForEdit("TOWN.MAP");
            Check(town != null && Encoding.UTF8.GetString(town) == b && fs.NamesIn("maps").Contains("town.map"), "Project: opening a map takes it from the source that has maps ticked");
            string report = fs.GetSourceConflictReport();
            Check(report.Contains("same.frm") && !report.Contains("twice.frm"), "Project: a game's own patches are no conflict (" + report.Replace("\n", " ") + ")");
            HashSet<string> music = MapMusic.Files(fs.MusicFolders());
            Check(music.Contains("gameb") && !music.Contains("gamea"), "Project: music comes from the sources that have sounds ticked");
            string theirs = Path.Combine(b, "data", "maps", "TOWN.MAP"), mine = Path.Combine(project, "data", "maps", "TOWN.MAP");
            using (var hand = new EditorHand(FalloutMap.CreateNew("TOWN.MAP", FalloutGame.Fallout2), null, null))
            {
                hand.Set("gameFs", fs); // The editor closes it.
                hand.Set("currentPath", theirs);
                hand.Call("DetachSourceMaps");
                bool loose = hand.Get<string>("currentPath") == null;
                bool stopped = !(bool)hand.Call("WriteCurrent", theirs, "TOWN.MAP") && File.ReadAllText(theirs) == b;
                bool own = !(bool)hand.Call("StopsSourceSave", mine);
                bool dir = GameFileSystem.SameFolder((string)hand.Call("DefaultMapDir"), Path.GetDirectoryName(mine));
                Check(loose && stopped && own && dir, "Project: nothing is saved into a source game (" + loose + stopped + own + dir + ")");
            }
        }
    }
}
