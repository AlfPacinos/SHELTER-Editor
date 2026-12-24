using System;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self tests for MapFixBatch and the ExitGrid/CritterHp validator and fixes.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestMapFixBatch()
        {
            // Exit grid: bad dest tile, elevation and rotation are counted and fixed;
            // a dest tile of -1 means "leads nowhere" and is left alone.
            var map = FalloutMap.CreateNew("BATCH.MAP", FalloutGame.Fallout2);
            var exitPid = MapConstants.ExitGridFirstPid;
            var exit = new MapObject { Id = 1, Pid = exitPid, Tile = 20100, Elevation = 0, Data = new[] { 0, 0, 99999, 5, 9 } };
            map.Objects[0].Add(exit);
            var nowhere = new MapObject { Id = 2, Pid = exitPid, Tile = 20101, Elevation = 0, Data = new[] { 0, 0, -1, 5, 9 } };
            map.Objects[0].Add(nowhere);

            var db = new ProtoDatabase();
            var issues = MapValidator.Validate(map, CompatibilityOptions.None, db, null);
            int exitIssues = issues.Count(i => i.Fix == MapFix.ExitGrid);
            Check(exitIssues == 3, "ExitGrid validator counts bad tile, elevation and rotation (destTile != -1): " + exitIssues);

            int nowhereIssues = issues.Count(i => i.Object == nowhere && i.Fix == MapFix.ExitGrid);
            Check(nowhereIssues == 0, "ExitGrid validator skips an exit grid whose destination is -1");

            string said = MapFixes.Apply(map, MapFix.ExitGrid, issues, null, null);
            Check(said != null && exit.Data[2] == -1 && exit.Data[3] == 0 && exit.Data[4] == 0, "ExitGrid fix sets bad values to safe defaults");
            Check(nowhere.Data[3] == 5 && nowhere.Data[4] == 9, "ExitGrid fix leaves a -1 destination grid alone");

            // Critter with negative HP.
            var critterProto = new ProtoInfo { Pid = 0x01000002, Fid = 0x01000000, Subtype = null, MaxHp = 10, Sid = -1 };
            var critter = MapObjectFactory.CreateFromProto(map, critterProto, 20102, 0, 0, false);
            critter.Data[8] = -7;
            map.Objects[0].Add(critter);
            var issues2 = MapValidator.Validate(map, CompatibilityOptions.None, db, null);
            int hpIssues = issues2.Count(i => i.Fix == MapFix.CritterHp);
            Check(hpIssues == 1, "CritterHp validator counts a critter with negative hit points");

            string said2 = MapFixes.Apply(map, MapFix.CritterHp, issues2, null, null);
            Check(said2 != null && critter.Data[8] == 0, "CritterHp fix sets negative hit points to 0");

            // CountBadEdges counts missing elevation blocks.
            map.EnsureElevation(1);
            var edges = MapEdgeFile.CreateDefault(map);
            // Remove the block for elevation 1 to simulate a missing block.
            edges.RemoveAll(b => b.Elevation == 1);
            int badEdges = MapFixBatch.CountBadEdges(edges, map);
            Check(badEdges >= 1, "CountBadEdges counts a present elevation without an edge block");

            int fixedEdges = MapFixBatch.ApplyEdges(map, edges);
            Check(fixedEdges >= 1 && edges.Any(b => b.Elevation == 1), "ApplyEdges restores the missing elevation block");

            // BatchCounts / CountInMap / ApplyToMap smoke on a single map (no game folder).
            int countExit = MapFixBatch.CountInMap(map, MapFix.ExitGrid);
            Check(countExit == 0, "CountInMap ExitGrid returns 0 after the fix");

            // StartTurn
            map.EnteringRotation = 9;
            int countStart = MapFixBatch.CountInMap(map, MapFix.StartTurn);
            Check(countStart == 1, "CountInMap StartTurn counts a bad rotation");
            int appliedStart = MapFixBatch.ApplyToMap(map, MapFix.StartTurn);
            Check(appliedStart == 1 && map.EnteringRotation == 0, "ApplyToMap StartTurn resets the rotation");

            // Recovery snapshot listing.
            string temp = Path.Combine(Path.GetTempPath(), "of_recovery_test_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            try
            {
                string snap = Path.Combine(temp, "not opened 2026-01-01 00.00.00.000");
                Directory.CreateDirectory(snap);
                var snaps = MapRecovery.ListSnapshots(temp);
                Check(snaps.Count == 1 && snaps[0].StartsWith("not opened "), "MapRecovery lists recovery snapshots sorted by folder name");
            }
            finally
            {
                try { Directory.Delete(temp, true); } catch { }
            }
        }
    }
}
