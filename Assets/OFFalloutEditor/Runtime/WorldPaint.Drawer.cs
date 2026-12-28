using System;
using System.Collections.Generic;

namespace OFFalloutEditor
{
    public sealed partial class WorldPaint
    {
        /// <summary>
        /// Draws one part of the map. Every kind of land near a point has a share of it. The shares go over into each other, and the stones
        /// of each ground decide where exactly, so that no straight line is left between two squares.
        /// </summary>
        private sealed class Drawer
        {
            private const float FarOff = 999;
            private const byte None = 255;
            /// <summary>How soft the shares are, and the sum of a whole one.</summary>
            private const int Wide = 10, Whole = 21 * 21 * 21 * 21;

            /// <summary>One kind of land or water in this part. Copied squares that belong together are one.</summary>
            private sealed class Layer
            {
                public byte Number;
                public int Piece = -1, X, Y, Source;
                public bool Wet;
                public LandGround Ground;
                public byte[] Sheet, Points;
                public float[] Share, FromLand;
            }

            private readonly WorldPaint o;
            private readonly int l, t, r, b, x0, y0, w, h, n;
            private readonly byte[] of;
            private readonly List<Layer> layers = new List<Layer>();
            private readonly Dictionary<(int, int, int, bool), int> known = new Dictionary<(int, int, int, bool), int>();
            private readonly float[] c = new float[3], one = new float[3];
            private float[] high, toNewLand, toNewWater, toWater;
            private bool any;
            private int[] order;

            public Drawer(WorldPaint paint, int left, int top, int right, int bottom)
            {
                o = paint;
                l = left; t = top; r = right; b = bottom;
                x0 = Math.Max(0, l - Reach - 2);
                y0 = Math.Max(0, t - Reach - 2);
                w = Math.Min(o.Width - 1, r + Reach + 2) - x0 + 1;
                h = Math.Min(o.Height - 1, b + Reach + 2) - y0 + 1;
                n = w * h;
                of = new byte[n];
            }

            public void Draw()
            {
                for (int i = 0; i < n; i++) of[i] = LayerOf((y0 + i / w) * o.Width + x0 + i % w);
                if (!any)
                {
                    for (int y = t; y <= b; y++) Buffer.BlockCopy(o.Base, y * o.Width + l, o.Result, y * o.Width + l, r - l + 1);
                    return;
                }
                Prepare();
                for (int y = t; y <= b; y++) for (int x = l; x <= r; x++) Point(x, y);
            }

            private byte LayerOf(int p)
            {
                byte k = o.what[p];
                any |= k != 0;
                if (k == UserPicture || k != 0 && k != CopiedLand && o.Grounds[k - 1].Is == LandGround.Shape.Road) return None;
                bool wet = o.Wet[p];
                int piece = -1, ox = 0, oy = 0;
                if (k == CopiedLand)
                {
                    int at = o.from[p] - 1;
                    Square s = o.Squares[at];
                    piece = s.Piece;
                    ox = (s.X - at % o.Across) * Size + LandPiece.Around;
                    oy = (s.Y - at / o.Across) * Size + LandPiece.Around;
                }
                var key = (k << 16 | piece & 0xFFFF, ox, oy, wet);
                if (known.TryGetValue(key, out int had)) return (byte)had;
                if (layers.Count >= None) return (byte)(layers.Count - 1);
                var a = new Layer { Number = k, Piece = piece, X = ox, Y = oy, Wet = wet };
                a.Source = known.TryGetValue((key.Item1, ox, oy, !wet), out int twin) ? layers[twin].Source : layers.Count;
                if (k != 0 && k != CopiedLand) { a.Ground = o.Grounds[k - 1]; a.Sheet = o.SheetOf(a.Ground); a.Points = o.ground.Points(a.Ground); }
                known[key] = layers.Count;
                layers.Add(a);
                return (byte)(layers.Count - 1);
            }

            private void Prepare()
            {
                high = new float[n];
                toNewLand = Filled();
                toNewWater = Filled();
                toWater = Filled();
                // The same order in every part, or the sums would be rounded in another way.
                order = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.OrderBy(System.Linq.Enumerable.Range(0, layers.Count), a => Rank(layers[a])));
                foreach (Layer a in layers) { a.Share = new float[n]; if (a.Wet) a.FromLand = Filled(); }
                int across = o.Across;
                for (int i = 0; i < n; i++)
                {
                    if (of[i] == None) continue;
                    Layer a = layers[of[i]];
                    a.Share[i] = 1;
                    if (a.Number != 0) (a.Wet ? toNewWater : toNewLand)[i] = 0;
                    if (a.Wet) { toWater[i] = 0; continue; }
                    foreach (Layer sea in layers) if (sea.Wet && sea.Source != a.Source) sea.FromLand[i] = 0;
                    int x = x0 + i % w, y = y0 + i / w;
                    if (a.Number == 0) high[i] = o.ground.High[y / Size * across + x / Size];
                    else if (a.Piece >= 0)
                    {
                        LandPiece p = o.Pieces[a.Piece];
                        int px = Clamp((x + a.X - LandPiece.Around) / Size, p.Across), py = Clamp((y + a.Y - LandPiece.Around) / Size, p.Down);
                        high[i] = p.High[py * p.Across + px];
                    }
                    else if (a.Ground.Is == LandGround.Shape.High) high[i] = a.Ground.Height * 16 / 100;
                }
                foreach (Layer a in layers) { a.Share = Blur(Blur(a.Share, w, h, Wide), w, h, Wide); if (a.Wet) WorldCoast.Far(a.FromLand, w, h); }
                high = Blur(Blur(high, w, h, Wide), w, h, Wide);
                WorldCoast.Far(toNewLand, w, h);
                WorldCoast.Far(toNewWater, w, h);
                WorldCoast.Far(toWater, w, h);
            }

            private static (int, int, int, int, bool) Rank(Layer a) { return (a.Number, a.Piece, a.X, a.Y, a.Wet); }
            private float[] Filled() { var a = new float[n]; for (int i = 0; i < n; i++) a[i] = FarOff; return a; }

            private void Point(int x, int y)
            {
                int i = (y - y0) * w + x - x0, p = y * o.Width + x;
                byte k = o.what[p];
                if (k == UserPicture) { From(c, o.picture != null ? o.picture[p] : o.palette[o.Base[p]]); o.Result[p] = o.Match(c, x, y); return; }
                bool wet = o.Wet[p], road = of[i] == None, copied = !road && layers[of[i]].Piece >= 0;
                float own = 0;
                foreach (Layer a in layers) if (a.Number == 0) own += a.Share[i];
                if (k == 0 && own >= Whole && (!wet || toNewLand[i] >= Reach && toNewWater[i] >= Reach)) { o.Result[p] = o.Base[p]; return; }
                float old = Blend(i, p, x, y, wet && !road);
                bool same = only != null && only.Points != null && (!wet || only.FromLand[i] >= WorldCoast.Most);
                if (!wet && !road)
                {
                    same &= !Slope(i, 1 - old);
                    if (!copied) same &= !Beach(i, k);
                }
                // Nothing touches it here: it is the very point of the game's own art.
                if (same && !road && !(o.ground.HasGrid && (x % Size == 0 || y % Size == 0))) { o.Result[p] = only.Points[p]; return; }
                if (road && o.Brush[p] == UserPicture && o.picture != null) From(c, o.picture[p]);
                if (road) Road(p, x, y, k);
                if (o.ground.HasGrid && (x % Size == 0 || y % Size == 0)) for (int j = 0; j < 3; j++) c[j] = c[j] * o.ground.GridKeep[j] + o.ground.GridAdd[j];
                o.Result[p] = o.Match(c, x, y);
            }

            /// <summary>Mixes the colours of all kinds that have a share here. Returns how much of it is the old map.</summary>
            private Layer only;

            private float Blend(int i, int p, int x, int y, bool wet)
            {
                float best = float.MinValue, all = 0, old = 0;
                Span<float> score = stackalloc float[layers.Count];
                for (int a = 0; a < score.Length; a++)
                {
                    Layer s = layers[a];
                    score[a] = float.MinValue;
                    if (s.Wet != wet || s.Share[i] <= 0) continue;
                    float rag = s.Ground == null ? 0.7f : s.Ground.Edge / 50f, v = s.Share[i] / Whole;
                    if (s.Share[i] < Whole)
                    {
                        // A light stone lies on top of what is beside it.
                        int stone = s.Sheet != null ? s.Sheet[p * 3 + 1] : s.Number == 0 ? o.ground.Clean[p * 3 + 1] : 80;
                        if (!wet) v += 1.1f * rag * (stone - 80) / 255f;
                        v += rag * (0.26f * WorldNoise.At(x, y, 26, 51 + s.Number) + 0.1f * WorldNoise.At(x, y, 7, 90 + s.Number));
                    }
                    score[a] = v;
                    best = Math.Max(best, v);
                }
                c[0] = c[1] = c[2] = 0;
                only = null;
                int kinds = 0;
                foreach (int a in order)
                {
                    float much = score[a] - best + 0.18f;
                    if (score[a] == float.MinValue || much <= 0) continue;
                    much *= much;
                    ColourOf(layers[a], i, p, x, y);
                    for (int j = 0; j < 3; j++) c[j] += one[j] * much;
                    all += much;
                    only = kinds++ == 0 ? layers[a] : null;
                    if (layers[a].Number == 0) old += much;
                }
                if (all <= 0) { Old(c, p); return 1; }
                for (int j = 0; j < 3; j++) c[j] /= all;
                return old / all;
            }

            private void ColourOf(Layer a, int i, int p, int x, int y)
            {
                if (a.Piece >= 0)
                {
                    LandPiece s = o.Pieces[a.Piece];
                    int q = (Clamp(y + a.Y, s.Height) * s.Width + Clamp(x + a.X, s.Width)) * 3;
                    for (int j = 0; j < 3; j++) one[j] = s.Rgb[q + j];
                    if (a.Wet) Shallow(one, a.FromLand[i], x, y);
                }
                else if (a.Number == 0)
                {
                    Old(one, p);
                    if (!a.Wet) return;
                    // The old water goes over into the new, or the old coast would stay as a light line in it.
                    if (toNewWater[i] < Reach)
                    {
                        float much = WorldNoise.Soft(0, Reach, toNewWater[i]), r0 = one[0], g0 = one[1], b0 = one[2];
                        Waves(x, y);
                        one[0] += (r0 - one[0]) * much;
                        one[1] += (g0 - one[1]) * much;
                        one[2] += (b0 - one[2]) * much;
                    }
                    Shallow(one, a.FromLand[i], x, y);
                }
                else if (a.Wet)
                {
                    if (a.Sheet == null) Waves(x, y);
                    else for (int j = 0; j < 3; j++) one[j] = a.Sheet[p * 3 + j];
                    a.Ground.Adjust(one);
                    // A narrow river has no wide shallow water.
                    if (a.Ground.Is != LandGround.Shape.River) Shallow(one, a.FromLand[i], x, y);
                }
                else
                {
                    for (int j = 0; j < 3; j++) one[j] = a.Sheet == null ? o.ground.Sea[j] : a.Sheet[p * 3 + j];
                    a.Ground.Adjust(one);
                }
            }

            private void Old(float[] into, int p) { for (int j = 0; j < 3; j++) into[j] = o.ground.Clean[p * 3 + j]; }
            private static void From(float[] c, uint argb) { c[0] = argb >> 16 & 255; c[1] = argb >> 8 & 255; c[2] = argb & 255; }

            private void Waves(int x, int y)
            {
                float wave = 1 + 0.13f * WorldNoise.At(x, y, 90, 31) + 0.08f * WorldNoise.At(x, y, 37, 32) + 0.03f * WorldNoise.At(x, y, 9, 33);
                for (int j = 0; j < 3; j++) one[j] = o.ground.Sea[j] * wave;
            }

            /// <summary>Light water at the foot of a coast.</summary>
            private void Shallow(float[] into, float land, int x, int y)
            {
                if (land >= Reach) return;
                float d = land * (1 + 0.25f * WorldNoise.At(x, y, 40, 35));
                if (o.ground.Coast.Known) { WorldCoast.Add(into, o.ground.Coast.Water, d, 1); return; }
                float a = (0.34f * (float)Math.Exp(-d / 5f) + 0.1f * (float)Math.Exp(-d / 17f)) * (1 - land / Reach);
                for (int j = 0; j < 3; j++) into[j] += (o.ground.Shore[j] - into[j]) * a;
            }

            /// <summary>The foot of high land lies in the light or in the shadow. The light comes from the upper left, as in the game.</summary>
            private bool Slope(int i, float much)
            {
                int xl = i % w == 0 ? i : i - 1, xr = i % w == w - 1 ? i : i + 1, yu = i < w ? i : i - w, yd = i >= w * (h - 1) ? i : i + w;
                float slope = (high[xr] - high[xl] + high[yd] - high[yu]) * (3f / (Whole * 16f)) * much;
                if (Math.Abs(slope) < 0.04f) return false;
                float light = Math.Max(0.6f, Math.Min(1.25f, 1 + slope));
                for (int j = 0; j < 3; j++) c[j] *= light;
                return true;
            }

            /// <summary>Land beside water that was not there before looks as at the coasts of the game.</summary>
            private bool Beach(int i, byte k)
            {
                float far = k == 0 ? toNewWater[i] : toWater[i];
                if (far >= WorldCoast.Most) return false;
                if (o.ground.Coast.Known) WorldCoast.Add(c, o.ground.Coast.Land, far, 1);
                else if (far < 2) for (int j = 0; j < 3; j++) c[j] += (o.ground.Shore[j] * 1.1f - c[j]) * 0.6f;
                else return false;
                return true;
            }

            private void Road(int p, int x, int y, byte k)
            {
                bool edge = x > 0 && o.what[p - 1] != k || x < o.Width - 1 && o.what[p + 1] != k || y > 0 && o.what[p - o.Width] != k
                    || y < o.Height - 1 && o.what[p + o.Width] != k;
                for (int j = 0; j < 3; j++) one[j] = o.ground.Shore[j];
                o.Grounds[k - 1].Adjust(one);
                for (int j = 0; j < 3; j++) c[j] = c[j] * 0.4f + one[j] * (edge ? 0.58f : 0.72f);
            }

            /// <summary>Whole sums, not divided: so they are exact, and a part drawn alone gives the same points as the whole.</summary>
            private static float[] Blur(float[] a, int w, int h, int r)
            {
                var t = new float[a.Length];
                var o = new float[a.Length];
                for (int y = 0; y < h; y++)
                {
                    float s = 0;
                    for (int k = -r; k <= r; k++) s += a[y * w + Clamp(k, w)];
                    for (int x = 0; x < w; x++) { t[y * w + x] = s; s += a[y * w + Math.Min(w - 1, x + r + 1)] - a[y * w + Math.Max(0, x - r)]; }
                }
                for (int x = 0; x < w; x++)
                {
                    float s = 0;
                    for (int k = -r; k <= r; k++) s += t[Clamp(k, h) * w + x];
                    for (int y = 0; y < h; y++) { o[y * w + x] = s; s += t[Math.Min(h - 1, y + r + 1) * w + x] - t[Math.Max(0, y - r) * w + x]; }
                }
                return o;
            }
        }
    }
}
