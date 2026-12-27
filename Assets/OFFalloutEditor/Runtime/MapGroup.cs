using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// A selected part of one level: its objects, its squares and the script areas in it. It keeps its own objects by name, so
    /// what it lands on never becomes a part of it.
    /// </summary>
    public sealed partial class MapGroup
    {
        public int Level;
        /// <summary>The selected squares, where the group stands now.</summary>
        public HashSet<int> Squares = new HashSet<int>();
        public readonly List<MapObject> Objects = new List<MapObject>();
        /// <summary>Scripts that start when somebody walks into an area. The map does not show them.</summary>
        public readonly List<MapScriptRecord> Zones = new List<MapScriptRecord>();
        public bool HoldsStart;
        /// <summary>The hex in the middle: turns go around it.</summary>
        public int Pivot = -1;
        public GroupLift Lift;

        internal static int ZoneTile(MapScriptRecord zone) { return zone.BuiltTile & 0x03FFFFFF; }
        internal static int LevelOf(int place) { return (int)((uint)place >> 29); }
        private static int ZoneAt(MapScriptRecord zone, int tile, int level) { return PidUtil.PackBuiltTile(tile, level, zone.BuiltTile >> 26 & 7); }

        /// <summary>Everything on the squares. Blockers go with the object they belong to, also over the edge of the area.</summary>
        public static MapGroup Pick(FalloutMap map, int level, IEnumerable<int> squares, ProtoDatabase db, GameArt art)
        {
            var group = new MapGroup { Level = level, Squares = new HashSet<int>(squares) };
            if (!map.HasElevation(level)) return group;
            bool Inside(int tile) { return tile >= 0 && tile < MapConstants.HexCount && group.Squares.Contains(HexShift.SquareOf(tile)); }
            var mine = new HashSet<MapObject>(map.Objects[level].Where(o => Inside(o.Tile)));
            FitBlockers(map.Objects[level], mine, group.Squares, db, art);
            group.Objects.AddRange(map.Objects[level].Where(mine.Contains));
            group.Zones.AddRange(map.Scripts[(int)ScriptType.Spatial].Where(z => LevelOf(z.BuiltTile) == level && Inside(ZoneTile(z))));
            group.HoldsStart = map.EnteringElevation == level && Inside(map.EnteringTile);
            group.FindMiddle();
            return group;
        }

        /// <summary>The picked objects alone, with the blockers that belong to them. No floor, roof or script areas.</summary>
        public static MapGroup OfObjects(FalloutMap map, int level, IEnumerable<MapObject> picked, ProtoDatabase db, GameArt art)
        {
            var group = new MapGroup { Level = level };
            if (!map.HasElevation(level)) return group;
            var mine = new HashSet<MapObject>(picked.Where(o => o != null && map.Objects[level].Contains(o)));
            foreach (MapObject o in mine)
                if (o.Tile >= 0) group.Squares.Add(HexShift.SquareOf(o.Tile));
            if (group.Squares.Count == 0) return group;
            FitBlockers(map.Objects[level], mine, group.Squares, db, art);
            group.Objects.AddRange(map.Objects[level].Where(mine.Contains));
            group.FindMiddle();
            return group;
        }

        private static void FitBlockers(List<MapObject> all, HashSet<MapObject> mine, HashSet<int> squares, ProtoDatabase db, GameArt art)
        {
            if (db == null || art == null || mine.Count == 0 || mine.Count == all.Count) return;
            const int far = 8; // squares: no picture is wider
            int x0 = squares.Min(s => s % 100) - far, x1 = squares.Max(s => s % 100) + far, y0 = squares.Min(s => s / 100) - far, y1 = squares.Max(s => s / 100) + far;
            var ours = new HashSet<int>();
            var theirs = new HashSet<int>();
            var blockers = new List<MapObject>();
            foreach (MapObject o in all)
            {
                if (o.Tile < 0) continue;
                int s = HexShift.SquareOf(o.Tile);
                if (s % 100 < x0 || s % 100 > x1 || s / 100 < y0 || s / 100 > y1) continue;
                if (BuildingTemplate.IsBlocker(db, o.Pid)) { blockers.Add(o); continue; }
                (mine.Contains(o) ? ours : theirs).UnionWith(SceneryBlockers.Hexes(o, db, art, out _));
            }
            foreach (MapObject b in blockers)
            {
                bool we = ours.Contains(b.Tile), they = theirs.Contains(b.Tile);
                if (we && !they) mine.Add(b);
                else if (they && !we) mine.Remove(b);
            }
        }

        private void FindMiddle()
        {
            Pivot = -1;
            List<int> hexes = Objects.Select(o => o.Tile).ToList();
            if (hexes.Count == 0) return;
            float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue;
            foreach (int h in hexes) { MapScenePainter.HexCenter(h, out float x, out float y); x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y); }
            Pivot = HexMath.WorldToHex((x0 + x1) / 2f, (y0 + y1) / 2f, out _);
        }

        /// <summary>Adds an area. What the group has already stays in it.</summary>
        public void Add(FalloutMap map, MapGroup more)
        {
            var all = new HashSet<MapObject>(Objects.Concat(more.Objects));
            Objects.Clear();
            Objects.AddRange(map.Objects[Level].Where(all.Contains));
            Zones.AddRange(more.Zones.Where(z => !Zones.Contains(z)));
            Squares.UnionWith(more.Squares);
            HoldsStart |= more.HoldsStart;
            Lift = null;
            FindMiddle();
        }

        /// <summary>Takes an area out of the group. The map does not change.</summary>
        public void Drop(FalloutMap map, MapGroup less)
        {
            var gone = new HashSet<MapObject>(less.Objects);
            Objects.RemoveAll(gone.Contains);
            Zones.RemoveAll(less.Zones.Contains);
            Squares.ExceptWith(less.Squares);
            if (less.HoldsStart) HoldsStart = false;
            Lift = null;
            FindMiddle();
        }

        /// <summary>
        /// Forgets objects that are no longer on the map. Blockers that were added to its objects join it; had holds what was on
        /// the elevation before, so a blocker the group only stands on stays out.
        /// </summary>
        public void Prune(FalloutMap map, ProtoDatabase db, GameArt art, HashSet<MapObject> had)
        {
            var here = new HashSet<MapObject>(map.Objects[Level]);
            int before = Objects.Count;
            Objects.RemoveAll(o => !here.Contains(o));
            Zones.RemoveAll(z => !map.Scripts[(int)ScriptType.Spatial].Contains(z));
            bool grew = false;
            if (had != null && Squares.Count > 0 && map.Objects[Level].Any(o => !had.Contains(o)))
            {
                var mine = new HashSet<MapObject>(Objects);
                FitBlockers(map.Objects[Level], mine, Squares, db, art);
                mine.RemoveWhere(had.Contains);
                grew = mine.Count > 0;
                if (grew) { mine.UnionWith(Objects); Objects.Clear(); Objects.AddRange(map.Objects[Level].Where(mine.Contains)); }
            }
            Lift = null;
            if (grew || Objects.Count != before) FindMiddle();
        }

        /// <summary>Picks the group up, once for as long as nothing else on the map changes.</summary>
        internal GroupLift PickUp(FalloutMap map, GroupOptions options, string[] tileNames, Func<SandBlock> sand = null)
        {
            if (Lift == null || !Lift.Serves(options)) Lift = GroupLift.Take(map, this, options, tileNames, sand);
            return Lift;
        }

        /// <summary>Puts the picked-up group down, counted from where it was picked up. Objects keep their place in the list of the map.</summary>
        internal void PutAt(FalloutMap map, Vector2Int by, bool moveStart)
        {
            map.Tiles[Level] = Lift.TilesAt(by);
            if (Lift.Options.Objects)
            {
                for (int i = 0; i < Objects.Count; i++) Objects[i].Tile = HexShift.Hex(Lift.Home[i], by);
                for (int i = 0; i < Zones.Count; i++) Zones[i].BuiltTile = ZoneAt(Zones[i], HexShift.Hex(Lift.ZoneHome[i], by), Level);
            }
            // Walls that stay behind are not a part of a floor that went.
            else if (by != Lift.By) { Objects.Clear(); Zones.Clear(); }
            int start = HoldsStart && Lift.StartHome >= 0 ? HexShift.Hex(Lift.StartHome, by) : -1;
            if (start >= 0 && moveStart) map.EnteringTile = start;
            else if (by != Lift.By) HoldsStart = false;
            Lift.By = by;
            if (HexShift.Whole(by, out int columns, out int rows)) Squares = new HashSet<int>(Lift.Squares.Select(s => HexShift.Square(s, columns, rows)).Where(s => s >= 0));
            else Squares = new HashSet<int>(Objects.Select(o => HexShift.SquareOf(o.Tile)));
            if (Lift.PivotHome >= 0) { int p = HexShift.Hex(Lift.PivotHome, by); if (p >= 0) Pivot = p; }
        }

        /// <summary>Takes the group off the map, with the scripts and inventories of its objects.</summary>
        internal void Delete(FalloutMap map)
        {
            map.Tiles[Level] = (uint[])Lift.Under.Clone();
            if (!Lift.Options.Objects) return;
            foreach (MapObject o in Objects) map.RemoveObject(o);
            foreach (MapScriptRecord z in Zones) map.Scripts[(int)ScriptType.Spatial].Remove(z);
        }

        /// <summary>Other objects under the group at a place.</summary>
        internal static List<MapObject> InTheWay(FalloutMap map, int level, GroupLift lift, Vector2Int by, ICollection<MapObject> own)
        {
            if (!map.HasElevation(level)) return new List<MapObject>();
            return map.Objects[level].Where(o => o.Tile >= 0 && !own.Contains(o) && lift.CoversHex(o.Tile, by)).ToList();
        }

        /// <summary>The group as it is now, for a state of the map that Undo can bring back.</summary>
        internal sealed class Mark
        {
            private readonly MapGroup group;
            private readonly int[] at, zones;

            public Mark(MapGroup from, FalloutMap map)
            {
                var place = new Dictionary<MapObject, int>();
                for (int i = 0; i < map.Objects[from.Level].Count; i++) place[map.Objects[from.Level][i]] = i;
                at = from.Objects.Select(o => place[o]).ToArray();
                zones = from.Zones.Select(z => z.Sid).ToArray();
                group = new MapGroup { Level = from.Level, Squares = new HashSet<int>(from.Squares), HoldsStart = from.HoldsStart, Pivot = from.Pivot, Lift = from.Lift?.Copy() };
            }

            public MapGroup On(FalloutMap map)
            {
                var g = new MapGroup { Level = group.Level, Squares = new HashSet<int>(group.Squares), HoldsStart = group.HoldsStart, Pivot = group.Pivot, Lift = group.Lift?.Copy() };
                if (at.Any(i => i >= map.Objects[g.Level].Count)) return null;
                g.Objects.AddRange(at.Select(i => map.Objects[g.Level][i]));
                g.Zones.AddRange(zones.Select(map.FindScriptBySid));
                return g.Zones.Contains(null) ? null : g;
            }
        }
    }
}
