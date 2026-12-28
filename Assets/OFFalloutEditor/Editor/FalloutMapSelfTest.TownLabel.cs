using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>The name plates of the world map, on a small game of its own.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestTownLabel(GameFileSystem fs, GameArt art)
        {
            byte[] frm = FrmPicture.Pack(TownLabel.Draw("Vault 13", art.PaletteArgb), TownLabel.Width, TownLabel.Height, 0, 0, 0, 0), real = fs.ReadFile("art/intrface/wm_vlt13.frm");
            Check(real != null && frm.Length == real.Length && frm.Skip(0x3A).Take(12).SequenceEqual(real.Skip(0x3A).Take(12))
                && !frm.Skip(0x4A).Contains((byte)0),
                "Town label: as large as the labels of the game, and nothing see-through");
            Check(TownLabel.Problem("San Francisco") == null && TownLabel.Problem("Sierra Army Depot") == null && TownLabel.Problem(" ") != null
                && TownLabel.Problem("The Republic of New Vegas") != null && TownLabel.Problem("A#B") != null && TownLabel.Clean("Cañón") == "CANON",
                "Town label: long names fit, and names that do not fit or have other signs are refused");
            string root = Path.Combine(Path.GetTempPath(), "of_label_" + Guid.NewGuid().ToString("N").Substring(0, 8)), dir = Path.Combine(root, "data", "art", "intrface");
            try
            {
                Directory.CreateDirectory(dir);
                File.WriteAllBytes(Path.Combine(root, "data", "color.pal"), fs.ReadFile("color.pal"));
                File.WriteAllText(Path.Combine(dir, "intrface.lst"), "first.frm\r\nwm_old.frm");
                File.WriteAllBytes(Path.Combine(dir, "wm_old.frm"), real);
                using (GameFileSystem game = GameFileSystem.Open(root))
                using (var hand = new EditorHand(FalloutMap.CreateNew("LABEL.MAP", FalloutGame.Fallout2), null, new GameArt(game)))
                {
                    var town = new WorldLocation { Name = "Base", TownmapLabelArt = 1 };
                    var world = new WorldLocations();
                    world.Locations.Add(town);
                    hand.Set("gameFs", game);
                    hand.Set("worldLocations", world);
                    hand.Set("labelText", "Base");
                    hand.Call("MakeTownLabel", town);
                    byte[] first = game.ReadFile("art/intrface/wml_002.frm");
                    bool added = town.TownmapLabelArt == 2 && first != null && ProtoDatabase.SplitLines(game.ReadFile("art/intrface/intrface.lst")).Length == 3
                        && game.ReadFile("art/intrface/wm_old.frm").SequenceEqual(real) && hand.Get<bool>("worldDirty");
                    hand.Set("labelText", "New Base");
                    hand.Call("MakeTownLabel", town);
                    bool again = town.TownmapLabelArt == 2 && !game.ReadFile("art/intrface/wml_002.frm").SequenceEqual(first)
                        && ProtoDatabase.SplitLines(game.ReadFile("art/intrface/intrface.lst")).Length == 3;
                    Check(added && again, "Town label: a new one stands at the end of the list and the old one stays, and making it again changes the own one");
                    hand.Set("worldDirty", false);
                    hand.Set("worldLocations", null);
                    hand.Set("gameFs", null);
                }
            }
            finally { DeleteTestFolder(root); }
        }
    }
}
