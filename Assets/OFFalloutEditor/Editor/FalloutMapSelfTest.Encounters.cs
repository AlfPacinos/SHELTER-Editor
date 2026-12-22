using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>Self tests for the random encounters of the world map.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestEncounters(string root)
        {
            EncounterLine e = EncounterLine.Read("Chance:15%,Enc:(2-5) Bounty_Low AMBUSH Player, If(Global(1) > 1) And If(Player(Level) > 6) And If(Player(Level) < 13)");
            EncounterLine low = EncounterLine.Read("Chance:15%,Enc:(2-5) Bounty_Low AMBUSH Player, If(Global(0) < -500)");
            Check(low.Below && low.Above == -500 && low.Write().EndsWith("If(Global(0) < -500)"), "Encounters: a variable below a value is read and written");
            Check(e.Raw == null && e.Chance == 15 && e.Min == 2 && e.Max == 5 && e.Group == "Bounty_Low" && e.Does == 1 && e.LevelFrom == 7 && e.LevelTo == 12 && e.Global == 1 && e.Above == 1 && EncounterLine.Read(e.Write()).Write() == e.Write(), "Encounters: a line is read with its levels and quest, and written back the same");
            Check(EncounterLine.Read("Chance:2%,Counter:1,Special,Map:Special Cafe Encounter,Enc:Special1").Raw != null && EncounterLine.Read("Chance:9%,Enc:(1-2) A AND (1-2) B AMBUSH Player").Raw != null && EncounterLine.Read("Chance:9%,Enc:(1-2) A FIGHTING (3-4) B").With == "B", "Encounters: special ones keep their text");
            if (!Directory.Exists(root)) return;
            using (GameFileSystem fs = GameFileSystem.Open(root))
            {
                string text = Encoding.GetEncoding(28591).GetString(fs.ReadFile(EncounterBook.List));
                EncounterBook b = EncounterBook.Read(text);
                int all = b.Tables.Sum(t => t.Lines.Count), plain = b.Tables.Sum(t => t.Lines.Count(l => l.Raw == null));
                Check(b.Write() == text && b.Squares.Count >= 20 * 42 && b.Tables.Count > 50 && b.Groups.Count > 100 && b.Problems().Count == 0, "Encounters: the game's file comes back letter by letter (" + b.Tables.Count + " tables, " + b.Groups.Count + " groups, " + b.Squares.Count + " squares; " + plain + " of " + all + " encounters in plain fields)");
                var groups = new HashSet<string>(b.Groups.Select(g => g.Name.ToLowerInvariant()));
                List<string> odd = b.Tables.SelectMany(t => t.Lines.Select(l => l.Problem(groups)).Where(p => p != null)).Distinct().ToList();
                Check(odd.Count < 5, "Encounters: the game's own lines pass the check" + (odd.Count == 0 ? "" : ", but for: " + string.Join("; ", odd)));

                EncounterBook.Square s = b.Squares[(3, 2)];
                EncounterBook.Table own = b.CopyTable(b.TableOf(s.Table), "My_Table1");
                own.Lines[0] = new EncounterLine { Chance = 40, Min = 2, Max = 4, Group = "My_Gang", LevelFrom = 3 };
                s.Table = own.Name; s.Often = new[] { "Common", "Rare", "Forced" };
                b.Groups.Add(new EncounterBook.Group { Name = "My_Gang", Critters = { new EncounterCritter { Pid = 16777220, Ratio = 60, Weapon = 8, Items = { 40 }, Script = 255 }, new EncounterCritter { Pid = 16777221, Dead = true } } });
                EncounterBook.Table other = b.Tables[0];
                other.Lines.RemoveAt(1);
                string made = b.Write();
                EncounterBook again = EncounterBook.Read(made);
                EncounterBook.Table back = again.TableOf("My_Table1");
                bool fine = b.Problems().Count == 0 && back != null && back.Section == "Encounter Table " + (b.Tables.Count - 1) && back.Lines[0].Write() == own.Lines[0].Write() && back.Lines.Count == own.Lines.Count
                    && again.Squares[(3, 2)].Table == "My_Table1" && again.Squares[(3, 2)].Often[2] == "Forced" && again.Groups.Last().Critters[0].Write() == "ratio:60%, pid:16777220, Item:8(wielded), Item:40, Script:255" && again.Groups.Last().Critters[1].Dead && again.Tables[0].Lines.Count == other.Lines.Count;
                int changed = text.Replace("\r\n", "\n").Split('\n').Except(made.Replace("\r\n", "\n").Split('\n')).Count();
                Check(fine && changed <= other.Lines.Count + 2 && made.Contains("num_horizontal_tiles"), "Encounters: a table of one's own, a new group and a square are written, and " + changed + " old lines changed");
                // Undo reads the text again; what is new must still be known as new, and can still be renamed.
                EncounterBook undone = EncounterBook.Read(made, b);
                EncounterBook.Group gang = undone.Groups.Last();
                gang.Name = "Other_Gang";
                undone.TableOf("My_Table1").Lines[0].Group = "Other_Gang";
                string renamed = undone.Write();
                Check(gang.IsNew && !undone.Groups[0].IsNew && undone.Problems().Count == 0 && renamed.Contains("[Encounter: Other_Gang]") && !renamed.Contains("My_Gang"), "Encounters: a new group can be renamed after undo");
                gang.Critters.Clear();
                Check(undone.Problems().Count == 1, "Encounters: after undo a new group is still checked");
                own.Lines[0].Group = "Nobody";
                Check(b.Problems().Count == 1, "Encounters: a group that is not there is found");
            }
        }
    }
}
