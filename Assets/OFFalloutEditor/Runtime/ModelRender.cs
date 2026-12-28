using System;
using System.Collections.Generic;
using System.Numerics;

namespace OFFalloutEditor
{
    /// <summary>How the pictures of a model look.</summary>
    public sealed class ModelLook
    {
        /// <summary>Pixels from the feet to the top of the head, standing. Men of the game are about 61 without the shadow.</summary>
        public float Height = 61;
        public float Brightness = 1, Contrast = 1, Colour = 1;
        public bool Shadow = true;
        /// <summary>The camera of the game looks down by this angle, and the sun stands behind it, this high.</summary>
        public float Down = 22.5f, Sun = 62f;
    }

    /// <summary>Triangles with colours, for the body and for what it holds.</summary>
    public sealed class ModelShape
    {
        public Vector3[] Points, Normals;
        public Vector2[] Uvs;
        public Vector4[] Tints;
        public int[] Triangles, TriangleMaterial;
        public IList<ModelMaterial> Materials;
    }

    /// <summary>
    /// Draws a body as the game draws its critters: seen from above without perspective, small, in the game's colours, with hard
    /// edges. Everything is worked out here, without the graphics card, so the same model always gives the same pictures.
    /// </summary>
    public sealed class ModelRender
    {
        public const int Width = 340, Height = 270, FootX = 170, FootY = 180;
        private readonly int width = Width, height = Height, footX = FootX, footY = FootY, fine = 4;
        private const float Far = -1e9f;
        private readonly float[] depth;
        private readonly Vector3[] colour;
        private readonly bool[] shade;
        private readonly ModelLook look;
        private readonly Func<Vector3, byte> match;
        private readonly byte shadowColour;
        private readonly float down, up;
        private readonly Vector3 sun;
        private int left, right, top, bottom;

        /// <summary>For a plain view of the body in another size, in its own colours.</summary>
        public ModelRender(ModelLook look, int width, int height, int footX, int footY) : this(look, c => 1)
        {
            this.width = width;
            this.height = height;
            this.footX = footX;
            this.footY = footY;
            fine = 1;
            depth = new float[width * height];
            colour = new Vector3[width * height];
            shade = new bool[width * height];
        }

        /// <summary>"match" gives the nearest colour of the game for red, green and blue from 0 to 1.</summary>
        public ModelRender(ModelLook look, Func<Vector3, byte> match)
        {
            this.look = look;
            this.match = match;
            depth = new float[Width * fine * Height * fine];
            colour = new Vector3[depth.Length];
            shade = new bool[depth.Length];
            float a = look.Down * MathF.PI / 180, s = look.Sun * MathF.PI / 180;
            down = MathF.Sin(a);
            up = MathF.Cos(a);
            sun = new Vector3(0, -MathF.Cos(s), MathF.Sin(s));
            shadowColour = match(new Vector3(0.03f, 0.03f, 0.03f));
        }

        /// <summary>One picture of Width by Height pixels; 0 is see-through. Direction 0 to 5 is up-right and on clockwise.</summary>
        public byte[] Draw(int direction, params ModelShape[] shapes)
        {
            Paint(60 - direction * 60, shapes);
            return Small();
        }

        /// <summary>The body in its own colours, one number of red,
        /// green and blue for each pixel; 0 where there is nothing. At 0 degrees it looks to the right, at -90 at you.</summary>
        public uint[] View(float degrees, params ModelShape[] shapes)
        {
            Paint(degrees, shapes);
            var o = new uint[width * height];
            for (int i = 0; i < o.Length; i++)
            {
                if (depth[i] <= Far) continue;
                Vector3 c = Graded(colour[i]) * 255;
                o[i] = 0xFF000000u | (uint)c.X << 16 | (uint)c.Y << 8 | (uint)c.Z;
            }
            return o;
        }

        private void Paint(float degrees, ModelShape[] shapes)
        {
            Array.Clear(shade, 0, shade.Length);
            for (int i = 0; i < depth.Length; i++) depth[i] = Far;
            left = width * fine;
            top = height * fine;
            right = bottom = 0;
            float turn = degrees * MathF.PI / 180, c = MathF.Cos(turn), s = MathF.Sin(turn), size = look.Height / up;
            foreach (ModelShape shape in shapes) if (shape != null) One(shape, c, s, size);
        }

        private Vector3 Screen(Vector3 v, float size)
        {
            return new Vector3((footX + 0.5f + v.X * size) * fine, (footY + 0.5f - (v.Z * up + v.Y * down) * size) * fine, v.Z * down - v.Y * up);
        }

        private void One(ModelShape m, float c, float s, float size)
        {
            // Right on the screen, away from the eye, up.
            Vector3 Turn(Vector3 v) { return new Vector3(v.Z * c - v.X * s, v.Z * s + v.X * c, v.Y); }
            var at = new Vector3[m.Points.Length];
            var ground = new Vector3[m.Points.Length];
            var light = new float[m.Points.Length];
            for (int i = 0; i < at.Length; i++)
            {
                Vector3 p = Turn(m.Points[i]), n = Turn(m.Normals[i]);
                at[i] = Screen(p, size);
                float high = Math.Max(0, p.Z);
                ground[i] = Screen(new Vector3(p.X + high * 0.12f, p.Y + high * 0.16f, 0), size);
                float length = n.Length();
                light[i] = length < 1e-6f ? 0.5f : Vector3.Dot(n, sun) / length;
            }
            for (int i = 0; i < m.Triangles.Length; i += 3)
            {
                int a = m.Triangles[i], b = m.Triangles[i + 1], d = m.Triangles[i + 2];
                ModelMaterial k = m.Materials[m.TriangleMaterial[i / 3]];
                Fill(m, k, a, b, d, at, light);
                if (look.Shadow && !k.Glow) Shadow(ground[a], ground[b], ground[d]);
            }
        }

        private bool Box(Vector3 a, Vector3 b, Vector3 c, out int x0, out int y0, out int x1, out int y1, out float area)
        {
            area = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
            x0 = Math.Max(0, (int)Math.Min(a.X, Math.Min(b.X, c.X)));
            y0 = Math.Max(0, (int)Math.Min(a.Y, Math.Min(b.Y, c.Y)));
            x1 = Math.Min(width * fine - 1, (int)Math.Max(a.X, Math.Max(b.X, c.X)));
            y1 = Math.Min(height * fine - 1, (int)Math.Max(a.Y, Math.Max(b.Y, c.Y)));
            if (Math.Abs(area) < 1e-7f || x1 < x0 || y1 < y0) return false;
            left = Math.Min(left, x0);
            right = Math.Max(right, x1);
            top = Math.Min(top, y0);
            bottom = Math.Max(bottom, y1);
            return true;
        }

        private void Fill(ModelShape m, ModelMaterial k, int ia, int ib, int ic, Vector3[] at, float[] light)
        {
            Vector3 a = at[ia], b = at[ib], c = at[ic];
            if (!Box(a, b, c, out int x0, out int y0, out int x1, out int y1, out float area)) return;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    float u = ((b.X - px) * (c.Y - py) - (b.Y - py) * (c.X - px)) / area;
                    float v = ((c.X - px) * (a.Y - py) - (c.Y - py) * (a.X - px)) / area, w = 1 - u - v;
                    if (u < 0 || v < 0 || w < 0) continue;
                    float z = a.Z * u + b.Z * v + c.Z * w;
                    int spot = y * width * fine + x;
                    if (z <= depth[spot]) continue;
                    Vector4 colourHere = k.Colour * (m.Tints[ia] * u + m.Tints[ib] * v + m.Tints[ic] * w);
                    if (k.Picture != null) colourHere *= k.Picture.At(m.Uvs[ia] * u + m.Uvs[ib] * v + m.Uvs[ic] * w);
                    if (colourHere.W < k.CutOff) continue;
                    depth[spot] = z;
                    float lit = Math.Max(0, light[ia] * u + light[ib] * v + light[ic] * w);
                    colour[spot] = new Vector3(colourHere.X, colourHere.Y, colourHere.Z) * (k.Glow ? 1 : 0.16f + 1.05f * MathF.Pow(lit, 1.15f));
                }
        }

        private void Shadow(Vector3 a, Vector3 b, Vector3 c)
        {
            if (!Box(a, b, c, out int x0, out int y0, out int x1, out int y1, out float area)) return;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    float u = ((b.X - px) * (c.Y - py) - (b.Y - py) * (c.X - px)) / area;
                    float v = ((c.X - px) * (a.Y - py) - (c.Y - py) * (a.X - px)) / area;
                    if (u >= 0 && v >= 0 && u + v <= 1) shade[y * width * fine + x] = true;
                }
        }

        /// <summary>fine squares become one pixel: the body where it covers half of it, the shadow where that covers more.</summary>
        private byte[] Small()
        {
            var o = new byte[Width * Height];
            int all = fine * fine;
            for (int y = top / fine; y <= Math.Min(Height - 1, bottom / fine); y++)
                for (int x = left / fine; x <= Math.Min(Width - 1, right / fine); x++)
                {
                    int body = 0, dark = 0;
                    Vector3 sum = Vector3.Zero;
                    for (int j = 0; j < fine; j++)
                        for (int i = 0; i < fine; i++)
                        {
                            int spot = (y * fine + j) * width * fine + x * fine + i;
                            if (depth[spot] > Far) { body++; sum += colour[spot]; }
                            else if (shade[spot]) dark++;
                        }
                    if (body * 2 >= all) o[y * Width + x] = match(Graded(sum / body));
                    else if ((body + dark) * 2 >= all && (dark * 10 >= all * 9 || (x + y) % 2 == 0)) o[y * Width + x] = shadowColour;
                }
            return o;
        }

        private Vector3 Graded(Vector3 c)
        {
            c *= look.Brightness;
            float grey = c.X * 0.3f + c.Y * 0.59f + c.Z * 0.11f;
            c = new Vector3(grey) + (c - new Vector3(grey)) * look.Colour;
            c = new Vector3(0.3f) + (c - new Vector3(0.3f)) * look.Contrast;
            return Vector3.Min(Vector3.One, Vector3.Max(Vector3.Zero, c));
        }
    }
}
