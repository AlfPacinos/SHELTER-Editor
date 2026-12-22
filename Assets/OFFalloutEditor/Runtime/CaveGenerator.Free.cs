using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>The free cave brush: the same cliffs as the cave planner makes, but only around the painted squares.</summary>
    public static partial class CaveGenerator
    {
        /// <summary>
        /// Makes the open squares a cave. It is made on an empty map first; then only the squares it needs are taken over, so the
        /// rest of the user's map stays. drawn holds the squares of the last time, and gets those of this time.
        /// </summary>
        public static string DrawFree(FalloutMap map, int elevation, ProtoDatabase db, Kit kit, HashSet<int> open, HashSet<int> drawn, int seed, GameArt art, out int start)
        {
            var plan = new CavePlan();
            foreach (int s in open) plan.Cells[s] = CavePlan.Floor;
            FalloutMap made = FalloutMap.CreateNew("CAVE.MAP", map.Game);
            string report = Generate(made, 0, db, kit, plan, seed, null, out start, art);
            var floor = new HashSet<int>(open);
            if (start >= 0) floor.UnionWith(CaveCheck.Walk(start, CaveCheck.Blocked(made, 0, db)).Select(CaveBrush.SquareOf));
            HashSet<int> region = CaveBrush.Around(floor, 4);
            HashSet<int> clear = new HashSet<int>(region);
            clear.UnionWith(drawn);
            map.EnsureElevation(elevation);
            foreach (MapObject gone in map.Objects[elevation].Where(o => o.Tile >= 0 && clear.Contains(CaveBrush.SquareOf(o.Tile)) && CaveBrush.Removable(db, o)).ToList()) map.RemoveObject(gone);
            foreach (int s in clear) map.SetTileArtId(elevation, s, false, (int)(made.Tiles[0][s] & 0x0FFF), 0, true);
            foreach (MapObject o in made.Objects[0].Where(o => o.Tile >= 0 && clear.Contains(CaveBrush.SquareOf(o.Tile))))
            {
                MapObject copy = o.Clone();
                copy.Elevation = elevation;
                copy.Id = map.AllocateObjectId();
                map.Objects[elevation].Add(copy);
            }
            drawn.Clear();
            drawn.UnionWith(region);
            return report;
        }
    }
}
