using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// Adds and removes the invisible blockers of wide scenery and containers. The map file does not say which object a
    /// blocker belongs to, so that is worked out from the object's shape each time.
    /// </summary>
    public static class SceneryBlockers
    {
        /// <summary>Stops walking, but lets light, sight and shots through. The original maps use it 28,000 times.</summary>
        public const int SeeThroughPid = 0x02000043;
        private const int ShootThruFlag = unchecked((int)0x80000000);
        /// <summary>No shape reaches further than this from its own hex, in screen pixels.</summary>
        private const float FarX = 16 * 16f, FarY = 16 * 12f;

        public static ProtoInfo SeeThroughProto(ProtoDatabase db)
        {
            if (db == null) return null;
            if (BuildingTemplate.IsBlocker(db, SeeThroughPid)) return db.ByPid[SeeThroughPid];
            return db.Catalog.FirstOrDefault(p => (p.Flags & ShootThruFlag) != 0 && BuildingTemplate.IsBlocker(db, p.Pid)) ?? WallBlockers.FindBlockerProto(db);
        }

        /// <summary>Every hex the object needs blocked, on free ground or not.</summary>
        public static List<int> Hexes(MapObject o, ProtoDatabase db, GameArt art, out bool learned)
        {
            learned = false;
            if (o == null || o.Tile < 0 || db == null) return new List<int>();
            if (o.ObjectType == ObjectType.Wall)
            {
                if (!db.TryGet(o.Pid, out ProtoInfo wall) || !WallBlockers.WantsBlockers(wall) || BuildingTemplate.IsHiddenWall(o.Pid)) return new List<int>();
                FrmFrame frame = art == null ? null : art.GetObjectFrame(o.Fid, o.Rotation, 0);
                return WallBlockers.CoveredHexes(frame, o.Tile, o.X, o.Y).Where(h => h != o.Tile).ToList();
            }
            SolidShapes.Shape shape = SolidShapes.For(db, art, o);
            learned = shape.Learned;
            return shape.Offsets.Select(off => HexLattice.Step(o.Tile, off)).Where(h => h >= 0).ToList();
        }

        /// <summary>The hexes that would get a blocker now. The object may stand on the map already or not yet (the placement picture).</summary>
        public static List<int> Plan(FalloutMap map, MapObject o, ProtoDatabase db, GameArt art, BlockerGround ground = null, Func<int, bool> only = null)
        {
            List<int> hexes = Hexes(o, db, art, out _);
            if (o != null && o.ObjectType == ObjectType.Wall)
            {
                if (o.Tile < 0 || db == null || !db.TryGet(o.Pid, out ProtoInfo wall) || !WallBlockers.WantsBlockers(wall) || BuildingTemplate.IsHiddenWall(o.Pid)) return new List<int>();
                return WallBlockers.Needed(map, o.Elevation, art == null ? null : art.GetObjectFrame(o.Fid, o.Rotation, 0), o.Tile, o.X, o.Y, db);
            }
            if (only != null) hexes.RemoveAll(h => !only(h));
            return hexes.Count == 0 ? hexes : (ground ?? new BlockerGround(map, o.Elevation, db)).Take(o, hexes);
        }

        /// <summary>Puts the blockers on the map, just before the object in the list, so what looks for the last object of a hex still finds it.</summary>
        public static List<MapObject> Put(FalloutMap map, MapObject owner, List<int> hexes, ProtoInfo blocker, List<MapObject> reuse = null)
        {
            var added = new List<MapObject>();
            if (blocker == null) return added;
            List<MapObject> list = map.Objects[owner.Elevation];
            foreach (int hex in hexes)
            {
                MapObject b = reuse != null && added.Count < reuse.Count ? reuse[added.Count] : MapObjectFactory.CreateFromProto(map, blocker, hex, owner.Elevation, 0, false);
                b.Tile = hex;
                added.Add(b);
            }
            list.InsertRange(Math.Max(0, list.IndexOf(owner)), added);
            return added;
        }

        public static List<MapObject> AddFor(FalloutMap map, MapObject owner, ProtoDatabase db, GameArt art, Func<int, bool> only = null)
        {
            return Put(map, owner, Plan(map, owner, db, art, null, only), SeeThroughProto(db));
        }

        /// <summary>After a move: lays the object's blockers at its new place. The same ones, so they stay known as its own.</summary>
        public static int PutAgain(FalloutMap map, MapObject owner, ProtoDatabase db, GameArt art, List<MapObject> old)
        {
            ProtoInfo blocker = owner.ObjectType == ObjectType.Wall ? WallBlockers.FindBlockerProto(db) : SceneryBlockers.SeeThroughProto(db);
            return Put(map, owner, Plan(map, owner, db, art), blocker, old).Count;
        }

        /// <summary>
        /// The blockers that are there for this object alone. A learned shape claims every blocker in it. A shape judged from the
        /// picture, and a wall, claim only blockers placed together with the object: "left" counts the others.
        /// </summary>
        public static List<MapObject> Of(FalloutMap map, MapObject owner, ProtoDatabase db, GameArt art, out int left)
        {
            left = 0;
            var hexes = new HashSet<int>(Hexes(owner, db, art, out bool learned));
            HashSet<int> gaps = Gaps(map, owner, hexes, db);
            hexes.UnionWith(gaps);
            if (hexes.Count == 0) return new List<MapObject>();
            List<MapObject> all = map.Objects[owner.Elevation];
            var mine = all.Where(b => hexes.Contains(b.Tile) && BuildingTemplate.IsBlocker(db, b.Pid)).ToList();
            // Only a blocker of the kind walls get closes a gap: one placed by hand is another kind (but not in Fallout 1).
            ProtoInfo ofWalls = gaps.Count > 0 ? WallBlockers.FindBlockerProto(db) : null;
            mine.RemoveAll(b => gaps.Contains(b.Tile) && (ofWalls == null || b.Pid != ofWalls.Pid));
            if (mine.Count == 0) return mine;
            bool sure = ofWalls != null && SeeThroughProto(db)?.Pid != ofWalls.Pid;
            MapScenePainter.HexCenter(owner.Tile, out float cx, out float cy);
            foreach (MapObject other in all)
            {
                if (other == owner || other.Tile < 0 || BuildingTemplate.IsBlocker(db, other.Pid)) continue;
                MapScenePainter.HexCenter(other.Tile, out float x, out float y);
                if (Mathf.Abs(x - cx) > FarX * 2f || Mathf.Abs(y - cy) > FarY * 2f) continue;
                List<int> needs = Hexes(other, db, art, out _);
                if (needs.Count > 0) mine.RemoveAll(b => needs.Contains(b.Tile));
            }
            if (learned) return mine;
            // New objects get their numbers one after the other, and the map file keeps them.
            // The gap between two walls may have been closed for the other one: it is open ground when either goes.
            bool Other(MapObject b) { return !(sure && gaps.Contains(b.Tile)) && (b.Id <= owner.Id || b.Id > owner.Id + hexes.Count); }
            left = mine.Count(Other);
            mine.RemoveAll(Other);
            return mine;
        }

        /// <summary>The gaps between this wall and the next ones that no other pair of walls needs closed.</summary>
        private static HashSet<int> Gaps(FalloutMap map, MapObject owner, HashSet<int> covered, ProtoDatabase db)
        {
            var gaps = new HashSet<int>();
            if (owner.ObjectType != ObjectType.Wall || owner.Tile < 0 || !db.TryGet(owner.Pid, out ProtoInfo p) || !WallBlockers.WantsBlockers(p) || BuildingTemplate.IsHiddenWall(owner.Pid)) return gaps;
            HashSet<int> walls = WallBlockers.SolidNear(map, owner.Elevation, owner.Tile, db);
            foreach (int h in HexLattice.Ring1(owner.Tile))
            {
                if (h < 0 || covered.Contains(h) || !WallBlockers.IsGap(map, owner.Elevation, owner.Tile, h, walls)) continue;
                List<int> others = HexLattice.Ring1(h).Where(n => n != owner.Tile && walls.Contains(n)).ToList();
                if (!others.Any(a => others.Any(b => a != b && !HexLattice.Ring1(a).Contains(b)))) gaps.Add(h);
            }
            return gaps;
        }

        public static int RemoveOf(FalloutMap map, MapObject owner, ProtoDatabase db, GameArt art, out int left)
        {
            List<MapObject> mine = Of(map, owner, db, art, out left);
            foreach (MapObject b in mine) map.RemoveObject(b);
            return mine.Count;
        }

        /// <summary>What a click on a hex means: the object there, or the wide one that blocks it, and a blocker only when it stands alone.</summary>
        public static MapObject ObjectAt(FalloutMap map, int elevation, int tile, ProtoDatabase db, GameArt art = null)
        {
            if (elevation < 0 || elevation >= map.Objects.Length) return null;
            MapObject here = map.Objects[elevation].LastOrDefault(o => o.Tile == tile && !BuildingTemplate.IsBlocker(db, o.Pid)) ?? map.FindObjectByTile(elevation, tile);
            if (here == null || art == null || !BuildingTemplate.IsBlocker(db, here.Pid)) return here;
            MapScenePainter.HexCenter(tile, out float cx, out float cy);
            return map.Objects[elevation].LastOrDefault(o =>
            {
                if (o.Tile < 0 || o.ObjectType == ObjectType.Wall || BuildingTemplate.IsBlocker(db, o.Pid)) return false;
                MapScenePainter.HexCenter(o.Tile, out float x, out float y);
                return Mathf.Abs(x - cx) <= FarX && Mathf.Abs(y - cy) <= FarY && Hexes(o, db, art, out _).Contains(tile);
            }) ?? here;
        }

        /// <summary>The scenery and containers that have blockers of their own and stay when a cave is made here, for BlockAgain.</summary>
        public static List<MapObject> Staying(FalloutMap map, int elevation, ProtoDatabase db, GameArt art)
        {
            if (!map.HasElevation(elevation)) return new List<MapObject>();
            return map.Objects[elevation].Where(o => (o.ObjectType == ObjectType.Scenery || o.ObjectType == ObjectType.Item) && !CaveBrush.Removable(db, o) && Of(map, o, db, art, out _).Count > 0).ToList();
        }

        public static void BlockAgain(FalloutMap map, List<MapObject> objects, ProtoDatabase db, GameArt art)
        {
            foreach (MapObject o in objects) if (map.Objects[o.Elevation].Contains(o)) AddFor(map, o, db, art);
        }
    }
}
