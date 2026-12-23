using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    public static partial class FalloutMapSelfTest
    {
        private static void TestEncounterFoes(GameFileSystem real, EncounterKit kit, ProtoDatabase db, GameArt art)
        {
            EncounterLine l = EncounterLine.Read("Chance:20%,Map:Desert Encounter 7,Enc:(2-5) DEN_Slavers AMBUSH Player, If(Player(Level) > 3)");
            Check(l.Raw == null && l.Map == "Desert Encounter 7" && l.Group == "DEN_Slavers" && l.LevelFrom == 4 && EncounterLine.Read(l.Write()).Map == l.Map && l.Write().StartsWith("Chance:20%,Map:Desert Encounter 7,Enc:"), "Encounters: a line with a map of its own is read and written");
            EncounterFoe f = EncounterFoe.Of("Ratio:35%, pid:16777252, Item:8{Wielded}, Item:(2-6)40, Script:255, If (Rand(10%))", "G", 7);
            Check(f != null && f.Weapon == 8 && f.Items.SequenceEqual(new[] { (40, 4) }) && f.Script == 255 && EncounterFoe.Of("Dead, pid:16777220, Item:40", "G", 7) == null && EncounterFoe.Of("pid:271, Distance:10", "G", 7) == null, "Encounters: a person of a group is read with its things; the dead and plants are not people");
            int middle = BuildingGeometry.Tile(100, 100);
            Check(Enumerable.Range(0, 6).All(r => EncounterFoe.Facing(middle, Ahead(middle, r)) == r), "Encounters: people look the right way " + string.Join(",", Enumerable.Range(0, 6).Select(r => EncounterFoe.Facing(middle, Ahead(middle, r)))));
            TestFoesOfGame(real, kit, db);
            TestMeetInGame(real, kit, db, art);
        }

        /// <summary>The hex a few steps away, found on the picture: 0 is up and right, then clockwise.</summary>
        private static int Ahead(int from, int rotation)
        {
            MapScenePainter.HexCenter(from, out float x, out float y);
            float[] dx = { 48, 96, 48, -48, -96, -48 }, dy = { -36, 0, 36, 36, 0, -36 };
            return HexMath.WorldToHex(x + dx[rotation], y + dy[rotation], out _);
        }

        private static void TestFoesOfGame(GameFileSystem real, EncounterKit kit, ProtoDatabase db)
        {
            EncounterBook book = EncounterBook.Load(real);
            List<EncounterFoe> all = book.Groups.SelectMany(g => EncounterFoe.In(book, g)).ToList();
            EncounterFoe known1 = all.First(f => f.Script > 0);
            Check(book.UsualScript(known1.Pid) > 0 && book.UsualScript(1) == -1, "Encounters: a critter in a new group gets the script it has in the groups of the game");
            EncounterPlan plan = EncounterPlanner.Make(kit, new EncounterWish { Seed = 8, Lots = 2, Woods = 20 });
            List<int> free = plan.Backdrop.Open.Where(h => (h % 200) % 4 == 0 && h / 200 % 4 == 0).OrderBy(h => h).ToList();
            for (int i = 0; i < Math.Min(free.Count, all.Count); i++) plan.People.Add(new EncounterPlan.Person { Foe = all[i], Tile = free[i] });
            FalloutMap map = EncounterBuilder.Build(kit, plan, "FOES.MAP", out _);
            int e = plan.Backdrop.Level, bare = FalloutMapIO.WriteBytes(map, db.SubtypeOf).Length;
            List<MapObject> people = map.Objects[e].Where(o => o.ObjectType == ObjectType.Critter).ToList();
            HashSet<int> known = new HashSet<int>(all.Where(x => db.TryGet(x.Pid, out _)).Select(x => x.Pid));
            int armed = people.Count(o => (o.Fid & 0xF000) != 0);
            bool scripts = people.All(o => o.Sid == -1 || map.FindScriptBySid(o.Sid) != null), apart = people.Select(o => o.Tile).Distinct().Count() == people.Count;
            bool read = FalloutMapIO.ReadBytes(FalloutMapIO.WriteBytes(map, db.SubtypeOf), db.SubtypeOf).Objects[e].Count(o => o.ObjectType == ObjectType.Critter) == people.Count;
            int errors = MapValidator.Validate(map, CompatibilityOptions.Sfall, db).Count(i => i.Severity == IssueSeverity.Error);
            Check(all.Count > 200 && people.Count >= plan.People.Count * 9 / 10 && armed > 40 && scripts && apart && read && errors == 0, "Encounters: the people of the game's groups stand on a map with weapons and scripts (" + people.Count + " of " + plan.People.Count + ", " + armed + " armed, " + known.Count + " kinds, " + errors + " errors)");
        }

        /// <summary>A map with its own enemies goes in a private game folder, changes, and goes out again.</summary>
        private static void TestMeetInGame(GameFileSystem real, EncounterKit kit, ProtoDatabase db, GameArt art)
        {
            string root = Path.Combine(Path.GetTempPath(), "of_meet_" + Guid.NewGuid().ToString("N"));
            try
            {
                foreach (string file in new[] { MapMusic.ListPath, EncounterBook.List, EncounterBook.SaidList })
                {
                    string to = Path.Combine(root, "data", file.Replace('/', Path.DirectorySeparatorChar));
                    Directory.CreateDirectory(Path.GetDirectoryName(to));
                    File.WriteAllBytes(to, real.ReadFile(file));
                }
                FalloutMap map = EncounterBuilder.Build(kit, EncounterPlanner.Make(kit, new EncounterWish { Seed = 3 }), "MYENC1.MAP", out _);
                string path = Path.Combine(root, "data", "maps", "myenc1.map");
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, FalloutMapIO.WriteBytes(map, db.SubtypeOf));
                using (GameFileSystem fs = GameFileSystem.Open(root))
                {
                    using (var hand = new EditorHand(map, db, art))
                    {
                        hand.Set("gameFs", fs); hand.Set("currentPath", path); hand.Set("dirty", false); hand.Set("edges", MapEdgeFile.CreateDefault(map));
                        hand.Call("LoadEncounters");
                        EncounterBook first = EncounterBook.Load(fs);
                        EncounterBook.Table shared = first.Tables.First(t => first.SquaresOf(t) > 6 && t.Lines.Count < 20);
                        List<EncounterBook.Square> with = first.Squares.Values.Where(s => s.Table.Equals(shared.Name, StringComparison.OrdinalIgnoreCase)).ToList();
                        var meet = new EncounterMeet { Map = map };
                        meet.Line.Group = first.Groups[0].Name; meet.Line.Said = "A gang of my own.";
                        meet.Areas.UnionWith(with.Take(3).Select(s => (s.X, s.Y)));
                        bool wrote = (bool)hand.Call("WriteMeet", meet);
                        EncounterBook now = EncounterBook.Load(fs);
                        var on = now.On("MYENC1");
                        EncounterBook.Table own = now.TableOf(now.Squares[(with[0].X, with[0].Y)].Table), old = now.TableOf(shared.Name);
                        bool there = wrote && on.Count == 1 && on[0].squares.Count == 3 && meet.Areas.SetEquals(on[0].squares) && on[0].line.Said == "A gang of my own.";
                        bool rest = own != old && old.Lines.Count == shared.Lines.Count && now.SquaresOf(old) == with.Count - 3 && own.Lines.Count == shared.Lines.Count + 1 && own.Lines.Take(shared.Lines.Count).Select(x => x.Said ?? EncounterBook.Somebody).SequenceEqual(shared.Lines.Select(x => x.Said ?? EncounterBook.Somebody));
                        MapMusic list = MapMusic.Load(fs);
                        bool saved = map.MapIndex == list.IndexOf("MYENC1.MAP") && FalloutMapIO.ReadBytes(File.ReadAllBytes(path), db.SubtypeOf).MapIndex == map.MapIndex && list.Get("MYENC1", "saved") == "No" && list.Starts("MYENC1").Count > 1;

                        // Changed: more of them, in other squares. It must not be there twice.
                        hand.Call("LoadEncounters");
                        meet.Line.Max = 9; meet.Areas.Clear(); meet.Areas.UnionWith(with.Skip(2).Take(3).Select(s => (s.X, s.Y)));
                        bool again = (bool)hand.Call("WriteMeet", meet);
                        on = EncounterBook.Load(fs).On("MYENC1");
                        bool changed = again && on.Count == 1 && on[0].line.Max == 9 && meet.Areas.SetEquals(on[0].squares);
                        hand.Call("LoadEncounters");
                        hand.Call("TakeMeetOut", meet.Was);
                        bool gone = EncounterBook.Load(fs).On("MYENC1").Count == 0;
                        Check(there && rest && saved && changed && gone, "Encounters: a map with its own enemies is written for the picked areas only, changes and goes (" + there + " " + rest + " " + saved + " " + changed + " " + gone + ") " + hand.Status);
                    }
                    TestSaid(fs);
                    TestListRows();
                }
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        }

        /// <summary>The texts belong to a place in the table, so they move with the encounters.</summary>
        private static void TestSaid(GameFileSystem fs)
        {
            EncounterBook b = EncounterBook.Load(fs);
            EncounterBook.Table t = b.Tables.First(x => x.Lines.Count > 6 && x.Lines.Select(l => l.Said).Distinct().Count() > 4 && x.Lines.All(l => l.Said != null)), other = b.Tables.First(x => x != t && x.Lines.Count > 3);
            string name = t.Name, rest = string.Join("|", t.Lines.Skip(1).Select(l => l.Said)), others = string.Join("|", other.Lines.Select(l => l.Said));
            string before = b.Snapshot();
            t.Lines.RemoveAt(0);
            // Through undo and redo, as the editor does it.
            string after = b.Snapshot();
            b = EncounterBook.Read(after, EncounterBook.Read(before, b));
            b.Save(fs);
            EncounterBook now = EncounterBook.Load(fs);
            Check(string.Join("|", now.TableOf(name).Lines.Select(l => l.Said)) == rest && string.Join("|", now.TableOf(other.Name).Lines.Select(l => l.Said)) == others, "Encounters: what the player reads stays with its encounter when one before it goes");
        }

        /// <summary>A list that opens inside a row is squeezed by the things beside it, and its names are cut off.</summary>
        private static void TestListRows()
        {
            string dir = Path.Combine(UnityEngine.Application.dataPath, "OFFalloutEditor", "Runtime");
            // Short words only: these still fit.
            string[] fit = { "\"dayface\"", "\"encoften\" + i", "k + \"op\"", "\"pickind\"" };
            var wrong = new List<string>();
            foreach (string file in Directory.GetFiles(dir, "FalloutMapPlayEditor*.cs"))
            {
                int row = 0;
                foreach (string line in File.ReadAllLines(file))
                {
                    if (line.StartsWith("        private ") || line.StartsWith("        public ")) row = 0;
                    if (line.Contains("GUILayout.BeginHorizontal(")) row++;
                    if (row > 0 && System.Text.RegularExpressions.Regex.IsMatch(line, @"\b(Pick|PickList)\((""|k|key)") && !fit.Any(f => line.Contains("Pick(" + f))) wrong.Add(Path.GetFileName(file) + ": " + line.Trim());
                    if (line.Contains("GUILayout.EndHorizontal(") && !line.Contains("ExitGUI") && row > 0) row--;
                }
            }
            Check(wrong.Count == 0, "Lists: one with long names opens under its row, not squeezed inside it" + (wrong.Count > 0 ? " WRONG: " + string.Join("; ", wrong) : ""));
        }
    }
}
