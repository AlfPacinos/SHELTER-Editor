using System;
using System.Collections.Generic;
using System.Numerics;

namespace OFFalloutEditor
{
    /// <summary>The letters of the weapons, and what is built from boxes and rods beside them: fire and blood. The right hand is at 0,
    /// and the weapon points along +Z. Lengths are parts of the body height.</summary>
    public static class ModelWeapon
    {
        /// <summary>The letters of the game: d knife, e club, f sledgehammer, g spear, h pistol, i submachine gun, j rifle, k big gun, l minigun,
        /// m rocket launcher.</summary>
        public const string Letters = "defghijklm";

        private static readonly Vector4 Fire = new Vector4(1, 0.85f, 0.35f, 1), White = new Vector4(1, 0.98f, 0.8f, 1),
            Orange = new Vector4(0.95f, 0.45f, 0.1f, 1), Embers = new Vector4(0.85f, 0.33f, 0.08f, 1), Coals = new Vector4(0.5f, 0.12f, 0.03f, 1),
            Smoke = new Vector4(0.2f, 0.19f, 0.18f, 1), Blood = new Vector4(0.5f, 0.02f, 0.02f, 1);

        private sealed class Maker
        {
            private readonly List<Vector3> points = new List<Vector3>(), normals = new List<Vector3>();
            private readonly List<Vector4> tints = new List<Vector4>();
            private readonly List<int> triangles = new List<int>();

            public Maker Box(Vector4 colour, float x0, float y0, float z0, float x1, float y1, float z1)
            {
                var from = new Vector3(x0, y0, z0);
                var to = new Vector3(x1, y1, z1);
                for (int axis = 0; axis < 3; axis++)
                    for (int side = 0; side < 2; side++)
                    {
                        float[] n = new float[3];
                        n[axis] = side * 2 - 1;
                        int first = points.Count;
                        for (int k = 0; k < 4; k++)
                        {
                            var p = new float[3];
                            p[axis] = side;
                            p[(axis + 1) % 3] = k & 1;
                            p[(axis + 2) % 3] = k >> 1;
                            points.Add(from + (to - from) * new Vector3(p[0], p[1], p[2]));
                            normals.Add(new Vector3(n[0], n[1], n[2]));
                            tints.Add(colour);
                        }
                        triangles.AddRange(new[] { first, first + 1, first + 2, first + 1, first + 3, first + 2 });
                    }
                return this;
            }

            /// <summary>A rod along the weapon, eight sides round.</summary>
            public Maker Rod(Vector4 colour, float y, float z0, float z1, float thick, float end = -1)
            {
                if (end < 0) end = thick;
                int first = points.Count;
                for (int i = 0; i < 8; i++)
                {
                    var way = new Vector3(MathF.Cos(i * MathF.PI / 4), MathF.Sin(i * MathF.PI / 4), 0);
                    points.Add(way * thick + new Vector3(0, y, z0));
                    points.Add(way * end + new Vector3(0, y, z1));
                    for (int k = 0; k < 2; k++) { normals.Add(way); tints.Add(colour); }
                    int a = first + i * 2, b = first + (i + 1) % 8 * 2;
                    triangles.AddRange(new[] { a, b, a + 1, b, b + 1, a + 1 });
                }
                foreach (int side in new[] { 0, 1 })
                    for (int i = 1; i < 7; i++) triangles.AddRange(new[] { first + side, first + i * 2 + side, first + i * 2 + 2 + side });
                return this;
            }

            public ModelShape Shape(bool glow = false)
            {
                return new ModelShape
                {
                    Points = points.ToArray(), Normals = normals.ToArray(), Tints = tints.ToArray(), Uvs = new Vector2[points.Count],
                        Triangles = triangles.ToArray(),
                    TriangleMaterial = new int[triangles.Count / 3], Materials = new[] { new ModelMaterial { Glow = glow } }
                };
            }
        }

        /// <summary>The models of the weapons. The maker loads them together with the moves.</summary>
        public static ModelArms Arms;

        public static ModelShape Flash(char weapon, int flame = -1)
        {
            if (flame >= 0) return Flame(flame);
            if (weapon == 'm') return Blast();
            float l = weapon == 'h' || weapon == 'i' ? 0.1f : 0.085f, wide = weapon == 'l' ? 0.02f : 0.016f;
            return new Maker().Rod(Orange, 0, 0, l * 0.35f, wide * 0.5f, wide).Rod(Orange, 0, l * 0.35f, l, wide, 0.002f)
                .Rod(White, 0, 0, l * 0.6f, wide * 1.1f, wide * 0.4f).Shape(true);
        }

        /// <summary>The fire that a rocket launcher blows out behind the shooter.</summary>
        private static ModelShape Blast()
        {
            var dice = new Random(11);
            float Any(float most) { return ((float)dice.NextDouble() * 2 - 1) * most; }
            var m = new Maker();
            for (int i = 0; i < 60; i++)
            {
                float far = (float)dice.NextDouble(), wide = 0.03f + far * 0.045f, r = 0.014f - far * 0.006f;
                float x = Any(wide), y = Any(wide), z = 0.02f - far * 0.34f, heat = far + Any(0.25f);
                m.Box(heat < 0.25f ? White : heat < 0.5f ? Fire : heat < 0.8f ? Orange : Embers, x - r, y - r, z - r, x + r, y + r, z + r);
            }
            return m.Shape(true);
        }

        /// <summary>The long flame of a flamer: small bits of fire, wilder and darker the further they fly. Each frame has others.</summary>
        private static ModelShape Flame(int frame)
        {
            var dice = new Random(frame * 37 + 5);
            float Any(float most) { return ((float)dice.NextDouble() * 2 - 1) * most; }
            Maker m = new Maker().Rod(White, 0, 0, 0.24f, 0.01f, 0.028f);
            for (int i = 0; i < 70; i++)
            {
                float far = MathF.Sqrt((float)dice.NextDouble()), wide = 0.015f + far * 0.1f, r = 0.012f + far * 0.02f + Any(0.006f);
                float x = Any(wide), y = Any(wide) - far * far * 0.1f, z = 0.08f + far * 0.95f, heat = far + Any(0.18f);
                m.Box(heat < 0.3f ? White : heat < 0.5f ? Fire : heat < 0.75f ? Embers : heat < 0.95f ? Coals
                    : Smoke, x - r, y - r, z - r, x + r, y + r, z + r);
            }
            return m.Shape(true);
        }

        /// <summary>A pool of blood under a body that lies there. Part goes from 0 to 1.</summary>
        public static ModelShape Pool(Vector3 middle, float part)
        {
            const int round = 14;
            var p = new Vector3[round + 1];
            var triangles = new int[round * 3];
            p[0] = middle;
            for (int i = 0; i < round; i++)
            {
                float a = i * MathF.PI * 2 / round, r = (0.07f + 0.15f * part) * (1 + 0.22f * MathF.Sin(i * 2.4f));
                p[i + 1] = middle + new Vector3(MathF.Cos(a) * r, 0, MathF.Sin(a) * r);
                triangles[i * 3 + 1] = i + 1;
                triangles[i * 3 + 2] = (i + 1) % round + 1;
            }
            var shape = new ModelShape { Points = p, Normals = new Vector3[p.Length], Tints = new Vector4[p.Length], Uvs = new Vector2[p.Length],
                Triangles = triangles, TriangleMaterial = new int[round], Materials = new[] { new ModelMaterial { Glow = true } } };
            for (int i = 0; i < p.Length; i++) shape.Tints[i] = Blood;
            return shape;
        }

        public static ModelShape Placed(ModelShape s, Matrix4x4 at)
        {
            var o = new ModelShape { Points = new Vector3[s.Points.Length], Normals = new Vector3[s.Points.Length], Uvs = s.Uvs, Tints = s.Tints,
                Triangles = s.Triangles, TriangleMaterial = s.TriangleMaterial, Materials = s.Materials };
            for (int i = 0; i < o.Points.Length; i++)
            {
                o.Points[i] = Vector3.Transform(s.Points[i], at);
                o.Normals[i] = Vector3.TransformNormal(s.Normals[i], at);
            }
            return o;
        }
    }
}
