using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace OFFalloutEditor
{
    /// <summary>Models of whole people often stand with their arms stretched out. In the window of a dialogue that looks odd, so the arms
    /// hang down here.</summary>
    public static class HeadArms
    {
        private const float Begin = 0.95f, End = 1.7f, Angle = 1.25f;

        /// <summary>The points are in the units of a head. True when there were arms to lower.</summary>
        public static bool Lower(Vector3[] points, Vector3[] normals, int[] triangles)
        {
            bool Arm(Vector3 p) { return p.Y < -0.7f && p.Y > -3f; }
            var far = new HashSet<int>(triangles.Where(i => Math.Abs(points[i].X) > 2.4f && Math.Abs(points[i].X) < 6 && Arm(points[i])));
            if (far.Count(i => points[i].X > 0) < 12 || far.Count(i => points[i].X < 0) < 12) return false;
            for (int side = -1; side < 2; side += 2)
            {
                float[] tall = far.Where(i => points[i].X * side > 0).Select(i => points[i].Y).OrderBy(y => y).ToArray();
                // Arms that already hang a little are as low as they are; only what is level is turned.
                float level = tall[tall.Length / 2], thick = Math.Min(0.9f, (tall[tall.Length * 9 / 10] - tall[tall.Length / 10]) / 2 + 0.55f);
                for (int i = 0; i < points.Length; i++)
                {
                    float x = points[i].X * side;
                    if (x < Begin || Math.Abs(points[i].Y - level) > thick) continue;
                    float t = Math.Min(1, (x - Begin) / (End - Begin));
                    Matrix4x4 turn = Matrix4x4.CreateRotationZ(-side * Angle * t * t * (3 - 2 * t));
                    var from = new Vector3(side * (Begin + 0.25f), level - 0.35f, points[i].Z);
                    points[i] = from + Vector3.TransformNormal(points[i] - from, turn);
                    normals[i] = Vector3.TransformNormal(normals[i], turn);
                }
            }
            return true;
        }
    }
}
