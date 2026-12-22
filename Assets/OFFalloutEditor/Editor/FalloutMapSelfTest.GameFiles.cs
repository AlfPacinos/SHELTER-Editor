using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self tests for reading and writing the files of the game: prototype numbers, lists, texts and whole animations.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestGameFiles(GameFileSystem vfs, ProtoDatabase db, GameArt art)
        {
            var wrong = new List<string>();
            foreach (var kind in new[] { ("items", 0), ("critters", 1), ("scenery", 2), ("walls", 3), ("misc", 5) })
            {
                string folder = kind.Item1;
                int lines = ProtoDatabase.SplitLines(vfs.ReadFile("proto/" + folder + "/" + folder + ".lst")).Length;
                List<ProtoInfo> known = db.Catalog.Where(p => PidUtil.TypeOf(p.Pid) == kind.Item2).ToList();
                if (known.Count == 0 || known.Select(p => p.Pid).Distinct().Count() != known.Count || known.Any(p => PidUtil.Low24(p.Pid) > Math.Max(lines, 24))) wrong.Add(folder);
            }
            Check(wrong.Count == 0 && db.Catalog.Count > 2000, "Every prototype has a number of its own, taken from its list line " + string.Join(" ", wrong));

            int read = 0, same = 0;
            var bad = new List<string>();
            string[] critters = ProtoDatabase.SplitLines(vfs.ReadFile("art/critters/critters.lst"));
            foreach (string name in critters.Select(l => l.Split(',')[0].Trim()).Where(n => n.Length > 0).Distinct())
                foreach (string code in new[] { "aa", "ab", "ba" })
                {
                    string path = "art/critters/" + name + code + ".frm";
                    byte[] raw = vfs.ReadFile(path);
                    if (raw == null) continue;
                    FrmAnimation a = FrmAnimation.Read(raw), b = a == null ? null : FrmAnimation.Read(a.Write());
                    read++;
                    if (b != null && SameAnimation(a, b) && SameFrame(a.Dirs[2][a.Count - 1], art.GetFrame(path, 2, a.Count - 1))) same++;
                    else bad.Add(name + code);
                }
            Check(read > 200 && same == read, "Critter animations: " + same + " of " + read + " are the same after reading and writing " + string.Join(" ", bad.Take(5)));
            Check(FrmAnimation.Read(new byte[40]) == null && FrmAnimation.Read(vfs.ReadFile("art/critters/hmjmpsaa.frm").Take(3000).ToArray()) == null, "A cut off animation file is refused");
            TestGameLists(vfs);
            TestDialogueSetup(vfs);
            TestMapMusic(vfs);
            TestCheckTab(vfs, db, art);
            TestModExport(vfs);
            TestModOwnWork(vfs);
            TestModFallout1(vfs);
            TestClose();
        }

        private static bool SameFrame(FrmFrame a, FrmFrame b)
        {
            return a != null && b != null && a.Width == b.Width && a.Height == b.Height && a.OffsetX == b.OffsetX && a.OffsetY == b.OffsetY && a.ArtOffsetX == b.ArtOffsetX && a.ArtOffsetY == b.ArtOffsetY && a.Pixels.SequenceEqual(b.Pixels);
        }

        private static bool SameAnimation(FrmAnimation a, FrmAnimation b)
        {
            return a.Fps == b.Fps && a.Action == b.Action && a.Count == b.Count && Enumerable.Range(0, 6).All(d => Enumerable.Range(0, a.Count).All(i => SameFrame(a.Dirs[d][i], b.Dirs[d][i])));
        }

        /// <summary>A small game folder with a gap in its prototype names, as the scenery of the original game has.</summary>
        private static void TestGameLists(GameFileSystem vfs)
        {
            string root = Path.Combine(Path.GetTempPath(), "of_minilists"), data = Path.Combine(root, "data"), items = Path.Combine(data, "proto", "items");
            DeleteGameFolder(root);
            Directory.CreateDirectory(items);
            Directory.CreateDirectory(Path.Combine(data, "text", "english", "game"));
            File.WriteAllBytes(Path.Combine(data, "color.pal"), vfs.ReadFile("color.pal"));
            File.WriteAllText(Path.Combine(items, "items.lst"), "00000001.pro\r\n00000003.pro");
            foreach (string f in new[] { "00000001.pro", "00000003.pro" }) File.WriteAllBytes(Path.Combine(items, f), new byte[30]);
            string msg = Path.Combine(data, "text", "english", "game", "pro_item.msg"), old = "# names\r\n{100}{}{Knife}\r\n{101}{}{It cuts\r\nthings.}\r\n";
            File.WriteAllText(msg, old);
            using (GameFileSystem game = GameFileSystem.Open(root))
            {
                string[] lines = ProtoDatabase.SplitLines(game.ReadFile("proto/items/items.lst"));
                string free = GameList.FreeProtoName(game, "items", lines, lines.Length + 1);
                Check(free == "00000004.pro", "A new prototype steps over file names in use (" + free + ")");
                string made = "proto/items/" + free, path = Path.Combine(items, free);
                GameList.Write(game, made, new byte[] { 1, 2, 3 }, false, GameList.MustBeReadOnly(made));
                bool locked = (File.GetAttributes(path) & FileAttributes.ReadOnly) != 0;
                GameList.Write(game, made, new byte[] { 4 }, true, GameList.MustBeReadOnly(made));
                Check(locked && (File.GetAttributes(path) & FileAttributes.ReadOnly) != 0 && game.ReadFile(made)[0] == 4 && File.ReadAllBytes(path + ".bak").Length == 3 && !GameList.MustBeReadOnly("proto/scenery/x.pro"), "New item prototypes are read-only, so the game does not delete them, and can still be changed");
                GameList.Append(game, "proto/items/items.lst", new[] { free });
                Check(File.ReadAllText(Path.Combine(items, "items.lst")) == "00000001.pro\r\n00000003.pro\r\n00000004.pro\r\n", "A list only grows at its end");
                GameList.SetTexts(game, "text/english/game/pro_item.msg", new Dictionary<int, string> { { 100, "Sharp knife" }, { 300, "Spoon" } });
                string now = File.ReadAllText(msg);
                Check(now == old.Replace("Knife", "Sharp knife") + "{300}{}{Spoon}\r\n" || now == old.Replace("Knife", "Sharp knife") + "{300}{}{Spoon}", "Texts of the game: one changed, one added, the rest is the same");
            }
            DeleteGameFolder(root);
        }

        /// <summary>Deletes a test folder; prototypes in it can be read-only.</summary>
        private static void DeleteGameFolder(string root)
        {
            if (!Directory.Exists(root)) return;
            foreach (string f in Directory.GetFiles(root, "*", SearchOption.AllDirectories)) File.SetAttributes(f, FileAttributes.Normal);
            Directory.Delete(root, true);
        }
    }
}
