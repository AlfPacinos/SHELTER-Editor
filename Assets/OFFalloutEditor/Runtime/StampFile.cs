using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// A stamp of the Gecko map editor or of M.U.C.K.: a .json file with the numbers of objects and tiles, and how far each lies from
    /// one hex. It holds no pictures, so it only means something with the game it was cut from.
    /// </summary>
    [Serializable]
    public sealed class StampFile
    {
        [Serializable] public sealed class Thing { public int dxHex, dyHex, direction; public uint proPid, frmPid, flags; }
        [Serializable] public sealed class Tile { public int dxTile, dyTile, tileId; }
        [Serializable] public sealed class Variant
        {
            public string label = "";
            public int anchorHex;
            public List<Thing> objects = new List<Thing>();
            public List<Tile> floor = new List<Tile>(), roof = new List<Tile>();
        }
        [Serializable] public sealed class Origin { public string game = "", map = ""; public int elevation; }
        [Serializable] public sealed class Shelf { public string game = "", origin = ""; }

        public string name = "", credit = "";
        public List<Variant> variants = new List<Variant>();
        public Origin source = new Origin();
        public Shelf library = new Shelf();

        public static StampFile Read(string path)
        {
            StampFile f;
            try { f = JsonUtility.FromJson<StampFile>(File.ReadAllText(path)); }
            catch (ArgumentException ex) { throw new InvalidDataException("This is not a stamp: " + Path.GetFileName(path) + ". " + ex.Message); }
            if (f == null || f.variants == null || f.variants.Count == 0) throw new InvalidDataException("There is no stamp in " + Path.GetFileName(path) + ".");
            return f;
        }

        /// <summary>The hex of a thing, or -1 off the map.</summary>
        public static int HexOf(Variant v, Thing t)
        {
            int x = v.anchorHex % 200 + t.dxHex, y = v.anchorHex / 200 + t.dyHex;
            return x < 0 || y < 0 || x > 199 || y > 199 ? -1 : y * 200 + x;
        }

        /// <summary>The square of a tile, or -1 off the map.</summary>
        public static int SquareOf(Variant v, Tile t)
        {
            int at = HexShift.SquareOf(v.anchorHex), x = at % 100 + t.dxTile, y = at / 100 + t.dyTile;
            return x < 0 || y < 0 || x > 99 || y > 99 ? -1 : y * 100 + x;
        }

        /// <summary>How many of its objects the open game does not have.</summary>
        public int Unknown(ProtoDatabase db, int variant = 0) { return variants[variant].objects.Count(o => !db.TryGet(unchecked((int)o.proPid), out _)); }

        /// <summary>The stamp on an empty map, where it lay on its own. Containers are empty, and stairs lead nowhere yet.</summary>
        public FalloutMap ToMap(FalloutGame game, ProtoDatabase db, bool roofs = true, int variant = 0)
        {
            FalloutMap map = FalloutMap.CreateNew("STAMP.MAP", game);
            map.EnsureElevation(0);
            Variant v = variants[variant];
            foreach (Tile t in v.floor)
            {
                int s = SquareOf(v, t);
                if (s >= 0) map.Tiles[0][s] = (map.Tiles[0][s] & 0xFFFF0000u) | (uint)(t.tileId & 0x0FFF);
            }
            foreach (Tile t in v.roof)
            {
                int s = roofs ? SquareOf(v, t) : -1;
                if (s >= 0) map.Tiles[0][s] = (map.Tiles[0][s] & 0xFFFFu) | (uint)(t.tileId & 0x0FFF) << 16;
            }
            foreach (Thing t in v.objects)
            {
                int hex = HexOf(v, t);
                if (hex < 0 || !db.TryGet(unchecked((int)t.proPid), out ProtoInfo proto)) continue;
                MapObject o = MapObjectFactory.CreateFromProto(map, proto, hex, 0, t.direction);
                o.Fid = unchecked((int)t.frmPid);
                o.Flags = unchecked((int)t.flags);
                map.Objects[0].Add(o);
            }
            return map;
        }

        /// <summary>The first variant with the numbers of another game. Pieces that could not come along are left out.</summary>
        public StampFile Converted(PieceImport.Plan plan, ProtoDatabase to)
        {
            Variant v = variants[0];
            var made = new Variant { label = v.label, anchorHex = v.anchorHex };
            foreach (Thing t in v.objects)
            {
                if (!plan.Pids.TryGetValue(unchecked((int)t.proPid), out int pid) || !to.TryGet(pid, out ProtoInfo p)) continue;
                made.objects.Add(new Thing { dxHex = t.dxHex, dyHex = t.dyHex, direction = t.direction, flags = t.flags,
                    proPid = unchecked((uint)pid), frmPid = unchecked((uint)p.Fid) });
            }
            made.floor = v.floor.Select(Other).ToList();
            made.roof = v.roof.Select(Other).ToList();
            return new StampFile { name = name, credit = credit, variants = new List<Variant> { made } };

            Tile Other(Tile t) { return new Tile { dxTile = t.dxTile, dyTile = t.dyTile, tileId = plan.Tiles.TryGetValue(t.tileId, out int id)
                ? id : t.tileId }; }
        }

        /// <summary>A picture of what is on the map, framed closely.</summary>
        public static Texture2D Picture(FalloutMap map, GameArt art, int width, int height)
        {
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            void Take(float x, float y, float w, float up, float down)
            {
                x0 = Mathf.Min(x0, x - w); x1 = Mathf.Max(x1, x + w);
                y0 = Mathf.Min(y0, y - up); y1 = Mathf.Max(y1, y + down);
            }
            for (int s = 0; s < MapConstants.SquareCount; s++)
                if (!GroundFill.IsEmpty(map.Tiles[0][s])) { MapScenePainter.SquareTopLeft(s, out float x, out float y); Take(x + 40f, y + 18f, 44f, 20f, 20f); }
            foreach (MapObject o in map.Objects[0]) { MapScenePainter.HexCenter(o.Tile, out float x, out float y); Take(x, y, 34f, 84f, 14f); }
            return x0 > x1 ? null : MapPreview.RenderArea(map, 0, art, Rect.MinMaxRect(x0, y0, x1, y1), width, height);
        }

        /// <summary>From 0 to 1: how many of its objects stand in the map it was cut from; -1 when it does not say or the game lacks the map.</summary>
        public float Matches(FalloutMap map)
        {
            Variant v = variants[0];
            if (map == null || v.objects.Count == 0 || !map.HasElevation(source.elevation)) return -1f;
            var there = new HashSet<(int, int)>(map.Objects[source.elevation].Select(o => (o.Tile, o.Pid)));
            return v.objects.Count(o => there.Contains((HexOf(v, o), unchecked((int)o.proPid)))) / (float)v.objects.Count;
        }
    }
}
