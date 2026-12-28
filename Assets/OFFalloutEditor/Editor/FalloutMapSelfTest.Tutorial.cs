using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    public static partial class FalloutMapSelfTest
    {
        private static void TestTutorial(string game)
        {
            TestTutorialSteps();
            TestTutorialAhead();
            if (!Directory.Exists(game)) { Lines.Add("SKIP: tutorial in the editor, no game"); return; }
            using (GameFileSystem fs = GameFileSystem.Open(game))
            {
                ProtoDatabase db = ProtoDatabase.Load(fs);
                TestTutorialEditor(fs, db);
                TestHandy(fs, db);
                TestWorkIsKept(db, new GameArt(fs));
            }
        }

        /// <summary>Goes through every lesson with made up numbers: no step is done too early, each is done when its number says so.</summary>
        private static void TestTutorialSteps()
        {
            var bad = new List<string>();
            foreach (TutorialLesson l in TutorialLessons.All)
            {
                var run = new TutorialRun(l);
                foreach (TutorialStep s in l.Steps)
                {
                    int number = s.Rule == StepRule.Up || s.Rule == StepRule.Change ? 7 : 0, map = 1;
                    int Look(string key) { return key == TutorialRun.MapKey ? map : key == s.Key ? number : TutorialRun.Unknown; }
                    bool early = run.Update(k => k == TutorialRun.MapKey ? map : TutorialRun.Unknown) | run.Update(Look) | run.Update(Look);
                    if (s.Rule == StepRule.Up) { map = 2; if (!TutorialRun.IsEvent(s.Key)) number += 50; else if (s.Count == 1) number++; bool on = run.Update(Look); if (TutorialRun.IsEvent(s.Key)) { if (!on) { bad.Add(l.Id + ": another map hides that '" + s.Title + "' is done"); break; } continue; } early |= on; }
                    if (early || run.Step != s) { bad.Add(l.Id + ": '" + s.Title + "' is done too early"); break; }
                    if (s.Rule == StepRule.Read) run.Next();
                    else { number += s.Rule == StepRule.AtLeast ? s.Count : Math.Max(1, s.Count); run.Update(Look); }
                    if (run.Step == s) { bad.Add(l.Id + ": '" + s.Title + "' is never done"); break; }
                    if (s.Rule == StepRule.On)
                    {
                        run.Back();
                        run.Update(Look); run.Update(Look);
                        if (run.Step != s) bad.Add(l.Id + ": Step back does not stay on '" + s.Title + "'");
                        run.Next();
                    }
                }
                if (bad.Count == 0 && !run.Ended) bad.Add(l.Id + " does not end");
            }
            Check(bad.Count == 0 && TutorialLessons.All.Length >= 10, "Tutorial: " + TutorialLessons.All.Length + " lessons with " + TutorialLessons.All.Sum(l => l.Steps.Length) + " steps; each is seen when it is done, not before, not when another map opens" + (bad.Count > 0 ? ": " + string.Join("; ", bad) : ""));
            bad.Clear();
            string line = "";
            foreach (TutorialLesson l in TutorialLessons.All) { if (TutorialProgress.Next(line) != l) bad.Add(l.Id); line = TutorialProgress.With(TutorialProgress.With(line, l.Id), l.Id); }
            Check(bad.Count == 0 && TutorialProgress.Next(line) == null && line.Split(',').Length == TutorialLessons.All.Length, "Tutorial: finished lessons are remembered, and the next one is offered");
            HelpBook book = HelpBook.Load(HelpBook.DefaultPath);
            List<string> texts = StepsWithoutHow();
            var lost = TutorialLessons.All.Where(l => book.Find(l.Help) == null).Select(l => l.Help).ToList();
            Check(texts.Count == 0 && lost.Count == 0 && TutorialLessons.All.Select(l => l.Id).Distinct().Count() == TutorialLessons.All.Length, "Tutorial: every step says how it is done with names the editor has, and every lesson has its help page " + string.Join(", ", texts.Concat(lost)));
        }

        /// <summary>Every step says how it is done, click by click, and names only buttons, tabs and fields that the editor has.</summary>
        private static List<string> StepsWithoutHow()
        {
            string code = string.Join("\n", Directory.GetFiles(Path.Combine(Application.dataPath, "OFFalloutEditor", "Runtime"), "*.cs")
                .Where(f => !Path.GetFileName(f).Contains("Tutorial") && !Path.GetFileName(f).StartsWith("UiTips", StringComparison.Ordinal)).Select(File.ReadAllText));
            var names = new HashSet<string>(System.Text.RegularExpressions.Regex.Matches(code, "\"([^\"\\\\\r\n]+)\"").Cast<System.Text.RegularExpressions.Match>().Select(m => m.Groups[1].Value.Trim(' ', '>')));
            names.UnionWith(new[] { "Show me", "More tools", "<", ">" });
            var wrong = new List<string>();
            foreach (TutorialLesson l in TutorialLessons.All)
                foreach (TutorialStep s in l.Steps)
                {
                    string where = l.Id + ", " + s.Title + ": ";
                    if (s.How.Length < 2 || s.How.Length > 6) wrong.Add(where + s.How.Length + " lines");
                    if (s.Why.Length < 15 || s.Why.Length > 190 || s.How.Any(h => h.Length < 9 || h.Length > 210)) wrong.Add(where + "too short or too long");
                    if (s.Show.Length > 0 != s.How.Any(h => h.Contains("*Show me*"))) wrong.Add(where + "Show me");
                    foreach (string h in s.How)
                    {
                        string[] parts = h.Split('*');
                        if (parts.Length % 2 == 0) wrong.Add(where + "a star too many");
                        for (int i = 1; i < parts.Length; i += 2) if (!names.Contains(parts[i])) wrong.Add(where + "no such name: " + parts[i]);
                    }
                }
            return wrong;
        }

        /// <summary>The user is ahead of the lesson, jumps about in it, and takes a new map while another is open.</summary>
        private static void TestTutorialAhead()
        {
            var run = new TutorialRun(TutorialLessons.All[0]);
            var n = new Dictionary<string, int> { [TutorialRun.MapKey] = 5, ["folder"] = 1, ["made"] = 3, ["floor"] = 0, ["walls"] = 40, ["doors"] = 1, ["people"] = 0, ["start"] = 9, ["saved"] = 0, ["tested"] = 0 };
            run.Update(k => n[k]);
            n["walls"] = 90;
            run.Update(k => n[k]);
            bool ahead = run.At == 1 && run.IsDone(3);
            n[TutorialRun.MapKey] = 6; n["made"] = 4; n["walls"] = 0; n["doors"] = 0;
            run.Update(k => n[k]);
            bool fresh = run.At == 2 && !run.IsDone(3);
            n["walls"] = 80;
            run.Update(k => n[k]);
            n["floor"] = 10000;
            run.Update(k => n[k]);
            bool jumped = run.At == 4 && run.DoneCount == 4;
            run.GoTo(3);
            run.Update(k => n[k]); run.Update(k => n[k]);
            bool stays = run.At == 3;
            run.Next();
            Check(ahead && fresh && jumped && stays && run.At == 4, "Tutorial: a house drawn too early counts, but not on another map; a new map is seen while another is open; a click goes to a step and stays (" + ahead + fresh + jumped + stays + ")");
        }

        /// <summary>The dialogue lessons see what is done to a talk, and a new talk starts the count again.</summary>
        private static void TestTutorialTalk(EditorHand hand, Func<string, int> number)
        {
            DialogueGraph g = DialogueGraph.CreateNew("LESSON");
            hand.Set("graph", g);
            string[] keys = { "words", "replies", "links", "gobacks", "conditions", "results", "rolls", "moods", "memories", "starts", "startrules", "quiet", "scriptname" };
            int[] before = keys.Select(number).ToArray();
            int one = number(TutorialRun.MapKey);
            DialogueNode n = g.AddNode(300, 40);
            n.NpcText = "What is it?";
            g.Nodes[0].Replies.Add(new DialogueReply { Text = "A question.", Target = n.Id, Check = CheckKind.SkillRoll, FailTarget = DialogueReply.GoBack, Reaction = Reaction.Bad });
            g.Nodes[0].Replies[1].Conditions.Add(new DialogueCondition());
            g.Nodes[0].Replies[1].Actions.Add(new DialogueAction { Kind = ActionKind.StopTalking });
            n.Replies.Add(new DialogueReply { Text = "Something else.", Target = DialogueReply.GoBack });
            n.OnEnter.Add(new DialogueAction { Kind = ActionKind.SetLocal, Value = 1 });
            g.Starts.Add(new DialogueStart { Node = n.Id });
            g.Starts[1].Conditions.Add(new DialogueCondition { Kind = CondKind.LocalVar, Op = CondOp.Equal, Value = 1 });
            g.ScriptName = "LESSON2";
            var unseen = keys.Where((k, i) => k == "words" || k == "moods" || k == "scriptname" ? number(k) == before[i] : number(k) <= before[i]).ToList();
            bool same = number(TutorialRun.MapKey) == one;
            hand.Set("graph", DialogueGraph.CreateNew("OTHER"));
            bool other = number(TutorialRun.MapKey) != one;
            hand.Set("graph", null);
            Check(unseen.Count == 0 && same && other, "Tutorial: every change to a talk is seen, and a new talk starts the count again " + string.Join(", ", unseen));
        }

        /// <summary>The real editor: every number can be read, every Show me opens something, and real edits are seen.</summary>
        private static void TestTutorialEditor(GameFileSystem fs, ProtoDatabase db)
        {
            var map = FalloutMap.CreateNew("LESSON.MAP", FalloutGame.Fallout2);
            var art = new GameArt(fs);
            using (var hand = new EditorHand(map, db, art))
            {
                hand.Set("gameFs", fs);
                var wrong = new List<string>();
                foreach (string key in TutorialLessons.All.SelectMany(l => l.Steps).Where(s => s.Rule != StepRule.Read).Select(s => s.Key).Distinct())
                    try { hand.Call("LessonNumber", key); } catch (Exception e) { wrong.Add(key + ": " + (e.InnerException ?? e).Message); }
                int Number(string key) { hand.Call("WatchForLesson"); return (int)hand.Call("LessonNumber", key); }
                // Only what opens a screen or a tool: the others ask for a file or start the game.
                var opens = new Dictionary<string, string> { ["planner"] = "planner", ["designer"] = "designer", ["world"] = "world", ["encounters"] = "encounters", ["modcheck"] = "modcheck", ["options"] = "options" };
                foreach (string show in TutorialLessons.All.SelectMany(l => l.Steps).Select(s => s.Show).Distinct())
                {
                    if (show == "" || show == "folder" || show == "opengame" || show == "new" || show == "save" || show == "saveas" || show == "test" || show == "mods" || show == "tilesets" || show == "characters" || show == "heads") continue;
                    try { hand.Call("ShowLessonStep", show); } catch (Exception e) { wrong.Add(show + ": " + (e.InnerException ?? e).Message); continue; }
                    if (show.StartsWith("tool:") && hand.Get<object>("tool").ToString() != show.Substring(5)) wrong.Add(show + " picks another tool");
                    if (opens.TryGetValue(show, out string open) && Number(open) == 0) wrong.Add(show + " does not open");
                }
                hand.Call("CloseScreens");
                Check(wrong.Count == 0 && !hand.Get<bool>("worldMapOpen") && !hand.Get<bool>("designerOpen"), "Tutorial: the editor knows every number and Show me opens the right tool or screen " + string.Join("; ", wrong));

                // Real edits.
                hand.Set("tool", Enum.Parse(typeof(FalloutMapPlayEditor).GetNestedType("ToolMode", System.Reflection.BindingFlags.NonPublic), "Object"));
                int people = Number("people"), undone = Number("undone"), moved = Number("moved");
                MapObject man = hand.Place(db.Catalog.First(p => PidUtil.TypeOf(p.Pid) == (int)ObjectType.Critter), BuildingGeometry.Tile(90, 90));
                bool placed = Number("people") == people + 1 && Number("undone") == undone;
                hand.Set("selectedObject", man);
                Number("selected");
                hand.Get<MapHistory>("history").BreakGroup();
                hand.Type(man, BuildingGeometry.Tile(94, 90).ToString());
                bool walked = Number("moved") == moved + 1;
                hand.Undo();
                bool back = Number("undone") == undone + 1 && Number("moved") == moved + 1;
                Check(placed && walked && back, "Tutorial: a new person, a move and an Undo are seen on a real map (" + placed + walked + back + ")");
                TestTutorialTalk(hand, Number);
                hand.Set("gameFs", null);
            }
            art.Dispose();
        }
    }
}
