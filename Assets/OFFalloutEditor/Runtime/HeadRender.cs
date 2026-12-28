using System;
using System.Numerics;

namespace OFFalloutEditor
{
    /// <summary>How the pictures of a talking head look.</summary>
    public sealed class HeadLook
    {
        /// <summary>Pixels from the eyes to the chin, and where the middle between the eyes is in the window of the game.</summary>
        public float Size = 70, EyesX = 194, EyesY = 76;
        public float Brightness = 1, Contrast = 1, Colour = 1;
        /// <summary>The lamp: degrees to the left of the window, and up.</summary>
        public float LampAside = 42, LampUp = 38;
        /// <summary>0 is the lamp alone, as hard as in the game; 1 is light from everywhere.</summary>
        public float Soft = 0.12f;
        /// <summary>The whole model turned, in degrees to its own left.</summary>
        public float Turn;
        /// <summary>How deep the small bumps of the skin are, for a model with a normal map.</summary>
        public float Relief = 1;
    }

    /// <summary>
    /// Draws a head as the window of a dialogue shows it: 388 by 200 pixels, seen from the front, one hard lamp with shadows, in the
    /// colours of the game. Colours between two of the game are mixed in a pattern that stands still, so that the face does not
    /// flicker while the mouth moves.
    /// </summary>
    public sealed class HeadRender
    {
        public const int Width = 388, Height = 200;
        private const int Fine = 3, Map = 700;
        /// <summary>Skin hides the inside of the mouth also when it lies this much behind it. The back of the head is further away.</summary>
        private const float Hides = 0.05f;
        private const float Away = 11f, Reach = 3.2f;
        private static readonly int[] Pattern = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
        private readonly int wide, tall, W, H;
        private HeadLook look;
        private Func<Vector3, byte> match;
        private readonly float[] depth, skin, dark = new float[Map * Map];
        private readonly Vector3[] colour;
        /// <summary>1 where the inside of the mouth was drawn.</summary>
        private readonly byte[] mouth;
        private readonly HeadMend mend;
        private Vector3 lamp, lampRight, lampUp;

        public HeadRender(int wide = Width, int tall = Height)
        {
            this.wide = wide;
            this.tall = tall;
            W = wide * Fine;
            H = tall * Fine;
            depth = new float[W * H];
            skin = new float[W * H];
            mouth = new byte[W * H];
            mend = new HeadMend(W, W * H);
            colour = new Vector3[W * H];
        }

        /// <summary>"match" gives the nearest colour of the game for red, green and blue from 0 to 1.</summary>
        public HeadRender(HeadLook look, Func<Vector3, byte> match) : this() { Use(look, match); }

        /// <summary>The same memory for another look: it is large, and the sliders ask for many pictures.</summary>
        public void Use(HeadLook look, Func<Vector3, byte> match)
        {
            this.look = look;
            this.match = match;
            float a = look.LampAside * MathF.PI / 180, u = look.LampUp * MathF.PI / 180;
            lamp = new Vector3(-MathF.Sin(a) * MathF.Cos(u), MathF.Sin(u), MathF.Cos(a) * MathF.Cos(u));
            lampRight = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, lamp));
            lampUp = Vector3.Cross(lamp, lampRight);
        }

        /// <summary>One picture; 0 is see-through.</summary>
        public byte[] Draw(HeadMesh m, Vector3[] points, Vector3[] normals)
        {
            Paint(m, points, normals);
            var o = new byte[wide * tall];
            for (int y = 0; y < tall; y++)
                for (int x = 0; x < wide; x++)
                {
                    if (!At(x, y, out Vector3 c)) continue;
                    float shift = (Pattern[(y & 3) * 4 + (x & 3)] - 7.5f) / 16f * 0.06f;
                    o[y * wide + x] = match(Vector3.Clamp(c + new Vector3(shift), Vector3.Zero, Vector3.One));
                }
            return o;
        }

        /// <summary>The same in all colours, for working on the model: 0xAARRGGBB, row by row from the top.</summary>
        public uint[] View(HeadMesh m, Vector3[] points, Vector3[] normals)
        {
            Paint(m, points, normals);
            var o = new uint[wide * tall];
            for (int y = 0; y < tall; y++)
                for (int x = 0; x < wide; x++)
                    if (At(x, y, out Vector3 c)) o[y * wide + x] = 0xFF000000 | (uint)(c.X * 255) << 16 | (uint)(c.Y * 255) << 8 | (uint)(c.Z * 255);
            return o;
        }

        /// <summary>The colour of one pixel. One on the edge is mixed with near black, as in the pictures of the game.</summary>
        private bool At(int x, int y, out Vector3 c)
        {
            int n = 0;
            Vector3 sum = Vector3.Zero;
            for (int j = 0; j < Fine; j++)
                for (int i = 0; i < Fine; i++)
                {
                    int spot = (y * Fine + j) * W + x * Fine + i;
                    if (depth[spot] <= 0) continue;
                    n++;
                    sum += colour[spot];
                }
            c = n * 2 < Fine * Fine ? Vector3.Zero : Graded(sum / (Fine * Fine));
            return n * 2 >= Fine * Fine;
        }

        /// <summary>Where a place of the model is in the picture, in pixels, and how near it is.</summary>
        public static Vector3 Spot(HeadLook look, Vector3 p)
        {
            p = Vector3.TransformNormal(p, Matrix4x4.CreateRotationY(look.Turn * MathF.PI / 180));
            float near = Away / Math.Max(0.5f, Away - p.Z);
            return new Vector3(look.EyesX + p.X * look.Size * near, look.EyesY - p.Y * look.Size * near, near);
        }

        /// <summary>The front place of the model under a pixel.</summary>
        public static bool Pick(HeadMesh m, HeadLook look, float x, float y, out Vector3 place)
        {
            var at = new Vector3[m.Points.Length];
            for (int i = 0; i < at.Length; i++) at[i] = Spot(look, m.Points[i]);
            place = default;
            float best = 0;
            for (int i = 0; i < m.Triangles.Length; i += 3)
            {
                Vector3 a = at[m.Triangles[i]], b = at[m.Triangles[i + 1]], c = at[m.Triangles[i + 2]];
                float area = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
                if (Math.Abs(area) < 1e-7f) continue;
                float u = ((b.X - x) * (c.Y - y) - (b.Y - y) * (c.X - x)) / area, v = ((c.X - x) * (a.Y - y) - (c.Y - y) * (a.X - x)) / area, w = 1 - u - v;
                if (u < 0 || v < 0 || w < 0) continue;
                float z = a.Z * u + b.Z * v + c.Z * w;
                if (z <= best) continue;
                best = z;
                place = m.Points[m.Triangles[i]] * u + m.Points[m.Triangles[i + 1]] * v + m.Points[m.Triangles[i + 2]] * w;
            }
            return best > 0;
        }

        private void Paint(HeadMesh m, Vector3[] points, Vector3[] normals)
        {
            Array.Clear(depth, 0, depth.Length);
            Array.Clear(skin, 0, skin.Length);
            Array.Clear(mouth, 0, mouth.Length);
            for (int i = 0; i < dark.Length; i++) dark[i] = -1e9f;
            Matrix4x4 turn = Matrix4x4.CreateRotationY(look.Turn * MathF.PI / 180);
            var p = new Vector3[points.Length];
            var n = new Vector3[points.Length];
            var at = new Vector3[points.Length];
            var under = new Vector3[points.Length];
            for (int i = 0; i < p.Length; i++)
            {
                p[i] = Vector3.TransformNormal(points[i], turn);
                n[i] = Vector3.TransformNormal(normals[i], turn);
                float near = Away / Math.Max(0.5f, Away - p[i].Z);
                at[i] = new Vector3((look.EyesX + p[i].X * look.Size * near) * Fine, (look.EyesY - p[i].Y * look.Size * near) * Fine, near);
                under[i] = new Vector3((Vector3.Dot(p[i], lampRight) / Reach + 1) * Map / 2, (Vector3.Dot(p[i], lampUp) / Reach + 1) * Map / 2,
                    Vector3.Dot(p[i], lamp));
            }
            bool Inside(int i) { return i / 3 < m.Inside.Length && m.Inside[i / 3]; }
            for (int i = 0; i < m.Triangles.Length; i += 3)
                if (!Inside(i)) Shade(m, m.Materials[m.TriangleMaterial[i / 3]], m.Triangles[i], m.Triangles[i + 1], m.Triangles[i + 2], under);
            // The face first: the inside of the mouth is only drawn where no skin is.
            foreach (bool inside in new[] { false, true })
                for (int i = 0; i < m.Triangles.Length; i += 3)
                    if (Inside(i) == inside) Fill(m, m.Materials[m.TriangleMaterial[i / 3]], m.Triangles[i], m.Triangles[i + 1], m.Triangles[i + 2],
                        at, n, under, p, inside);
            mend.Run(mouth, colour, depth);
        }

        private static bool Box(Vector3 a, Vector3 b, Vector3 c, int w, int h, out int x0, out int y0, out int x1, out int y1, out float area)
        {
            area = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
            x0 = (int)Math.Max(0, Math.Min(a.X, Math.Min(b.X, c.X)));
            y0 = (int)Math.Max(0, Math.Min(a.Y, Math.Min(b.Y, c.Y)));
            x1 = (int)Math.Min(w - 1, Math.Max(a.X, Math.Max(b.X, c.X)));
            y1 = (int)Math.Min(h - 1, Math.Max(a.Y, Math.Max(b.Y, c.Y)));
            return Math.Abs(area) > 1e-7f && x1 >= x0 && y1 >= y0;
        }

        private static Vector4 Tint(HeadMesh m, ModelMaterial k, int a, int b, int c, float u, float v, float w)
        {
            Vector4 t = k.Colour * (m.Tints[a] * u + m.Tints[b] * v + m.Tints[c] * w);
            return k.Picture == null ? t : t * k.Picture.At(m.Uvs[a] * u + m.Uvs[b] * v + m.Uvs[c] * w);
        }

        /// <summary>What the lamp sees first. Clear glass and the gaps between hairs throw no shadow.</summary>
        private void Shade(HeadMesh m, ModelMaterial k, int ia, int ib, int ic, Vector3[] under)
        {
            Vector3 a = under[ia], b = under[ib], c = under[ic];
            if (!Box(a, b, c, Map, Map, out int x0, out int y0, out int x1, out int y1, out float area)) return;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    float u = ((b.X - px) * (c.Y - py) - (b.Y - py) * (c.X - px)) / area;
                    float v = ((c.X - px) * (a.Y - py) - (c.Y - py) * (a.X - px)) / area, w = 1 - u - v;
                    if (u < 0 || v < 0 || w < 0) continue;
                    float z = a.Z * u + b.Z * v + c.Z * w;
                    if (z <= dark[y * Map + x] || k.CutOff > 0 && Tint(m, k, ia, ib, ic, u, v, w).W < k.CutOff) continue;
                    dark[y * Map + x] = z;
                }
        }

        /// <summary>1 in the light of the lamp, 0 in the shadow, with a soft edge.</summary>
        private float Lit(Vector3 s, float slope)
        {
            float bias = 0.012f + 0.03f * slope;
            int lit = 0, x = (int)(s.X - 0.5f), y = (int)(s.Y - 0.5f);
            if (x < 1 || y < 1 || x > Map - 4 || y > Map - 4) return 1;
            for (int j = -1; j <= 2; j++) for (int i = -1; i <= 2; i++) if (dark[(y + j) * Map + x + i] <= s.Z + bias) lit++;
            return lit / 16f;
        }

        private void Fill(HeadMesh m, ModelMaterial k, int ia, int ib, int ic, Vector3[] at, Vector3[] n, Vector3[] under,
            Vector3[] p, bool inside)
        {
            Vector3 a = at[ia], b = at[ib], c = at[ic];
            if (!Box(a, b, c, W, H, out int x0, out int y0, out int x1, out int y1, out float area)) return;
            bool bumps = Ways(m, k, ia, ib, ic, p, out Vector3 across, out Vector3 up);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    float u = ((b.X - px) * (c.Y - py) - (b.Y - py) * (c.X - px)) / area;
                    float v = ((c.X - px) * (a.Y - py) - (c.Y - py) * (a.X - px)) / area, w = 1 - u - v;
                    if (u < 0 || v < 0 || w < 0) continue;
                    float z = a.Z * u + b.Z * v + c.Z * w;
                    int spot = y * W + x;
                    if (z <= depth[spot] || inside && skin[spot] > z - Hides) continue;
                    Vector4 t = Tint(m, k, ia, ib, ic, u, v, w);
                    if (t.W < k.CutOff) continue;
                    depth[spot] = z;
                    Vector3 way = Vector3.Normalize(n[ia] * u + n[ib] * v + n[ic] * w);
                    if (!inside) skin[spot] = z;
                    mouth[spot] = (byte)(inside ? 1 : 0);
                    if (bumps)
                    {
                        Vector4 s = k.Relief.At(m.Uvs[ia] * u + m.Uvs[ib] * v + m.Uvs[ic] * w) * 2 - Vector4.One;
                        way = Vector3.Normalize(way * Math.Max(0.2f, s.Z) + (across * s.X + up * s.Y) * look.Relief);
                    }
                    colour[spot] = k.Glow ? new Vector3(t.X, t.Y, t.Z)
                        : Light(new Vector3(t.X, t.Y, t.Z), way, under[ia] * u + under[ib] * v + under[ic] * w);
                }
        }

        /// <summary>Where right and up of the picture point to on this triangle.</summary>
        private bool Ways(HeadMesh m, ModelMaterial k, int a, int b, int c, Vector3[] p, out Vector3 across, out Vector3 up)
        {
            across = up = Vector3.Zero;
            if (k.Relief == null || look.Relief <= 0) return false;
            Vector3 e = p[b] - p[a], f = p[c] - p[a];
            Vector2 s = m.Uvs[b] - m.Uvs[a], t = m.Uvs[c] - m.Uvs[a];
            float area = s.X * t.Y - t.X * s.Y;
            across = (e * t.Y - f * s.Y) * MathF.Sign(area);
            up = (e * t.X - f * s.X) * MathF.Sign(area);
            if (across.LengthSquared() < 1e-20f || up.LengthSquared() < 1e-20f) return false;
            across = Vector3.Normalize(across);
            up = Vector3.Normalize(up);
            return true;
        }

        private Vector3 Light(Vector3 c, Vector3 n, Vector3 s)
        {
            float d = Vector3.Dot(n, lamp), key = d <= 0 ? 0 : d * Lit(s, 1 - d);
            float round = 0.5f + 0.5f * n.Y, side = Math.Max(0, n.X * 0.8f + n.Z * 0.35f);
            float shine = MathF.Pow(Math.Max(0, Vector3.Dot(n, Vector3.Normalize(lamp + Vector3.UnitZ))), 28) * key;
            Vector3 light = new Vector3(1.18f, 1.10f, 0.96f) * key * (1 - look.Soft * 0.5f)
                + new Vector3(0.05f, 0.06f, 0.08f) * (0.5f + round) + new Vector3(0.05f, 0.06f, 0.09f) * side + new Vector3(look.Soft * 0.8f);
            return c * light + new Vector3(0.13f, 0.12f, 0.10f) * shine;
        }

        private Vector3 Graded(Vector3 c)
        {
            c *= look.Brightness;
            float grey = c.X * 0.3f + c.Y * 0.59f + c.Z * 0.11f;
            c = new Vector3(grey) + (c - new Vector3(grey)) * look.Colour;
            c = new Vector3(0.3f) + (c - new Vector3(0.3f)) * look.Contrast;
            return Vector3.Clamp(c, Vector3.Zero, Vector3.One);
        }
    }
}
