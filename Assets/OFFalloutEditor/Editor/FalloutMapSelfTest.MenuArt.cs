using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The Main menu art tool: the two pictures, their plates, and taking them out again.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestMenuArt(GameFileSystem fs, ProtoDatabase db, GameArt art)
        {
            MainMenuArt.Indexed plates = MainMenuArt.Plates(fs, FalloutGame.Fallout2), was = MainMenuArt.Read(fs.Under(MainMenuArt.Normal).Last().Read());
            // The right place is the one where the plates of the patch look most like the ones painted into the menu.
            long Wrong(int dx, int dy)
            {
                long sum = 0;
                for (int i = 0; i < plates.Pixels.Length; i++)
                {
                    int at = (plates.Y + dy + i / plates.Width) * was.Width + plates.X + dx + i % plates.Width;
                    sum += Far(art.PaletteArgb[plates.Pixels[i]], art.PaletteArgb[was.Pixels[at]]);
                }
                return sum / plates.Pixels.Length;
            }
            var places = from dx in Enumerable.Range(-4, 9) from dy in Enumerable.Range(-4, 9) orderby Wrong(dx, dy) select (dx, dy);
            (int, int) best = places.First();
            Check(best == (0, 0), "Menu art: the plates lie where the game has them (best place " + best + ", wrong by " + Wrong(0, 0) + " and one off by " + Wrong(1, 0) + ")");

            const int w = 200, h = 100;
            var picture = new uint[w * h];
            for (int i = 0; i < picture.Length; i++) picture[i] = i % w < 100 ? 0xFFFF0000 : 0xFF0000FF;
            uint left = MainMenuArt.Fit(picture, w, h, 40, 30, new MainMenuArt.Cut { Zoom = 2, X = 0, Y = 0.5f })[39];
            uint right = MainMenuArt.Fit(picture, w, h, 40, 30, new MainMenuArt.Cut { Zoom = 2, X = 1, Y = 0.5f })[0];
            Check(left == 0xFFFF0000 && right == 0xFF0000FF, "Menu art: the sliders choose which part of a wide picture stays");
            uint[] grey = Enumerable.Range(0, 64 * 64).Select(i => 0xFF000000u | (uint)(30 + i % 64) * 0x010101u).ToArray();
            MainMenuArt.Indexed mixed = MainMenuArt.Colours(grey, 64, 64, art.PaletteArgb, true);
            double mean = mixed.Pixels.Average(p => (double)(art.PaletteArgb[p] >> 8 & 255));
            Check(mixed.Pixels.All(p => p > 0 && p < 229) && Math.Abs(mean - 61.5) < 3, "Menu art: only steady colours, and mixing keeps the brightness (" + mean.ToString("0.0") + " of 61.5)");
            TestMenuFiles();
        }

        private static int Far(uint a, uint b)
        {
            int One(int shift) { return Math.Abs((int)(a >> shift & 255) - (int)(b >> shift & 255)); }
            return Math.Max(One(16), Math.Max(One(8), One(0)));
        }

        private static void TestMenuFiles()
        {
            string temp = Path.Combine(Path.GetTempPath(), "of_menuart_" + Guid.NewGuid().ToString("N").Substring(0, 8)), game = Path.Combine(temp, "Game");
            string normal = Path.Combine(game, "data", "art", "intrface", "mainmenu.frm"), large = Path.Combine(game, "data", "art", "intrface", "hr_mainmenu.frm");
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(normal));
                WriteTestDat(Path.Combine(game, "master.dat"), "art/intrface/mainmenu.frm", "GAME");
                File.WriteAllText(normal, "OLD");
                using (GameFileSystem own = GameFileSystem.Open(game))
                using (var hand = new EditorHand(FalloutMap.CreateNew("MENU.MAP", FalloutGame.Fallout2), null, new GameArt(own)))
                {
                    hand.Set("gameFs", own);
                    hand.Set("menuPixels", Enumerable.Repeat(0xFF804020u, 64 * 48).ToArray());
                    hand.Set("menuW", 64);
                    hand.Set("menuH", 48);
                    hand.Call("WriteMenuArt");
                    hand.Set("menuWide", true);
                    hand.Call("WriteMenuArt");
                    MainMenuArt.Indexed a = MainMenuArt.Read(File.ReadAllBytes(normal)), b = MainMenuArt.Read(File.ReadAllBytes(large));
                    Check(a.Width == 640 && a.Height == 480 && b.Width == 1280 && b.Height == 720 && !File.Exists(large + ".bak")
                        && File.ReadAllText(normal + ".bak") == "OLD" && !File.Exists(normal + ".bak.2"), "Menu art: both pictures are written, and only the old menu is kept");
                    hand.Call("RemoveMenuArt");
                    Check(File.ReadAllText(normal) == "OLD" && !File.Exists(large), "Menu art: taking it out brings the old menu back");
                    hand.Call("WriteMenuArt");
                    File.WriteAllText(large, "OTHER");
                    hand.Call("RemoveMenuArt");
                    Check(File.ReadAllText(large) == "OTHER" && File.ReadAllText(normal) == "OLD", "Menu art: a picture that another program changed is not touched");
                    hand.Set("gameFs", null);
                }
            }
            finally { try { Directory.Delete(temp, true); } catch (IOException) { } }
        }
    }
}
