using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>
    /// A painted world map of one game or mod: what the user painted, the map as it was before the first stroke, and every file as it was
    /// before it was changed. So one can go on painting later, and always go back.
    /// </summary>
    public sealed partial class WorldPainting
    {
        private const string Mark = "SHELTER world 3";
        public WorldPaint Paint;
        public WorldTiles Tiles;
        /// <summary>Ground, fill, how often and table of each square, before painting.</summary>
        private readonly Dictionary<(int, int), string> squares = new Dictionary<(int, int), string>();
        private readonly HashSet<(int, int)> own = new HashSet<(int, int)>();
        /// <summary>Files that were written, with what was there before. Null: there was none in the folder that is written to.</summary>
        private readonly Dictionary<string, byte[]> before = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        private List<byte[]> masks;
        private bool[] sea;
        private byte[] saved;
        /// <summary>What the game has beside the picture, and what it had before painting.</summary>
        private long rules, rulesWas;
        private int seen = -1, kept = -1;
        private long rulesNow;
        /// <summary>Something the user must know after opening, or null.</summary>
        public string Notice { get; private set; }

        public bool InGame { get { return before.Count > 0; } }
        /// <summary>Painted, but not in the game yet.</summary>
        public bool Unsaved { get { return !Paint.Result.AsSpan().SequenceEqual(saved) || Rules() != rules; } }
        /// <summary>Something here is not in the painting's file yet.</summary>
        public bool Unkept { get { return kept != Paint.Version; } }

        private long Rules()
        {
            if (seen != Paint.Version) { rulesNow = Paint.Rules(); seen = Paint.Version; }
            return rulesNow;
        }

        public static WorldPainting Open(GameFileSystem fs, uint[] palette, string file, out string why)
        {
            WorldTiles tiles = WorldTiles.Load(fs, out why);
            if (tiles == null) return null;
            byte[] data = null;
            if (file != null && File.Exists(file))
            {
                try { data = File.ReadAllBytes(file); }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { why = "Your painting of this map could not be read, so nothing was opened. " + ex.Message; return null; }
            }
            WorldPainting w = data == null ? null : Resume(tiles, palette, data);
            if (w != null) return w;
            w = Fresh(fs, tiles, palette);
            if (data == null) return w;
            // The old painting is never written over: it also holds the way back to the first map.
            string aside = file + ".old";
            for (int i = 2; File.Exists(aside); i++) aside = file + ".old" + i;
            try { File.Move(file, aside); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { why = "Your painting of this map does not fit any more, and could not be put aside. " + ex.Message; return null; }
            w.Notice = "This game has another world map now than when you painted it last, or the file of your painting is damaged. A new painting starts from the map the game has now.\n\nYour old painting is kept as " + aside;
            return w;
        }

        private static WorldPainting Fresh(GameFileSystem fs, WorldTiles tiles, uint[] palette)
        {
            var w = new WorldPainting { Tiles = tiles, saved = tiles.Map, masks = tiles.Tiles.Select(t => t.Mask).ToList() };
            foreach (var s in EncounterBook.Load(fs).Squares) w.squares[s.Key] = Text(s.Value);
            w.sea = tiles.Sea(w.GroundWas);
            w.Start((byte[])tiles.Map.Clone(), palette);
            w.rules = w.rulesWas = w.Rules();
            w.kept = w.Paint.Version;
            return w;
        }

        private void Start(byte[] map, uint[] palette)
        {
            Paint = new WorldPaint(map, Tiles.Width, Tiles.Height, palette, WorldGround.Learn(map, Tiles.Width, Tiles.Height, palette, GroundWas, sea),
                sea) { OldWord = GroundWas };
        }

        private static string Text(EncounterBook.Square s) { return string.Join(",", new[] { s.Terrain, s.Fill }.Concat(s.Often).Concat(new[] { s.Table })); }
        private string GroundWas(int x, int y) { return squares.TryGetValue((x, y), out string s) ? s.Split(',')[0] : null; }

        /// <summary>Changes the ground of painted squares. Who one meets there comes from the nearest square that had this ground.</summary>
        private void ChangeSquares(EncounterBook book)
        {
            // The encounters may have been changed since the painting began.
            foreach (EncounterBook.Square s in book.Squares.Values) if (!own.Contains((s.X, s.Y))) squares[(s.X, s.Y)] = Text(s);
            foreach (EncounterBook.Square s in book.Squares.Values)
            {
                var key = (s.X, s.Y);
                string now = Paint.WordOf(s.X, s.Y), was = GroundWas(s.X, s.Y);
                if (now == null || now.Equals(was, StringComparison.OrdinalIgnoreCase))
                {
                    if (own.Remove(key)) Give(s, squares[key]);
                    continue;
                }
                if (own.Contains(key) && now.Equals(s.Terrain, StringComparison.OrdinalIgnoreCase)) continue;
                var like = squares.Where(q => q.Value.Split(',')[0].Equals(now, StringComparison.OrdinalIgnoreCase)).ToList();
                // A mod can lack a ground. Then the square keeps its own, for the game stops at a word it does not know.
                if (like.Count == 0) continue;
                Give(s, like.OrderBy(q => (q.Key.Item1 - s.X) * (q.Key.Item1 - s.X) + (q.Key.Item2 - s.Y) * (q.Key.Item2 - s.Y)).First().Value);
                // The sea at the edge uncovers everything west of it. A new lake must not.
                s.Fill = "No_Fill";
                own.Add(key);
            }
        }

        private static void Give(EncounterBook.Square s, string text)
        {
            string[] p = text.Split(',');
            s.Terrain = p[0];
            s.Fill = p[1];
            s.Often = new[] { p[2], p[3], p[4] };
            s.Table = p[5];
        }

        /// <summary>Places that new water covers. Nobody could reach them.</summary>
        public List<string> Drowned(IEnumerable<WorldLocation> places)
        {
            return places.Where(l => l.X >= 0 && l.Y >= 0 && l.X < Tiles.Width && l.Y < Tiles.Height
                && Paint.Blocked(l.Y * Tiles.Width + l.X) && !sea[l.Y * Tiles.Width + l.X]).Select(l => l.Name).ToList();
        }

        // ---- The file of the painting

        public void Keep(string file)
        {
            var m = new MemoryStream();
            using (var z = new GZipStream(m, System.IO.Compression.CompressionLevel.Fastest, true))
            using (var o = new BinaryWriter(z))
            {
                o.Write(Mark);
                o.Write(rules);
                o.Write(rulesWas);
                o.Write(Tiles.Width);
                o.Write(Tiles.Height);
                Put(o, saved);
                Put(o, Paint.Base);
                Put(o, Paint.Brush);
                Put(o, Paint.Over);
                o.Write((byte)Paint.Grounds.Count);
                foreach (LandGround g in Paint.Grounds) g.Write(o);
                o.Write(Paint.Pieces.Count);
                foreach (LandPiece p in Paint.Pieces) p.Write(o);
                foreach (WorldPaint.Square q in Paint.Squares) { o.Write(q.Ground); o.Write(q.Line); o.Write(q.Piece); o.Write(q.X); o.Write(q.Y); }
                uint[] picture = Paint.Picture;
                byte[] raw = picture == null ? null : new byte[picture.Length * 4];
                if (raw != null) Buffer.BlockCopy(picture, 0, raw, 0, raw.Length);
                Put(o, raw);
                Put(o, sea.Select(b => (byte)(b ? 1 : 0)).ToArray());
                o.Write(masks.Count);
                foreach (byte[] k in masks) Put(o, k);
                o.Write(squares.Count);
                foreach (var s in squares) { o.Write(s.Key.Item1); o.Write(s.Key.Item2); o.Write(s.Value); o.Write(own.Contains(s.Key)); }
                o.Write(before.Count);
                foreach (var b in before) { o.Write(b.Key); Put(o, b.Value); }
            }
            SafeFile.Write(file, m.ToArray(), false);
            kept = Paint.Version;
        }

        private static void Put(BinaryWriter o, byte[] d) { o.Write(d == null ? -1 : d.Length); if (d != null) o.Write(d); }
        private static byte[] Get(BinaryReader r)
        {
            int n = r.ReadInt32();
            if (n < 0) return null;
            byte[] d = r.ReadBytes(n);
            if (d.Length != n) throw new EndOfStreamException();
            return d;
        }

        /// <summary>The painting of last time. Null when the game has another map now than then: another program changed it.</summary>
        private static WorldPainting Resume(WorldTiles tiles, uint[] palette, byte[] data)
        {
            try
            {
                using (var r = new BinaryReader(new GZipStream(new MemoryStream(data), CompressionMode.Decompress)))
                {
                    if (r.ReadString() != Mark) return null;
                    long rules = r.ReadInt64(), rulesWas = r.ReadInt64();
                    if (r.ReadInt32() != tiles.Width || r.ReadInt32() != tiles.Height) return null;
                    var w = new WorldPainting { Tiles = tiles, saved = Get(r), rules = rules, rulesWas = rulesWas };
                    if (!w.saved.AsSpan().SequenceEqual(tiles.Map)) return null;
                    byte[] map = Get(r), brush = Get(r), over = Get(r);
                    if (map.Length != tiles.Map.Length || brush.Length != map.Length || over.Length != map.Length) return null;
                    List<LandGround> grounds = Enumerable.Range(0, r.ReadByte()).Select(i => LandGround.Read(r)).ToList();
                    if (grounds.Count < LandGround.Ready().Count) return null;
                    List<LandPiece> pieces = Enumerable.Range(0, Math.Max(0, Math.Min(short.MaxValue, r.ReadInt32()))).Select(i => LandPiece.Read(r)).ToList();
                    int across = (tiles.Width + WorldPaint.Size - 1) / WorldPaint.Size, down = (tiles.Height + WorldPaint.Size - 1) / WorldPaint.Size;
                    var placed = new WorldPaint.Square[across * down];
                    for (int i = 0; i < placed.Length; i++)
                        placed[i] = new WorldPaint.Square { Ground = r.ReadByte(), Line = r.ReadByte(), Piece = r.ReadInt16(), X = r.ReadInt16(),
                            Y = r.ReadInt16() };
                    byte[] raw = Get(r);
                    w.sea = Get(r).Select(b => b != 0).ToArray();
                    int n = r.ReadInt32();
                    if (n != tiles.Tiles.Count || w.sea.Length != map.Length) return null;
                    w.masks = Enumerable.Range(0, n).Select(i => Get(r)).ToList();
                    for (int i = r.ReadInt32(); i > 0; i--)
                    {
                        var key = (r.ReadInt32(), r.ReadInt32());
                        w.squares[key] = r.ReadString();
                        if (r.ReadBoolean()) w.own.Add(key);
                    }
                    for (int i = r.ReadInt32(); i > 0; i--) { string f = r.ReadString(); w.before[f] = Get(r); }
                    w.Start(map, palette);
                    uint[] picture = raw == null ? null : new uint[raw.Length / 4];
                    if (raw != null) Buffer.BlockCopy(raw, 0, picture, 0, raw.Length);
                    w.Paint.Restore(grounds, pieces, placed, brush, over, picture);
                    w.kept = w.Paint.Version;
                    return w;
                }
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is FormatException || ex is ArgumentException
                || ex is NullReferenceException || ex is OverflowException) { return null; }
        }
    }
}
