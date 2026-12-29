using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// The way out of a cave leads off the map, as in the game's own caves: the passage goes on past the exit grids, and the
    /// map ends there in a straight line on the screen, framed with the game's black pieces.
    /// </summary>
    public static partial class CaveGenerator
    {
        /// <summary>The game's black pieces: 160 x 168 for an edge at the side, 320 x 148 for one above or below.</summary>
        /// <summary>Pictures of the black pieces. Their numbers differ from game to game, and many games have none.</summary>
        private const string BlackSide = "black002", BlackFlat = "black003";
        /// <summary>Depth of the exit grids before the line, and of the ground behind it, in pixels.</summary>
        private const float GridDepth = 95f, GroundBehind = 40f, CliffRoom = 140f;

        private sealed class WayOut
        {
            public CavePlan.Entrance Entrance;
            public float Line, From = float.MinValue, To = float.MaxValue, Low, High;
            public HashSet<int> Behind = new HashSet<int>();
            public (float Out, float Along) At(float x, float y) { return CavePlan.FromMouth(Entrance.Mouth.Dir, x, y); }
            public (float Out, float Along) Hex(int h) { MapScenePainter.HexCenter(h, out float x, out float y); return At(x, y); }
            public bool Cuts(float along) { return along > From && along < To; }
        }

        /// <summary>The ways out that can lead off the map. With carve, the passage gets ground behind the line.</summary>
        private static List<WayOut> WaysOut(HashSet<int> inside, CavePlan plan, bool carve)
        {
            var ways = new List<WayOut>();
            foreach (CavePlan.Entrance e in plan.Entrances.Where(e => e.Mouth.Way == null))
            {
                // Up and down the passage runs slantwise: there the map ends a little further out.
                bool flat = e.Mouth.Dir > 1;
                WayOut way = null;
                foreach (float further in carve ? new[] { flat ? 50f : 0f } : new[] { 0f, 30f, 60f, 90f, 120f })
                    if ((way = LeadOut(inside, e, carve, further)) != null) break;
                if (way != null) ways.Add(way);
            }
            return ways;
        }

        /// <summary>Where the map can end behind one way out; null when other floor lies beside or behind it.</summary>
        private static WayOut LeadOut(HashSet<int> inside, CavePlan.Entrance e, bool carve, float further)
        {
            var way = new WayOut { Entrance = e };
            bool flat = e.Mouth.Dir > 1;
            var exits = new HashSet<int>();
            foreach (var sq in e.Mouth.Squares)
                foreach (MapObject o in sq.objects.Where(o => PidUtil.IsExitGrid(o.Pid)))
                {
                    int h = HexAt(e, 2 * sq.dx + o.Tile % 200, 2 * sq.dy + o.Tile / 200);
                    if (h >= 0 && InMiddle(h) && inside.Contains(h)) exits.Add(h);
                }
            if (exits.Count < 5) return null;
            way.Line = exits.Average(h => way.Hex(h).Out) + further;
            float middle = exits.Average(h => way.Hex(h).Along), wide = (flat ? CavePlan.FreeSideFlat : CavePlan.FreeSide) - 30f;
            int step = e.Mouth.Dir == 1 ? 1 : e.Mouth.Dir == 0 ? -1 : e.Mouth.Dir == 2 ? -HW : HW, steps = flat ? 24 : 14;
            foreach (int h in exits)
                for (int i = 1; i <= steps && InMiddle(h + i * step); i++) way.Behind.Add(h + i * step);
            // The passage itself: floor before the line that hangs together with the exit grids.
            var piece = new HashSet<int>(exits.Concat(way.Behind));
            var queue = new Queue<int>(piece);
            while (queue.Count > 0)
                foreach (int n in HexLattice.Ring1(queue.Dequeue()))
                    if (n >= 0 && inside.Contains(n) && way.Hex(n).Out > way.Line - CavePlan.FreeFront && piece.Add(n)) queue.Enqueue(n);
            var mouth = new HashSet<int>(e.Footprint().Where(s => s.x >= 0 && s.y >= 0 && s.x < 100 && s.y < 100)
                .SelectMany(s => CaveBrush.HexesOfSquare(s.y * 100 + s.x)));
            mouth.UnionWith(way.Behind);
            bool Near(int h) { return Math.Abs(way.Hex(h).Along - middle) < wide; }
            // The cave goes on behind the line: cutting it there would cut it in two.
            if (piece.Any(h => Near(h) && way.Hex(h).Out > way.Line + GroundBehind && !mouth.Contains(h))) return null;
            var own = new HashSet<int>(piece.Where(h => Near(h) || way.Behind.Contains(h)));
            foreach (int h in inside.Where(h => !own.Contains(h)))
            {
                (float o, float a) = way.Hex(h);
                if (o < way.Line - (carve && !piece.Contains(h) ? CavePlan.FreeFront : 20f)) continue;
                if (a < middle) way.From = Math.Max(way.From, a + CliffRoom); else way.To = Math.Min(way.To, a - CliffRoom);
            }
            // Only as far as it can be seen before the black frame, and only where there is floor to walk on.
            List<(float Out, float Along)> seen = own.Where(h => carve || inside.Contains(h)).Select(way.Hex)
                .Where(p => p.Out < way.Line + GroundBehind).ToList();
            if (seen.Count(p => p.Out > way.Line - 30f) < 5) return null;
            way.Low = seen.Min(p => p.Along);
            way.High = seen.Max(p => p.Along);
            return way.From > way.Low - 20f || way.To < way.High + 20f ? null : way;
        }

        /// <summary>Ends the map behind a way out and lays its exit grids over the whole width of the passage. Returns how many.</summary>
        private static int CutOutside(FalloutMap map, int elevation, ProtoDatabase db, GameArt art, WayOut way, HashSet<int> floor, HashSet<int> squares)
        {
            List<MapObject> things = map.Objects[elevation];
            bool Past(int h) { return way.Hex(h).Out > way.Line + 10f && way.Cuts(way.Hex(h).Along); }
            foreach (MapObject o in things.Where(o => o.Tile >= 0 && CaveBrush.Removable(db, o) && Past(o.Tile)).ToList()) map.RemoveObject(o);
            float end = way.Line;
            for (int s = 0; s < 10000; s++)
            {
                MapScenePainter.SquareTopLeft(s, out float x, out float y);
                (float o, float a) = way.At(x + 40f, y + 18f);
                end = Math.Max(end, o);
                if (o <= way.Line + 45f || !way.Cuts(a)) continue;
                map.Tiles[elevation][s] = ((uint)MapConstants.NoTile << 16) | (uint)MapConstants.NoTile;
                squares.Remove(s);
            }
            bool Gone(int h) { return (map.Tiles[elevation][CaveBrush.SquareOf(h)] & 0x0FFF) <= MapConstants.NoTile; }
            floor.RemoveWhere(h => way.Cuts(way.Hex(h).Along) && (way.Hex(h).Out > way.Line + GroundBehind || Gone(h)));
            // The exit grids: the floor before the line that hangs together with the ground behind it.
            bool Here(int h) { return way.Hex(h).Along > way.Low - 40f && way.Hex(h).Along < way.High + 40f; }
            var grids = new HashSet<int>(floor.Where(h => way.Hex(h).Out > way.Line - 30f && Here(h)));
            var queue = new Queue<int>(grids);
            while (queue.Count > 0)
                foreach (int n in HexLattice.Ring1(queue.Dequeue()))
                    if (n >= 0 && floor.Contains(n) && way.Hex(n).Out > way.Line - GridDepth && Here(n) && grids.Add(n)) queue.Enqueue(n);
            MapObject model = way.Entrance.Mouth.Squares.SelectMany(s => s.objects).First(o => PidUtil.IsExitGrid(o.Pid));
            bool InTheWay(MapObject o) { return PidUtil.IsExitGrid(o.Pid) || o.ObjectType == ObjectType.Scenery && CaveBrush.Removable(db, o); }
            foreach (MapObject o in things.Where(o => grids.Contains(o.Tile) && InTheWay(o)).ToList()) map.RemoveObject(o);
            foreach (int h in grids) PlaceAt(map, elevation, model, h);
            Frame(map, elevation, db, art, way, end);
            return grids.Count;
        }

        /// <summary>Exit grids on a hex nobody can walk to are of no use.</summary>
        private static int DropFarGrids(FalloutMap map, int elevation, ProtoDatabase db, int start)
        {
            if (start < 0) return 0;
            HashSet<int> walk = CaveCheck.Walk(start, CaveCheck.Blocked(map, elevation, db));
            List<MapObject> far = map.Objects[elevation].Where(o => o.Tile >= 0 && PidUtil.IsExitGrid(o.Pid) && !walk.Contains(o.Tile)).ToList();
            foreach (MapObject o in far) map.RemoveObject(o);
            return far.Count;
        }

        /// <summary>Black pieces along the line, and along both ends of the cut when the cave goes on beside it.</summary>
        private static void Frame(FalloutMap map, int elevation, ProtoDatabase db, GameArt art, WayOut way, float end)
        {
            ProtoInfo tall = BlackPiece(db, art, BlackSide), wide = BlackPiece(db, art, BlackFlat);
            // Without them the map just ends there, as in the caves of the games that have none.
            if (tall == null || wide == null) return;
            float x0 = 0f, x1 = 48f * 99 + 32f * 99 + 80f, y0 = -12f * 99, y1 = 24f * 99 + 36f;
            bool side = way.Entrance.Mouth.Dir <= 1;
            float from = Math.Max(way.From, side ? y0 : x0), to = Math.Min(way.To, side ? y1 : x1);
            var ends = new List<float>();
            if (way.From > float.MinValue) ends.Add(way.From + (side ? 74f : 80f));
            if (way.To < float.MaxValue) ends.Add(way.To - (side ? 74f : 80f));
            // Steps that keep a row of pieces perfectly straight on the hexes: 48 pixels up or down, 64 sideways.
            void Row(bool upright, float across, float a, float b)
            {
                float step = upright ? 144f : 256f, half = upright ? 84f : 160f;
                for (float p = a + half; ; p += step)
                {
                    // The last piece ends where the row ends.
                    float at = Math.Max(a + half, Math.Min(p, b - half));
                    // Near a corner of the map there may be no hex to stand on: then the piece goes a little higher.
                    for (int up = 0; up < 3; up++)
                        if (Black(map, elevation, upright ? tall : wide, art, upright,
                            upright ? across : at, upright ? at - 48f * up : across) || !upright) break;
                    if (p + half >= b) return;
                }
            }
            float sign = way.Entrance.Mouth.Dir == 1 || way.Entrance.Mouth.Dir == 2 ? -1f : 1f;
            Row(side, sign * (way.Line + (side ? 80f : 74f)), from, to);
            foreach (float cut in ends) Row(!side, cut, Math.Min(sign * way.Line, sign * end), Math.Max(sign * way.Line, sign * end));
        }

        /// <summary>The scenery with this picture, or null when the game has none.</summary>
        public static ProtoInfo BlackPiece(ProtoDatabase db, GameArt art, string picture)
        {
            return art == null ? null : db.Catalog.FirstOrDefault(p => PidUtil.TypeOf(p.Pid) == (int)ObjectType.Scenery
                && string.Equals(art.NameOf(p.Fid), picture, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>One black piece with its middle at a place on the screen.</summary>
        private static bool Black(FalloutMap map, int elevation, ProtoInfo proto, GameArt art, bool upright, float x, float y)
        {
            // A picture stands on its hex, moved by the offsets of its file.
            FrmFrame frame = art.GetObjectFrame(proto.Fid, 0, 0);
            float foot = y + (upright ? 84f : 74f) - 1f;
            if (frame != null) { x -= frame.ArtOffsetX + frame.OffsetX; foot -= frame.ArtOffsetY + frame.OffsetY; }
            int best = -1;
            float near = 40f * 40f;
            for (int h = 0; h < MapConstants.HexCount; h++)
            {
                MapScenePainter.HexCenter(h, out float hx, out float hy);
                float d = (hx - x) * (hx - x) + (hy - foot) * (hy - foot);
                if (d < near) { near = d; best = h; }
            }
            if (best < 0) return false;
            map.Objects[elevation].Add(MapObjectFactory.CreateFromProto(map, proto, best, elevation, 0, true));
            return true;
        }
    }
}
