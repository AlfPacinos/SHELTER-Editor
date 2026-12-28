using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>Sounds of new critters, the picture for aimed shots, and what is drawn in front on one hex.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestCritterExtras(GameFileSystem fs, ProtoDatabase db, GameArt art)
        {
            List<string> with = CritterSounds.Critters(fs);
            Check(with.Contains("maddog") && !with.Contains("hmjmps"), "Critter sounds: the critters with sounds of their own are found (" + with.Count + ")");
            int Choice(int sort, string of) { return FalloutMapPlayEditor.SoundChoice(new CharacterProject { Sort = sort, SoundsOf = of }, with, sort == 2 ? 2 : 1); }
            Check(Choice(2, new CharacterProject().SoundsOf) == 0 && Choice(2, CritterSounds.None) == 1 && Choice(2, with[0]) == 2 && Choice(0, with[1]) == 2
                && Choice(0, CritterSounds.None) == 0 && Choice(2, null) == 0 && CharacterImport.SoundsFor(new CharacterProject { Sort = 2 }, "maddog") == "maddog"
                && CharacterImport.SoundsFor(new CharacterProject(), "maddog") == CritterSounds.None, "Critter sounds: a new creature begins with those of the critter it copies");
            string root = Path.Combine(Path.GetTempPath(), "of_sounds_" + Guid.NewGuid().ToString("N").Substring(0, 8)), sfx = Path.Combine(root, "data", "sound", "sfx");
            try
            {
                Directory.CreateDirectory(sfx);
                File.WriteAllBytes(Path.Combine(root, "data", "color.pal"), fs.ReadFile("color.pal"));
                foreach (string n in new[] { "AMMO", "MADDOGAA", "MADDOGAQ", "ZAP" }) File.WriteAllText(Path.Combine(sfx, n + ".ACM"), n);
                string first = "4\r\nAMMO.ACM\r\n9\r\n4\r\n2\r\nMADDOGAA.ACM\r\n10\r\n8\r\n4\r\nMADDOGAQ.ACM\r\n11\r\n8\r\n6\r\nZAP.ACM\r\n12\r\n3\r\n8\r\n";
                File.WriteAllText(Path.Combine(sfx, "sndlist.lst"), first);
                using (GameFileSystem game = GameFileSystem.Open(root))
                {
                    string List() { return Encoding.ASCII.GetString(game.ReadFile(CritterSounds.List)); }
                    int files = CritterSounds.Give(game, "mabeas", "maddog").Count;
                    string[] l = List().Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
                    string names = string.Join(" ", Enumerable.Range(0, 6)
                        .Select(i => l[1 + i * 4])), numbers = string.Join(" ", Enumerable.Range(0, 6).Select(i => l[4 + i * 4]));
                    Check(files == 3 && l[0] == "6" && names == "AMMO.ACM MABEASAA.ACM MABEASAQ.ACM MADDOGAA.ACM MADDOGAQ.ACM ZAP.ACM" && numbers == "2 4 6 8 10 12" && l[10] == "11"
                        && Encoding.ASCII.GetString(game.ReadFile("sound/sfx/mabeasaq.acm")) == "MADDOGAQ", "Critter sounds: copied under the new name, and in their place in the sorted list");
                    CritterSounds.Give(game, "mabeas", CritterSounds.None);
                    Check(List() == first, "Critter sounds: taking them away brings back the list as it was");
                }
            }
            finally { DeleteTestFolder(root); }

            ProtoInfo dog = db.Catalog.First(p => PidUtil.TypeOf(p.Pid) == 1 && (art.ResolveObjectArt(p.Fid) ?? "").Contains("maddog"));
            byte[] aim = AimPicture.Make(art.GetObjectFrame(dog.Fid, 2, 0), art.PaletteArgb), real = fs.ReadFile("art/critters/maddogna.frm");
            Check(aim.Length == real.Length && aim.Skip(0x3A).Take(12).SequenceEqual(real.Skip(0x3A).Take(12)) && aim[0x4A] == real[0x4A]
                && aim.Skip(0x4A).Distinct().Count() > 8
                && !aim.Skip(0x4A).Any(b => b == 0 || b > 228), "Aimed shots: the picture is as large as those of the game, 170 x 225, on the same dark screen");
            TestDrawOrder(db, art);
        }

        private static void TestDrawOrder(ProtoDatabase db, GameArt art)
        {
            ProtoInfo[] plain = db.Catalog.Where(p => SprayBrush.IsScenery(p) && (p.Flags & 0x18) == 0x10).Take(3).ToArray();
            FalloutMap map = FalloutMap.CreateNew("ORDER.MAP", FalloutGame.Fallout2);
            int hex = BuildingGeometry.Tile(80, 80);
            foreach (ProtoInfo p in plain) map.Objects[0].Add(MapObjectFactory.CreateFromProto(map, p, hex, 0, 0, true));
            using (var hand = new EditorHand(map, db, art))
            {
                string Order(FalloutMap m) { return string.Join(",", MapScenePainter.DrawOrder(m.Objects[0]).Where(o => o.Tile == hex)
                    .Select(o => Array.FindIndex(plain, p => p.Pid == o.Pid))); }
                string Menu(int which)
                {
                    MapObject o = hand.Map.Objects[0].First(x => x.Tile == hex && x.Pid == plain[which].Pid);
                    var chosen = hand.Get<System.Collections.IList>("selectedObjects");
                    chosen.Clear();
                    chosen.Add(o);
                    hand.Call("FillObjectMenu", o, UnityEngine.Vector2.zero);
                    return string.Join(",", hand.Get<List<(string Label, Action Do)>>("objectMenu").Select(l => l.Label).Where(l => l.StartsWith("Draw")));
                }
                string menus = Menu(0) + "; " + Menu(1) + "; " + Menu(2);
                Check(menus == "Draw in front; Draw in front,Draw behind; Draw behind", "Draw order: the menu offers only what changes something (" + menus + ")");
                hand.Call("SetDrawOrder", hand.Map.Objects[0].First(o => o.Tile == hex && o.Pid == plain[0].Pid), true);
                hand.Call("CommitPendingEdit");
                string front = Order(hand.Map), saved = Order(FalloutMapIO.ReadBytes(FalloutMapIO.WriteBytes(hand.Map, db.SubtypeOf), db.SubtypeOf));
                hand.Get<MapHistory>("history").BreakGroup();
                hand.Call("SetDrawOrder", hand.Map.Objects[0].First(o => o.Tile == hex && o.Pid == plain[2].Pid), false);
                hand.Call("CommitPendingEdit");
                string back = Order(hand.Map);
                hand.Undo();
                string undone = Order(hand.Map);
                hand.Undo();
                Check(front == "1,2,0" && saved == front && back == "2,1,0" && undone == front && Order(hand.Map) == "0,1,2",
                    "Draw order: in front and behind on one hex, kept in the saved map, and one Undo step each (" + front + "; " + back + ")");
            }
        }
    }
}
