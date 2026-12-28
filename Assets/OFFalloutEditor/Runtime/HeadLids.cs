using System;
using System.Collections.Generic;
using System.Numerics;

namespace OFFalloutEditor
{
    /// <summary>Closes the eyes of a head. Lids over a ball come down over it; a painted eye is pressed together to a line, while the
    /// skin above it stretches down.</summary>
    public sealed class HeadLids
    {
        /// <summary>How much of the open eye the lower lid covers when the eye is closed, and how far above the eye the skin moves.</summary>
        private const float Meet = 0.22f, Above = 0.13f, Below = 0.07f;
        private readonly HeadMesh m;
        private readonly Vector3[] dots;

        public HeadLids(HeadMesh m, Vector3[] dots)
        {
            this.m = m;
            this.dots = dots;
        }

        public void Make()
        {
            Eye(0, "Left");
            Eye(HeadDots.Sides, "Right");
        }

        private void Eye(int from, string name)
        {
            Vector3 a = dots[from + HeadDots.EyeOut], b = dots[from + HeadDots.EyeIn], t = dots[from + HeadDots.EyeTop], l = dots[from + HeadDots.EyeLow];
            if (a.X < b.X) (a, b) = (b, a);
            var top = new HeadLine(a, t, b);
            var low = new HeadLine(a, l, b);
            var points = new List<int>();
            var moves = new List<Vector3>();
            for (int i = 0; i < m.Points.Length; i++)
            {
                Vector3 p = m.Points[i];
                float along = Math.Abs(top.Along(p.X));
                if (m.Part[i] != HeadMesh.Skin || along > 1.25f || p.Z < Math.Min(a.Z, b.Z) - 0.12f || p.Z > Math.Max(t.Z, l.Z) + 0.15f) continue;
                float up = top.At(p.X).Y, down = low.At(p.X).Y, open = Math.Max(0, up - down), line = down + open * Meet, move;
                if (p.Y >= up) move = (line - up) * Soft((p.Y - up) / Above);
                else if (p.Y <= down) move = (line - down) * Soft((down - p.Y) / Below);
                // Pressed together, but not to nothing: the order of the points stays.
                else move = line + (p.Y - down - open * Meet) * 0.04f - p.Y;
                move *= Soft((along - 0.95f) / 0.3f);
                if (Math.Abs(move) < 0.001f) continue;
                points.Add(i);
                // The closed lid bulges over the ball.
                moves.Add(new Vector3(0, move, -move * 0.12f));
            }
            m.Shapes["eyeBlink" + name] = new HeadShape { Points = points.ToArray(), Moves = moves.ToArray() };
        }

        /// <summary>1 at 0 and before, 0 at 1 and after.</summary>
        private static float Soft(float t)
        {
            t = Math.Clamp(1 - t, 0, 1);
            return t * t * (3 - 2 * t);
        }
    }
}
