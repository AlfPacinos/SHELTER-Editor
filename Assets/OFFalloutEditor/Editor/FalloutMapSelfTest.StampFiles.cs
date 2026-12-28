using System;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Stamp files of M.U.C.K. and Gecko: reading them, which game they fit, and putting them down.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestStampFiles(GameFileSystem fs, ProtoDatabase db, GameArt art)
        {
            string temp = Path.Combine(Path.GetTempPath(), "of_stamps_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            try
            {
                FalloutMap from = FalloutMapIO.ReadBytes(fs.ReadMapForEdit("DENBUS1.MAP"), db.SubtypeOf);
                var walls = from.Objects[0].Where(o => o.ObjectType == ObjectType.Wall && o.Tile > 0).Take(12).ToList();
                int anchor = walls[0].Tile, square = HexShift.SquareOf(anchor);
                string Thing(MapObject o, int pid)                 {
                    int dx = o.Tile % 200 - anchor % 200, dy = o.Tile / 200 - anchor / 200;
                    return "{\"dxHex\":" + dx + ",\"dyHex\":" + dy + ",\"proPid\":" + (uint)pid + ",\"frmPid\":" + (uint)o.Fid
                        + ",\"direction\":0,\"flags\":" + (uint)o.Flags + "}";
                }
                string Text(int add, string map) { return "{\"name\":\"x\",\"version\":1,\"variants\":[{\"label\":\"default\",\"anchorHex\":" + anchor + ",\"objects\":[" + string.Join(",", walls.Select(w => Thing(w, w.Pid + add)))
                    + "],\"floor\":[{\"dxTile\":1,\"dyTile\":0,\"tileId\":200}],\"roof\":[{\"dxTile\":2,\"dyTile\":1,\"tileId\":300}]}],\"source\":{\"game\":\"G\",\"map\":\"" + map + "\",\"elevation\":0},\"library\":{\"game\":\"G\",\"origin\":\"G\"}}"; }
                string mine = Path.Combine(temp, "muck", "stamps", "Fallout 2"), other = Path.Combine(temp, "muck", "stamps", "Other");
                foreach (int n in new[] { 1, 2, 10 }) WriteTestText(Path.Combine(mine, "Buildings", "Tents", "Den #" + n + ".json"), Text(0, "DENBUS1"));
                WriteTestText(Path.Combine(other, "Ruins", "Far #1.json"), Text(7, "DENBUS1"));
                WriteTestText(Path.Combine(temp, "muck", "stamps", "Props", "Loose.json"), Text(0, ""));
                WriteTestText(Path.Combine(temp, "muck", "stamps", "Props", "settings.json"), "{\"color\":1}");

                StampLibrary lib = StampLibrary.Open(Path.Combine(temp, "muck"));
                lib.Compare(fs, db);
                string got = string.Join(", ", lib.Sets.Select(s => s.Name + " " + s.Items.Count + " " + s.Fit));
                string order = string.Join(",", lib.Sets[0].Items.Select(i => i.Name));
                Check(got == "Fallout 2 3 Yes, Other 1 No, Props 1 Unsaid" && order == "Den #1,Den #2,Den #10" && lib.Sets[0].Shelves[0] == "Buildings/Tents",
                    "Stamp files: listed by game and kind, and compared with the maps they were cut from (" + got + "; " + order + ")");
                Check(StampLibrary.Open(mine).Sets.Count == 1 && StampLibrary.Open(mine).Count == 3, "Stamp files: the folder of one game can be chosen too");

                StampFile file = StampFile.Read(lib.Sets[0].Items[0].Path);
                FalloutMap map = file.ToMap(FalloutGame.Fallout2, db);
                bool same = walls.All(w => map.Objects[0].Any(o => o.Tile == w.Tile && o.Pid == w.Pid && o.Fid == w.Fid && o.Flags == w.Flags));
                Check(same && file.Matches(from) > 0.999f && (map.Tiles[0][square + 1] & 0xFFF) == 200 && (map.Tiles[0][square + 102] >> 16 & 0xFFF) == 300
                    && file.Unknown(db) == 0, "Stamp files: every piece comes to its hex, with its picture, floor and roof");
                using (var hand = new EditorHand(FalloutMap.CreateNew("STAMPS.MAP", FalloutGame.Fallout2), db, art))
                {
                    hand.Set("gameFs", fs);
                    int objects = hand.Map.Objects[0].Count;
                    hand.Call("PlaceStampFile", lib.Sets[0].Items[0]);
                    hand.Call("PasteAt", BuildingGeometry.Tile(100, 100));
                    int put = hand.Map.Objects[0].Count - objects;
                    int floor = hand.Map.Tiles[0].Count(t => (t & 0xFFF) == 200), roof = hand.Map.Tiles[0].Count(t => (t >> 16 & 0xFFF) == 300);
                    hand.Undo();
                    Check(put == walls.Count && floor == 1 && roof == 1 && hand.Map.Objects[0].Count == objects, "Stamp files: one click puts it down and one Undo takes it away (" + put + ", " + floor + ", " + roof + ")");
                    hand.Set("gameFs", null);
                }
                string wrong = Path.Combine(temp, "bad.json");
                WriteTestText(wrong, "{\"variants\": oops");
                bool told = false;
                try { StampFile.Read(wrong); } catch (InvalidDataException) { told = true; }
                Check(told, "Stamp files: a broken file is refused with a reason");
            }
            finally { try { Directory.Delete(temp, true); } catch (IOException) { } }
        }
    }
}
