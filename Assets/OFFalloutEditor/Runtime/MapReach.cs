using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Walks a map from the player start, through doors, and says what cannot be reached on that elevation.</summary>
    public static class MapReach
    {
        public sealed class Result
        {
            public bool StartBlocked;
            public int Walkable, Exits, ExitsReached, Critters, CrittersCutOff;
            /// <summary>The first critters nobody can walk to, by hex.</summary>
            public readonly List<int> CutOffAt = new List<int>();
            public readonly List<MapObject> CutOff = new List<MapObject>();
        }

        public static Result Check(FalloutMap map, ProtoDatabase db)
        {
            int e = map.EnteringElevation;
            if (db == null || !map.HasElevation(e) || map.EnteringTile < 0 || map.EnteringTile >= MapConstants.HexCount) return null;
            HashSet<int> blocked = CaveCheck.Blocked(map, e, db);
            // Doors open. A locked one needs a key or a skill, but there is a way.
            foreach (MapObject o in map.Objects[e].Where(o => o.Tile >= 0 && BuildingTemplate.IsDoor(db, o.Pid))) blocked.Remove(o.Tile);
            var r = new Result { StartBlocked = blocked.Contains(map.EnteringTile) };
            HashSet<int> walk = CaveCheck.Walk(map.EnteringTile, blocked);
            r.Walkable = walk.Count;
            bool Near(int tile) { return walk.Contains(tile) || HexLattice.Ring1(tile).Any(walk.Contains); }
            foreach (MapObject o in map.Objects[e].Where(o => o.Tile >= 0))
            {
                if (PidUtil.IsExitGrid(o.Pid)) { r.Exits++; if (Near(o.Tile)) r.ExitsReached++; }
                if (o.ObjectType != ObjectType.Critter) continue;
                r.Critters++;
                if (Near(o.Tile)) continue;
                r.CrittersCutOff++;
                r.CutOff.Add(o);
                if (r.CutOffAt.Count < 5) r.CutOffAt.Add(o.Tile);
            }
            return r;
        }
    }
}
