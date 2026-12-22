using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Tells whether a person on a hex would be hidden by a wall or scenery in front, such as the black pieces that frame a map.</summary>
    public sealed class HexCover
    {
        /// <summary>The middle of a standing person, in pixels above the hex.</summary>
        private const float Body = 30f;

        private sealed class Picture { public FrmFrame Frame; public float Left, Top, Foot; public bool Blank; }
        private readonly List<Picture> pictures = new List<Picture>();
        /// <summary>Squares with a plain black tile, such as bld2043: it looks like no floor at all.</summary>
        private readonly HashSet<int> black = new HashSet<int>();

        public HexCover(FalloutMap map, int level, GameArt art, ProtoDatabase db)
        {
            uint[] tiles = map.Tiles[level];
            var blank = Enumerable.Range(0, tiles.Length).GroupBy(s => (int)(tiles[s] & 0x0FFF)).Where(g => g.Key > MapConstants.NoTile && IsBlank(art.GetTileFrame(g.Key)));
            foreach (var g in blank) black.UnionWith(g);
            foreach (MapObject o in map.Objects[level])
            {
                if (o.Tile < 0 || o.Tile >= MapConstants.HexCount || (o.ObjectType != ObjectType.Wall && o.ObjectType != ObjectType.Scenery) || BuildingTemplate.IsBlocker(db, o.Pid)) continue;
                FrmFrame f = art.GetObjectFrame(o.Fid, o.Rotation, o.Frame);
                if (f == null || f.Pixels == null) continue;
                MapScenePainter.HexCenter(o.Tile, out float x, out float y);
                pictures.Add(new Picture { Frame = f, Foot = y, Blank = IsBlank(f), Left = x + f.ArtOffsetX + f.OffsetX + o.X - f.Width * 0.5f, Top = y + f.ArtOffsetY + f.OffsetY + o.Y - f.Height + 1f });
            }
        }

        public bool IsBlack(int hex) { return black.Contains(CaveBrush.SquareOf(hex)); }

        /// <summary>Whether the feet or the body of a person on the hex are hidden, or the ground near it lies under a black piece.</summary>
        public bool Hides(int hex)
        {
            if (IsBlack(hex)) return true;
            MapScenePainter.HexCenter(hex, out float x, out float y);
            return pictures.Any(p => p.Blank
                ? Solid(p, x, y - 4f) || Solid(p, x - 48f, y) || Solid(p, x + 48f, y) || Solid(p, x, y - 36f) || Solid(p, x, y + 36f)
                : p.Foot > y && (Solid(p, x, y - Body) || Solid(p, x, y - 4f)));
        }

        private static bool IsBlank(FrmFrame f) { return f != null && f.Pixels != null && f.Width * f.Height > 400 && f.Pixels.Where(v => v != 0).Distinct().Take(3).Count() < 3; }

        private static bool Solid(Picture p, float x, float y)
        {
            int ix = (int)(x - p.Left), iy = (int)(y - p.Top);
            return ix >= 0 && iy >= 0 && ix < p.Frame.Width && iy < p.Frame.Height && p.Frame.Pixels[iy * p.Frame.Width + ix] != 0;
        }
    }
}
