using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Where a blocker may lie on one level: never on the player start, a door, stairs, an exit grid, a person, an item or the
    /// hex of a script, and never on the last free hex beside one of them.
    /// </summary>
    public sealed class BlockerGround
    {
        /// <summary>Hexes nobody can walk on, new blockers included. Doors count as open.</summary>
        public readonly HashSet<int> Blocked;
        /// <summary>Hexes people must get to, or leave from.</summary>
        public readonly HashSet<int> Targets = new HashSet<int>();
        private readonly HashSet<int> containers = new HashSet<int>();

        public BlockerGround(FalloutMap map, int elevation, ProtoDatabase db)
        {
            Blocked = CaveCheck.Blocked(map, elevation, db);
            if (map.EnteringElevation == elevation && map.EnteringTile >= 0 && map.EnteringTile < MapConstants.HexCount) Targets.Add(map.EnteringTile);
            foreach (MapObject o in map.Objects[elevation])
            {
                if (o.Tile < 0 || o.Tile >= MapConstants.HexCount) continue;
                if (BuildingTemplate.IsDoor(db, o.Pid)) Blocked.Remove(o.Tile);
                if (SolidShapes.IsContainer(db, o.Pid)) containers.Add(o.Tile);
                else if (IsTarget(o, db)) Targets.Add(o.Tile);
            }
            foreach (MapScriptRecord s in map.Scripts.SelectMany(l => l))
                if (PidUtil.ScriptTypeOfSid(s.Sid) == (int)ScriptType.Spatial && (s.BuiltTile >> 29 & 7) == elevation) Targets.Add(s.BuiltTile & 0x03FFFFFF);
            Targets.RemoveWhere(t => t < 0 || t >= MapConstants.HexCount);
        }

        /// <summary>Doors, stairs, elevators, ladders, exit grids, people and loose items.</summary>
        private static bool IsTarget(MapObject o, ProtoDatabase db)
        {
            if (o.ObjectType == ObjectType.Critter || o.ObjectType == ObjectType.Item || PidUtil.IsExitGrid(o.Pid)) return true;
            return o.ObjectType == ObjectType.Scenery && db.TryGet(o.Pid, out ProtoInfo p) && p.Subtype.HasValue && p.Subtype.Value < 5;
        }

        public IEnumerable<int> Containers { get { return containers; } }

        /// <summary>Blocks the hexes that may be blocked and returns them. The owner is the object they are for.</summary>
        public List<int> Take(MapObject owner, List<int> hexes)
        {
            var taken = new List<int>();
            bool container = owner.ObjectType == ObjectType.Item;
            // Solid scenery fills its own hex. A container must keep a free side, or nobody can open it.
            if (!container) Blocked.Add(owner.Tile);
            foreach (int hex in hexes)
            {
                if (Blocked.Contains(hex) || Targets.Contains(hex) || (containers.Contains(hex) && hex != owner.Tile)) continue;
                if (HexLattice.Ring1(hex).Any(n => (Targets.Contains(n) || containers.Contains(n) || (container && n == owner.Tile)) && ClosesSide(n, hex))) continue;
                Blocked.Add(hex);
                taken.Add(hex);
            }
            return taken;
        }

        /// <summary>
        /// True when blocking a hex closes one side of the hex beside it. The free hexes round a door in a wall lie on two sides,
        /// and each must keep one; round a person on open ground they are all one side.
        /// </summary>
        private bool ClosesSide(int target, int hex)
        {
            var ring = new int[6];
            int at = -1;
            for (int i = 0; i < 6; i++) { ring[i] = HexLattice.Step(target, HexLattice.Offsets[i]); if (ring[i] == hex) at = i; }
            bool Free(int i) { int h = ring[(at + i + 6) % 6]; return h >= 0 && !Blocked.Contains(h); }
            return !Free(1) && !Free(-1);
        }
    }
}
