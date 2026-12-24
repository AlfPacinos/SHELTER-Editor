using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self tests for the Check tab: every repair solves its problem and makes no new one, on broken maps and on the game's own.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static MapMusic checkMusic;
        private static WorldLocations checkPlaces;

        private static List<ValidationIssue> AllIssues(FalloutMap map, ProtoDatabase db, List<EdgeBlock> edges)
        {
            return MapValidator.Validate(map, CompatibilityOptions.HiResPatch, db, edges).Concat(MapMissing.Find(map, db, checkMusic, checkPlaces)).ToList();
        }

        private static HashSet<string> IssueKeys(List<ValidationIssue> issues) { return new HashSet<string>(IssueGroup.Make(issues).Select(g => g.Key)); }

        /// <summary>Applies one repair to a copy. Returns what went wrong, or null.</summary>
        private static string TryFix(FalloutMap original, MapFix fix, ProtoDatabase db, List<EdgeBlock> originalEdges, GameArt art = null)
        {
            FalloutMap map = original.Clone();
            List<EdgeBlock> edges = MapHistory.CloneEdges(originalEdges);
            List<ValidationIssue> before = AllIssues(map, db, edges);
            string said = MapFixes.Apply(map, fix, before, db, edges, checkMusic.IndexOf(map.Name), art);
            if (said == null) return fix + " did nothing";
            List<ValidationIssue> after = AllIssues(map, db, edges);
            if (after.Any(i => i.Fix == fix)) return fix + " left " + after.Count(i => i.Fix == fix) + " (" + after.First(i => i.Fix == fix).Message + ")";
            if (fix == MapFix.Start && art != null && new HexCover(map, map.EnteringElevation, art, db).Hides(map.EnteringTile)) return "Start is hidden";
            if (fix == MapFix.Start && art != null && (art.ResolveTileArt((int)(map.Tiles[map.EnteringElevation][CaveBrush.SquareOf(map.EnteringTile)] & 0x0FFF)) ?? "").ToLowerInvariant().Contains("cav4009")) return "Start is on the rock of a cave";
            // Who can be reached is only known once the start is free, so that note may be new after moving it.
            var fresh = IssueKeys(after).Except(IssueKeys(before)).Where(k => !(fix == MapFix.Start && k.StartsWith("Walking") && k.Contains("critters"))).ToList();
            return fresh.Count == 0 ? null : fix + " made new: " + fresh[0];
        }

        private static void TestCheckTab(GameFileSystem vfs, ProtoDatabase db, GameArt art, int step = 5)
        {
            checkMusic = MapMusic.Load(vfs);
            checkPlaces = WorldLocations.Load(vfs);
            TestBrokenMap(db);
            TestCheckHints(vfs, db);

            int maps = 0, fixes = 0, at = 0;
            var wrong = new List<string>();
            var blockedStarts = new HashSet<string> { "ABUNDGR.MAP", "ENCPRES.MAP", "ENCTRP.MAP", "MBCLOSE.MAP", "NEWRBA.MAP", "RAIDERS2.MAP", "REDDTUN.MAP" };
            foreach (string name in vfs.ListMapNames())
            {
                if (at++ % step != 0 && !blockedStarts.Contains(name.ToUpperInvariant())) continue;
                FalloutMap map;
                try { map = FalloutMapIO.ReadBytes(vfs.ReadMapForEdit(name), db.SubtypeOf); } catch (Exception) { continue; }
                map.Name = name.ToUpperInvariant();
                List<EdgeBlock> edges = MapEdgeFile.CreateDefault(map);
                maps++;
                foreach (MapFix fix in AllIssues(map, db, edges).Select(i => i.Fix).Where(f => f != MapFix.None).Distinct().ToList())
                {
                    string bad = TryFix(map, fix, db, edges, art);
                    if (bad == null) fixes++; else wrong.Add(name + ": " + bad);
                }
            }
            Check(maps > 30 && fixes > maps && wrong.Count == 0, "Check tab: " + fixes + " repairs on " + maps + " maps of the game solve their problem and make no new one" + (wrong.Count > 0 ? " WRONG " + wrong.Count + ": " + string.Join(" | ", wrong.Take(8)) : ""));
            // On this level the rock outside the walls is by far the biggest area.
            FalloutMap cellar = FalloutMapIO.ReadBytes(vfs.ReadMapForEdit("NEWR1A.MAP"), db.SubtypeOf);
            MapFixes.Apply(cellar, MapFix.Start, AllIssues(cellar, db, null), db, null, -1, art);
            Check(MapReach.Check(cellar, db) is MapReach.Result inside && !inside.StartBlocked && inside.Walkable < 5000, "Check tab: the moved player start lies inside the building, not on the rock outside");
            TestCheckEditor(vfs, db, art);
        }

        /// <summary>A small room with floor, a door and an exit outside, then one of every problem.</summary>
        private static FalloutMap CheckRoom(ProtoDatabase db)
        {
            var map = FalloutMap.CreateNew("DESERT1.MAP", FalloutGame.Fallout2);
            for (int y = 40; y < 60; y++) for (int x = 40; x < 60; x++) map.SetTileArtId(0, y * 100 + x, false, 200, 0, false);
            map.EnteringTile = BuildingGeometry.Tile(100, 100);
            map.Objects[0].Add(MapObjectFactory.CreateFromProto(map, db.ByPid[MapConstants.ExitGridFirstPid], BuildingGeometry.Tile(86, 90), 0));
            return map;
        }

        private static void TestBrokenMap(ProtoDatabase db)
        {
            FalloutMap map = CheckRoom(db);
            List<EdgeBlock> edges = MapEdgeFile.CreateDefault(map);
            Check(!AllIssues(map, db, edges).Any(i => i.Fix != MapFix.None || i.Severity != IssueSeverity.Info), "Check tab: a good small map has nothing to repair: " + string.Join(" | ", AllIssues(map, db, edges).Where(i => i.Fix != MapFix.None || i.Severity != IssueSeverity.Info)));
            ProtoInfo wall = db.Catalog.First(p => PidUtil.TypeOf(p.Pid) == (int)ObjectType.Wall), critter = db.Catalog.First(p => PidUtil.TypeOf(p.Pid) == (int)ObjectType.Critter), box = InventorySorter.PickDefaultContainer(db);
            MapObject Add(ProtoInfo p, int tile, int level = 0) { MapObject o = MapObjectFactory.CreateFromProto(map, p, tile, level, 0, false); map.Objects[level].Add(o); return o; }
            Add(wall, map.EnteringTile);                                              // Start
            map.EnteringRotation = 9;                                                 // StartTurn
            MapObject lost = Add(critter, 5), lostWall = Add(wall, 6);
            lost.Tile = -5; lostWall.Tile = 40000;                                    // Place
            map.Objects[2].Add(MapObjectFactory.CreateFromProto(map, critter, 20100, 2, 0, false)); // Level
            MapObject a = Add(critter, BuildingGeometry.Tile(104, 100)), b = Add(critter, BuildingGeometry.Tile(106, 100)), high = Add(critter, BuildingGeometry.Tile(108, 100));
            map.AttachObjectScript(b, 3);
            int freed = b.Id;
            b.Id = a.Id; map.FindScriptBySid(b.Sid).OwnerId = a.Id; high.Id = 20000;  // Id
            map.Name = "my long name.map";                                            // Name
            a.Rotation = 7;                                                           // Turn
            MapObject chest = Add(box, BuildingGeometry.Tile(110, 100));
            MapObjectFactory.AddInventoryItem(map, chest, db.ByPid[41], 1);
            chest.Inventory[0].Item.Tile = 77; chest.InventoryPointer = 12;           // Stored, Pointer
            chest.Inventory[0].Quantity = 0;                                          // Quantity
            chest.Inventory.Add(new InventoryEntry());                                // Broken
            a.Sid = 0x04000099; a.ScriptIndex = 2;                                    // Script
            map.ScriptIndex = -3;                                                     // MapScript
            edges[0].Left = -1;                                                       // Edges
            Check(!MapValidator.Validate(map, CompatibilityOptions.None, null, edges).Any(i => i.Fix == MapFix.Start || i.Fix == MapFix.Place), "Check tab: without the game folder there is no Fix that needs to know the free ground");
            // The writer and the editor never see these numbers as they are here, so each repair is tried alone and then all in order.
            List<MapFix> asked = AllIssues(map, db, edges).Select(i => i.Fix).Where(f => f != MapFix.None).Distinct().OrderBy(f => f).ToList();
            var all = Enum.GetValues(typeof(MapFix)).Cast<MapFix>().Where(f => f != MapFix.None && f != MapFix.Blockers && f != MapFix.BackFloor && f != MapFix.MapNumber && f != MapFix.ExitGrid && f != MapFix.CritterHp).ToList();
            Check(asked.SequenceEqual(all), "Check tab: a broken map offers every kind of repair (missing: " + string.Join(", ", all.Except(asked)) + ")");
            var wrong = asked.Select(f => TryFix(map, f, db, edges)).Where(t => t != null).ToList();
            Check(wrong.Count == 0, "Check tab: each repair alone solves its problem and makes no new one" + (wrong.Count > 0 ? " WRONG: " + string.Join(" | ", wrong) : ""));
            foreach (MapFix f in asked) MapFixes.Apply(map, f, AllIssues(map, db, edges), db, edges, 0);
            List<ValidationIssue> left = AllIssues(map, db, edges).Where(i => i.Severity != IssueSeverity.Info || i.Fix != MapFix.None).ToList();
            Check(left.Count == 0, "Check tab: all repairs together leave no error and no warning" + (left.Count > 0 ? " LEFT: " + string.Join(" | ", left.Take(5)) : ""));
            Check(map.Name == "MY_LONG_.MAP" && a.Id != b.Id && map.FindScriptBySid(b.Sid).OwnerId == b.Id && map.FindScriptBySid(a.Sid)?.Index == 2 && map.EnteringTile != lost.Tile && MapFixes.HasFloor(map, 0, map.EnteringTile) && lost.Tile > 0 && !map.Objects[0].Contains(lostWall) && a.Rotation == 1 && map.HasElevation(2) && chest.Inventory.Count == 1 && chest.Inventory[0].Quantity == 1,
                "Check tab: the repairs keep scripts linked, bring a lost person back and remove a lost wall");
            byte[] data = FalloutMapIO.WriteBytes(map, db.SubtypeOf);
            Check(FalloutMapIO.WriteBytes(FalloutMapIO.ReadBytes(data, db.SubtypeOf), db.SubtypeOf).SequenceEqual(data), "Check tab: the repaired map is saved and read back the same");
            Check(MapFixes.GoodName("a b.map") == "A_B.MAP" && MapFixes.GoodName("???") == "NEWMAP.MAP" && MapFixes.GoodName(null) == "NEWMAP.MAP", "Check tab: a wrong map name becomes one the game accepts");
        }
    }
}
