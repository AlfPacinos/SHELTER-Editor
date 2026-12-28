using System;
using System.Collections.Generic;
using System.Numerics;

namespace OFFalloutEditor
{
    /// <summary>Balls for the eyes, with their own drawn picture.</summary>
    public static class HeadEye
    {
        private const int Size = 128, Rings = 14, Around = 28;

        /// <summary>The front of an eye: the middle of the picture is the pupil.</summary>
        public static ModelPicture Picture(Vector3 iris)
        {
            var p = new ModelPicture { Width = Size, Height = Size, Pixels = new Vector4[Size * Size] };
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float dx = (x + 0.5f) / Size * 2 - 1, dy = (y + 0.5f) / Size * 2 - 1, r = MathF.Sqrt(dx * dx + dy * dy), a = MathF.Atan2(dy, dx);
                    var white = new Vector3(0.80f, 0.77f, 0.72f) - new Vector3(0.1f, 0.25f, 0.25f) * Math.Max(0, r - 0.55f);
                    float rays = 0.85f + 0.15f * MathF.Sin(a * 23) * MathF.Sin(a * 9 + 1);
                    Vector3 c = r < 0.17f ? new Vector3(0.02f) : r < 0.42f ? iris * rays * (r > 0.36f ? 0.45f : 1.15f - r) : white;
                    p.Pixels[y * Size + x] = new Vector4(c, 1);
                }
            return p;
        }

        /// <summary>Puts a ball into the head. It looks along +Z.</summary>
        public static void Add(List<Vector3> points, List<Vector3> normals, List<Vector2> uvs, List<int> triangles, Vector3 middle, float radius)
        {
            int first = points.Count;
            for (int i = 0; i <= Rings; i++)
                for (int j = 0; j < Around; j++)
                {
                    float down = i / (float)Rings * MathF.PI * 0.62f, a = j / (float)Around * MathF.PI * 2;
                    var n = new Vector3(MathF.Sin(down) * MathF.Cos(a), MathF.Sin(down) * MathF.Sin(a), MathF.Cos(down));
                    points.Add(middle + n * radius);
                    normals.Add(n);
                    float r = down / (MathF.PI * 0.62f) * 1.25f;
                    uvs.Add(new Vector2(0.5f + Math.Min(0.49f, r / 2) * MathF.Cos(a), 0.5f - Math.Min(0.49f, r / 2) * MathF.Sin(a)));
                    if (i == Rings) continue;
                    int k = first + i * Around + j, e = first + i * Around + (j + 1) % Around;
                    triangles.AddRange(new[] { k, k + Around, e, e, k + Around, e + Around });
                }
        }
    }
}
