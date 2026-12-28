using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Which game or mod a picture comes from, and the strip split by it.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestOrigins()
        {
            string temp = Path.Combine(Path.GetTempPath(), "of_origin_" + Guid.NewGuid().ToString("N").Substring(0, 8)), game = Path.Combine(temp, "My Fallout");
            try
            {
                Directory.CreateDirectory(Path.Combine(game, "mods"));
                WriteTestDat(Path.Combine(game, "master.dat"), "art/scenery/rock.frm", "GAME");
                WriteTestDat(Path.Combine(game, "critter.dat"), "art/critters/man.frm", "GAME");
                WriteTestText(Path.Combine(game, "mods", "one", "art", "scenery", "rock.frm"), "ONE");
                WriteTestText(Path.Combine(game, "mods", "one", "art", "scenery", "tree.frm"), "ONE");
                WriteTestText(Path.Combine(game, "mods", "two", "proto", "scenery", "00000009.pro"), "TWO");
                WriteTestText(Path.Combine(game, "mods", "mods_order.txt"), "one\r\ntwo\r\n");
                WriteTestText(Path.Combine(game, "data", "art", "scenery", "mine.frm"), "MINE");
                using (GameFileSystem fs = GameFileSystem.Open(game))
                {
                    AssetOrigins all = fs.Origins();
                    string names = string.Join(", ", all.Names);
                    Check(names == "My Fallout, one, two, data folder" && all.Base == "My Fallout", "Origins: the game first, then the mods in their order (" + names + ")");
                    const string art = "art/scenery/";
                    Check(all.AddedBy(art + "rock.frm") == "My Fallout" && all.ChangedBy(art + "rock.frm") == "one" && all.AddedBy(art + "tree.frm") == "one"
                        && all.ChangedBy(art + "tree.frm") == "" && all.AddedBy(art + "mine.frm") == "data folder" && all.AddedBy("art/none.frm") == "",
                        "Origins: a changed picture stays one of the game, a new one belongs to its mod");
                    Check(all.AddedBy("proto/scenery/00000009.pro", art + "rock.frm") == "two", "Origins: a new thing with an old picture belongs to the mod");
                }
            }
            finally { try { Directory.Delete(temp, true); } catch (IOException) { } }
        }

        private static void TestStripOrigin(GameFileSystem fs, ProtoDatabase db, GameArt art)
        {
            using (var hand = new EditorHand(FalloutMap.CreateNew("STRIP.MAP", FalloutGame.Fallout2), db, art))
            {
                hand.Set("gameFs", fs);
                Type kinds = hand.Get<object>("stripCategory").GetType();
                var wrong = new List<string>();
                foreach (string kind in new[] { "Walls", "Scenery", "Items", "Critters", "FloorTiles" })
                {
                    hand.Set("stripCategory", Enum.Parse(kinds, kind));
                    hand.Set("stripOrigin", "");
                    hand.Call("RefreshStripList");
                    int Shown() { return hand.Get<List<ProtoInfo>>("stripProtos").Count + hand.Get<List<int>>("stripTiles").Count; }
                    int all = Shown(), sum = 0;
                    var here = (List<KeyValuePair<string, int>>)hand.Call("OriginsHere");
                    foreach (var h in here)
                    {
                        hand.Set("stripOrigin", h.Key);
                        hand.Call("RefreshStripList");
                        if (Shown() != h.Value) wrong.Add(kind + " " + h.Key + " " + Shown() + "/" + h.Value);
                        sum += h.Value;
                    }
                    if (all == 0 || here.Any(h => h.Key.Length > 0) && here[0].Key != fs.Origins().Base) wrong.Add(kind + " begins with " + here.FirstOrDefault().Key);
                    if (sum > all || sum < all * 0.95f) wrong.Add(kind + " " + sum + " of " + all);
                }
                hand.Set("gameFs", null);
                Check(wrong.Count == 0, "Strip: split by game and mod, every part shows as many as it says " + string.Join("; ", wrong));
            }
        }
    }
}
