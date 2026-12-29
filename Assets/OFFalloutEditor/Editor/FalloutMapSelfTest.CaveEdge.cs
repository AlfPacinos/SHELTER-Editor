using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    public static partial class FalloutMapSelfTest
    {
        /// <summary>How many squares of a map lie behind a way out, in its direction and close to it, and still have a floor tile.</summary>
        private static int GroundBehind(FalloutMap map, int dir, out int grids)
        {
            var at = new List<(float Out, float Along)>();
            foreach (MapObject o in map.Objects[0].Where(o => PidUtil.IsExitGrid(o.Pid)))
            {
                MapScenePainter.HexCenter(o.Tile, out float x, out float y);
                at.Add(CavePlan.FromMouth(dir, x, y));
            }
            grids = at.Count;
            if (grids == 0) return -1;
            float line = at.Max(p => p.Out), low = at.Min(p => p.Along), high = at.Max(p => p.Along);
            int behind = 0;
            for (int s = 0; s < 10000; s++)
            {
                MapScenePainter.SquareTopLeft(s, out float x, out float y);
                (float o, float a) = CavePlan.FromMouth(dir, x + 40f, y + 18f);
                if (o > line + 60f && a > low && a < high && (map.Tiles[0][s] & 0x0FFF) > 1) behind++;
            }
            return behind;
        }

        /// <summary>
        /// Every way out leads off the map, as in the game's own caves: clicked in the middle of a cave it goes to the edge,
        /// and nothing lies behind its exit grids.
        /// </summary>
        private static void TestCaveEdge(GameFileSystem fs, ProtoDatabase db, GameArt art, CaveBrush caves)
        {
            FalloutMap original = FalloutMapIO.ReadBytes(fs.ReadMapForEdit("CAVE6.MAP"), db.SubtypeOf);
            Check(GroundBehind(original, 1, out _) == 0, "Cave edge: nothing lies behind the way out of the game's own CAVE6");
            CaveBrush.Style style = caves.Styles.First(s => s.Maps.Contains("CAVE6"));
            CaveGenerator.Kit kit = CaveGenerator.PrepareModules(caves, style, db);
            string bad = "";
            int made = 0, walked = 0, bare = 0, framed = 0, strange = 0;
            foreach (CaveMouth mouth in caves.Mouths.Where(m => m.Way == null))
                foreach (bool modules in mouth.Dir > 1 || mouth.Label == "Cave 6" ? new[] { false, true } : new[] { false })
                {
                    var plan = new CavePlan();
                    plan.PaintCells(8, 8, 3, CavePlan.Floor);
                    plan.PaintCells(12, 11, 3, CavePlan.Floor);
                    for (int x = 8; x <= 12; x++) plan.PaintCells(x, 10, 1, CavePlan.Floor);
                    int ex = 50, ey = 50, floor = plan.Count(CavePlan.Floor);
                    bool edge = plan.ToEdge(mouth, ref ex, ref ey);
                    plan.PlaceEntrance(mouth, ex, ey);
                    bool kept = plan.Count(CavePlan.Floor) >= floor - 60;
                    var map = FalloutMap.CreateNew("EDGE.MAP", FalloutGame.Fallout2);
                    CaveGenerator.Generate(map, 0, db, kit, plan, 5, null, out int start, art, modules);
                    int behind = GroundBehind(map, mouth.Dir, out int grids);
                    HashSet<int> walk = CaveCheck.Walk(start, CaveCheck.Blocked(map, 0, db));
                    int cut = map.Objects[0].Count(o => PidUtil.IsExitGrid(o.Pid) && !walk.Contains(o.Tile));
                    // Nobody gets past the exit grids to the end of the map.
                    int loose = walk.Count(h => (map.Tiles[0][CaveBrush.SquareOf(h)] & 0x0FFF) <= 1
                        && !map.Objects[0].Any(o => o.Tile == h && PidUtil.IsExitGrid(o.Pid)));
                    CaveCheck c = CaveCheck.Run(map, 0, db, art, plan, style.DarkPids);
                    if (!edge || !kept || behind != 0 || grids < 10 || cut > 0 || loose > 0 || start < 0 || c.UnreachedCells > 0)
                        bad += mouth.Label + (modules ? " (modules)" : "") + ": edge " + edge + ", floor kept " + kept + ", " + behind + " squares behind, " + grids + " exit grids, "
                            + cut + " cut off, " + loose + " hexes past the end, " + c + "; ";
                    foreach (MapObject o in map.Objects[0].Where(o => o.Tile >= 0 && (map.Tiles[0][CaveBrush.SquareOf(o.Tile)] & 0x0FFF) <= 1 && o.ObjectType == ObjectType.Scenery))
                        if ((art.NameOf(o.Fid) ?? "").ToLowerInvariant().StartsWith("black00")) framed++;
                        else if (!CaveBrush.Removable(db, o)) strange++;
                    if (!modules) { walked += walk.Count; bare += c.BareEdges; }
                    made++;
                }
            Check(made > 20 && bad == "", "Cave edge: all " + made + " caves lead off the map behind their way out " + bad);
            // The numbers of the pieces differ from game to game: 0x020008F8 is a cave wall in Mutants Rising and a coat rack in Sonora.
            ProtoInfo tall = CaveGenerator.BlackPiece(db, art, "BLACK002");
            Check(tall != null && string.Equals(art.NameOf(tall.Fid), "black002", StringComparison.OrdinalIgnoreCase)
                && CaveGenerator.BlackPiece(db, art, "nosuchpicture") == null && CaveGenerator.BlackPiece(db, null, "black002") == null && framed > 0,
                "Cave edge: the black frame is found by its picture, and left out where a game has none (" + framed + " pieces, " + strange + " others)");
            Check(bare * 1000 <= 7 * walked, "Cave edge: no more bare edges than the original caves (" + bare + " in " + walked + " hexes)");

            // Floor painted behind an entrance later on: the entrance moves out, and its old opening is floor.
            var later = new CavePlan();
            later.PaintCells(8, 9, 3, CavePlan.Floor);
            CaveMouth left = caves.Mouths.First(m => m.Dir == 1 && m.Way == null);
            int lx = 40, ly = 47;
            later.ToEdge(left, ref lx, ref ly);
            CavePlan.Entrance e = later.PlaceEntrance(left, lx, ly);
            later.PaintCells(14, 9, 2, CavePlan.Floor);
            bool shut = later.ShutEntrances().Count == 1;
            later.SettleEntrances();
            Check(shut && later.Entrances.Count == 1 && later.Entrances[0].X > lx && later.ShutEntrances().Count == 0 && later.Get(lx, ly) != CavePlan.Rock,
                "Cave edge: an entrance moves out when floor is painted behind it (" + lx + " to " + later.Entrances[0].X + ")");
            CaveMouth ladder = caves.Mouths.First(m => m.Way != null);
            int wx = 47, wy = 47;
            Check(later.ToEdge(ladder, ref wx, ref wy) && wx == 47 && wy == 47, "Cave edge: a ladder stays where you put it");
        }
    }
}
