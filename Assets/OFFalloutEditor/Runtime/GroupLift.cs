using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>What a group takes along, and what stays where it was.</summary>
    public struct GroupOptions
    {
        public bool Objects, Floor, Roof;
        /// <summary>The floor stays at the old place too.</summary>
        public bool LeaveFloor;
        /// <summary>Plain ground at the edge of a building goes along. Off: it stays, so no seams show around the new place.</summary>
        public bool TakeGround;
        public static GroupOptions All { get { return new GroupOptions { Objects = true, Floor = true, Roof = true }; } }
    }

    /// <summary>
    /// A group picked up from the map: the map without it, and its own pieces. Every place is laid from here again, so moving on
    /// brings back the ground it stood on, and moving back gives the same map.
    /// </summary>
    public sealed class GroupLift
    {
        public GroupOptions Options;
        /// <summary>The squares of the level without the group.</summary>
        public uint[] Under;
        public Dictionary<int, uint> Floor = new Dictionary<int, uint>(), Roof = new Dictionary<int, uint>();
        public HashSet<int> Squares;
        /// <summary>First hexes of the objects and the script areas, in the order of the group.</summary>
        public int[] Home, ZoneHome;
        public int PivotHome, StartHome = -1;
        public Vector2Int By;
        /// <summary>Walls, floor or roof: it moves by whole squares only.</summary>
        public bool Whole;
        public bool Pasted;
        /// <summary>Picked up after a turn, so it can stand on other objects before its first move.</summary>
        public bool Turned;
        /// <summary>First squares it stands on; hexes instead when nothing in it needs whole squares.</summary>
        public HashSet<int> Covers;

        public GroupLift Copy() { return (GroupLift)MemberwiseClone(); }

        /// <summary>A fresh paste has no old place, so what stays there does not matter.</summary>
        public bool Serves(GroupOptions o)
        {
            return o.Objects == Options.Objects && o.Floor == Options.Floor && o.Roof == Options.Roof && (Pasted || (o.LeaveFloor == Options.LeaveFloor && o.TakeGround == Options.TakeGround));
        }

        public static GroupLift Take(FalloutMap map, MapGroup group, GroupOptions options, string[] tileNames, Func<SandBlock> sand)
        {
            uint[] now = map.Tiles[group.Level];
            bool walls = options.Objects && group.Objects.Any(o => o.ObjectType == ObjectType.Wall);
            var lift = new GroupLift { Options = options, Under = (uint[])now.Clone(), Squares = new HashSet<int>(group.Squares), PivotHome = group.Pivot, StartHome = group.HoldsStart ? map.EnteringTile : -1 };
            GroupGround ground = options.Floor ? GroupGround.Around(now, group.Squares, tileNames, sand) : null;
            foreach (int s in group.Squares)
            {
                if (options.Floor && !GroundFill.IsEmpty(now[s]) && !(walls && !options.TakeGround && ground.Plain.Contains(s)))
                {
                    lift.Floor[s] = now[s] & 0xFFFFu;
                    if (!options.LeaveFloor) lift.Under[s] = (lift.Under[s] & 0xFFFF0000u) | (uint)ground.Fill[s];
                }
                if (options.Roof && !GroundFill.IsEmpty(now[s] >> 16))
                {
                    lift.Roof[s] = now[s] >> 16;
                    lift.Under[s] = (lift.Under[s] & 0xFFFFu) | ((uint)MapConstants.NoTile << 16);
                }
            }
            lift.Home = group.Objects.Select(o => o.Tile).ToArray();
            lift.ZoneHome = group.Zones.Select(MapGroup.ZoneTile).ToArray();
            lift.Settle(walls);
            return lift;
        }

        /// <summary>Works out what the pieces cover and how they may move.</summary>
        public void Settle(bool walls)
        {
            Whole = walls || Floor.Count > 0 || Roof.Count > 0;
            IEnumerable<int> hexes = Options.Objects ? Home.Concat(ZoneHome) : Enumerable.Empty<int>();
            Covers = Whole ? new HashSet<int>(hexes.Select(HexShift.SquareOf).Concat(Floor.Keys).Concat(Roof.Keys)) : new HashSet<int>(hexes);
        }

        /// <summary>Keeps the whole group on the map. False when it cannot stand there at all.</summary>
        public bool Fit(ref Vector2Int by)
        {
            if (Covers.Count == 0) return false;
            if (!Whole)
            {
                Vector2Int step = by;
                return Covers.All(h => HexShift.Hex(h, step) >= 0);
            }
            if (!HexShift.Whole(by, out int columns, out int rows)) return false;
            columns = Mathf.Clamp(columns, Covers.Max(s => s % 100) - 99, Covers.Min(s => s % 100));
            rows = Mathf.Clamp(rows, -Covers.Min(s => s / 100), 99 - Covers.Max(s => s / 100));
            by = HexShift.OfSquares(columns, rows);
            return true;
        }

        /// <summary>The level with the group at a place.</summary>
        public uint[] TilesAt(Vector2Int by)
        {
            var tiles = (uint[])Under.Clone();
            if (!HexShift.Whole(by, out int columns, out int rows)) return tiles;
            foreach (var p in Floor) { int s = HexShift.Square(p.Key, columns, rows); if (s >= 0) tiles[s] = (tiles[s] & 0xFFFF0000u) | p.Value; }
            foreach (var p in Roof) { int s = HexShift.Square(p.Key, columns, rows); if (s >= 0) tiles[s] = (tiles[s] & 0xFFFFu) | (p.Value << 16); }
            return tiles;
        }

        /// <summary>True when a hex is under the group at a place.</summary>
        public bool CoversHex(int tile, Vector2Int by)
        {
            int home = HexShift.Hex(tile, -by);
            return home >= 0 && Covers.Contains(Whole ? HexShift.SquareOf(home) : home);
        }
    }
}
