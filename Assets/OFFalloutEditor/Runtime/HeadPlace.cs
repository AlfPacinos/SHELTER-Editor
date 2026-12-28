using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;

namespace OFFalloutEditor
{
    /// <summary>Where the head is in a model: the point between its eyes, its size, and which way it looks.</summary>
    public struct HeadPlace
    {
        public Vector3 Eyes;
        /// <summary>From between the eyes down to the chin.</summary>
        public float Size;
        public Quaternion Turn;

        public Vector3 In(Vector3 p) { return Vector3.Transform(p - Eyes, Turn) / Size; }
        public Vector3 Way(Vector3 v) { return Vector3.Transform(v, Turn); }
        /// <summary>From the units of a head back to those of the model.</summary>
        public Vector3 Out(Vector3 p) { return Eyes + Vector3.Transform(p * Size, Quaternion.Conjugate(Turn)); }

        /// <summary>The place that dots set by hand ask for: the middle of the eyes, the chin below it, the eyes level. The dots are in
        /// units of this place, and NaN where nobody set one; what is not known stays.</summary>
        public HeadPlace By(Vector3[] dots, HeadTemplate face)
        {
            bool Has(int d) { return !float.IsNaN(dots[d].X); }
            int[] eyes = { HeadDots.EyeIn, HeadDots.EyeOut, HeadDots.Twin(HeadDots.EyeIn), HeadDots.Twin(HeadDots.EyeOut) };
            if (!eyes.All(Has)) return this;
            Vector3 left = (dots[eyes[0]] + dots[eyes[1]]) / 2, right = (dots[eyes[2]] + dots[eyes[3]]) / 2, middle = (left + right) / 2, across = left - right;
            Vector3 mine = (face.Mesh.Points[face.Dots[eyes[0]]] + face.Mesh.Points[face.Dots[eyes[1]]]) / 2;
            float size = across.Length() / (2 * mine.X);
            int low = Has(HeadDots.Chin) ? HeadDots.Chin : HeadDots.Mouth;
            Quaternion turn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -MathF.Atan2(across.Y, across.X))
                * Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(across.Z, across.X));
            if (Has(low))
            {
                Vector3 down = Vector3.Transform(dots[low] - middle, turn), his = face.Mesh.Points[face.Dots[low]] - new Vector3(0, mine.Y, mine.Z);
                size = down.Length() / his.Length();
                float nod = MathF.Atan2(down.Z, -down.Y) - MathF.Atan2(his.Z, -his.Y);
                turn = Quaternion.CreateFromAxisAngle(Vector3.UnitX, Math.Clamp(nod, -0.6f, 0.6f)) * turn;
            }
            Quaternion all = Quaternion.Normalize(turn * Turn);
            Vector3 eye = Out(middle) - Vector3.Transform(new Vector3(0, mine.Y, mine.Z) * size * Size, Quaternion.Conjugate(all));
            return new HeadPlace { Eyes = eye, Size = Size * size, Turn = all };
        }
    }

    /// <summary>Finds the face in a model, by trying the free face at many sizes and turns and keeping the one that lies best.</summary>
    public sealed class HeadGuess
    {
        private sealed class Try { public HeadPlace At; public HeadSurface Surface; public float Size, Off; }

        private const int Samples = 420;
        private readonly Vector3[] points;
        private readonly int[] triangles, sample;
        private readonly Vector3[] face, faceNormals;
        private readonly HeadSurface whole;
        private readonly Vector3[] spots;
        private readonly float eyeAside;
        private Vector3 low, high;
        /// <summary>How far the face lies from the model on average, in sizes of a face: under 0.05 is a good fit.</summary>
        public float Off { get; private set; } = 1;

        public HeadGuess(HeadTemplate template, Vector3[] points, int[] triangles)
        {
            this.points = points;
            this.triangles = triangles;
            HeadMesh m = template.Mesh;
            int[] of = Enumerable.Range(0, m.Points.Length).Where(template.IsFace).ToArray();
            sample = Enumerable.Range(0, Samples).Select(i => of[(int)((long)i * of.Length / Samples)]).ToArray();
            face = sample.Select(i => m.Points[i]).ToArray();
            faceNormals = sample.Select(i => m.Normals[i]).ToArray();
            eyeAside = m.LeftEye.X;
            low = new Vector3(float.MaxValue);
            high = -low;
            foreach (int i in triangles)
            {
                low = Vector3.Min(low, points[i]);
                high = Vector3.Max(high, points[i]);
            }
            whole = new HeadSurface(m.Points, Enumerable.Range(0, m.Triangles.Length)
                .Where(i => m.TriangleMaterial[i / 3] == HeadTemplate.SkinMaterial).Select(i => m.Triangles[i]).ToList(), 0.1f);
            spots = Spread(6000);
        }

        /// <summary>Of a body with a skeleton: where its head begins, and how many quarter turns bring its front to +Z.</summary>
        public Vector3? Joint;
        public int Front = -1;
        /// <summary>The middles of the eyes, when the skeleton has bones for them: the best hint of all.</summary>
        public Vector3? LeftEye, RightEye;

        /// <summary>Takes the bones of the eyes, unless they cannot be right: some models have parts named "eye" that stand at their feet.</summary>
        public void HintEyes(Vector3 left, Vector3 right)
        {
            float tall = high.Y - low.Y, apart = (left - right).Length();
            Vector3 middle = (left + right) / 2;
            if (apart < tall * 0.01f || apart > tall * 0.6f || middle.Y < low.Y + tall * 0.4f || middle.Y > high.Y) return;
            // With a skeleton the eyes stand over the joint of the head, or they are the eyes of a toy on the belt.
            if (Joint.HasValue && (middle.Y < Joint.Value.Y || apart > high.Y - Joint.Value.Y)) return;
            LeftEye = left;
            RightEye = right;
        }

        private Vector3 Between { get { return (LeftEye.Value + RightEye.Value) / 2; } }

        public HeadPlace Find()
        {
            var all = new System.Collections.Concurrent.ConcurrentBag<Try>();
            float tall = Math.Max(1e-6f, high.Y - low.Y);
            var sizes = new[] { 7.4f, 6f, 4.6f, 3.4f, 2.5f, 1.9f, 1.5f, 1.2f, 0.95f };
            if (LeftEye.HasValue)
            {
                float wide = (LeftEye.Value - RightEye.Value).Length() / (2 * eyeAside);
                sizes = new[] { 0.85f, 1f, 1.15f }.Select(k => tall / (wide * k * 1.88f)).ToArray();
            }
            // From a head alone, whose chin is near the lower edge, to a whole body of eight heads.
            Parallel.ForEach(sizes, heads =>
            {
                float size = tall / (heads * 1.88f);
                var surface = Surface(size);
                foreach (float top in new[] { 0.86f, 1.15f })
                    for (int turn = 0; turn < 4; turn++)
                    {
                        if (Front >= 0 && turn != Front) continue;
                        HeadPlace at = Start(size, top, turn);
                        if (at.Size <= 0) continue;
                        var t = new Try { At = at, Surface = surface, Size = size };
                        for (int i = 0; i < 6; i++) Closer(t, i < 3 ? 0.7f : 0.45f);
                        t.Off += Strange(t.At);
                        all.Add(t);
                    }
            });
            List<Try> tries = all.ToList();
            if (tries.Count == 0) return new HeadPlace { Eyes = (low + high) / 2, Size = tall / 2, Turn = Quaternion.Identity };
            // The same model always gives the same face, however the threads ran.
            List<Try> last = tries.OrderBy(t => t.Off).ThenBy(t => t.Size).ThenBy(t => t.At.Eyes.X).ThenBy(t => t.At.Eyes.Z).Take(8).ToList();
            Parallel.ForEach(last, t => { for (int i = 0; i < 25; i++) Closer(t, i < 8 ? 0.4f : 0.2f); });
            Try best = last.OrderBy(t => t.Off + Strange(t.At)).First();
            Off = best.Off;
            if (LeftEye.HasValue && best.At.In(Between).Length() > 0.25f) return Start((LeftEye.Value - RightEye.Value).Length() / (2 * eyeAside),
                1, Math.Max(0, Front));
            if (Off < 0.09f) return best.At;
            if (Joint.HasValue && Front >= 0) return FromSkeleton();
            // On a face that is hardly there, only the place counts; how far it nods would be a guess.
            HeadPlace plain = best.At;
            Vector3 front = Vector3.Transform(Vector3.UnitZ, Quaternion.Conjugate(plain.Turn));
            plain.Turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, -MathF.Atan2(front.X, front.Z));
            return plain;
        }

        /// <summary>A face of a few triangles fits nowhere. The top of the head and the joint below it tell enough about its place.</summary>
        private HeadPlace FromSkeleton()
        {
            float top = high.Y, size = (top - Joint.Value.Y) / 1.75f;
            HeadPlace at = size <= 0 ? default : Start(size, 1f, Front);
            if (at.Size <= 0) return new HeadPlace { Eyes = Joint.Value, Size = Math.Max(1e-6f, (high.Y - low.Y) / 14), Turn = Quaternion.Identity };
            return at;
        }

        /// <summary>Places spread evenly over the upper half of the model, or over a head alone.</summary>
        private Vector3[] Spread(int count)
        {
            var sums = new double[triangles.Length / 3];
            double sum = 0;
            float from = high.Y - (high.Y - low.Y) * 0.6f;
            for (int i = 0; i < sums.Length; i++)
            {
                Vector3 a = points[triangles[i * 3]], b = points[triangles[i * 3 + 1]], c = points[triangles[i * 3 + 2]];
                if (a.Y > from || b.Y > from || c.Y > from) sum += Vector3.Cross(b - a, c - a).Length();
                sums[i] = sum;
            }
            var random = new Random(7);
            var o = new Vector3[count];
            for (int n = 0; n < count; n++)
            {
                int i = Array.BinarySearch(sums, random.NextDouble() * sum);
                i = Math.Min(i < 0 ? ~i : i, sums.Length - 1);
                float u = (float)random.NextDouble(), v = (float)random.NextDouble();
                if (u + v > 1) { u = 1 - u; v = 1 - v; }
                Vector3 a = points[triangles[i * 3]];
                o[n] = a + (points[triangles[i * 3 + 1]] - a) * u + (points[triangles[i * 3 + 2]] - a) * v;
            }
            return o;
        }

        /// <summary>How little the model around the face looks like a head. Else a tiny face would fit on every nose.</summary>
        private float Strange(HeadPlace at)
        {
            float sum = 0, above = (high.Y - at.Eyes.Y) / at.Size, far = Math.Max(0, above - 1.5f) + Math.Max(0, 0.5f - above);
            if (Joint.HasValue)
            {
                Vector3 j = at.In(Joint.Value);
                far = Math.Max(0, Math.Abs(j.X) - 0.2f) + Math.Max(0, j.Y + 0.2f) + Math.Max(0, -1.5f - j.Y);
            }
            if (LeftEye.HasValue) far = at.In(Between).Length() * 3;
            int n = 0;
            foreach (Vector3 s in spots)
            {
                Vector3 p = at.In(s);
                if ((p - new Vector3(0, 0, -0.45f)).LengthSquared() > 1.3f * 1.3f || p.Y < -0.9f) continue;
                HeadSurface.Hit h = whole.Near(p, Vector3.Zero, 0.4f);
                sum += h.Triangle < 0 ? 0.4f : h.Distance;
                n++;
            }
            // The head is on top of the model.
            return Math.Min(1, far * 0.3f) + (n < 25 ? 0.4f : sum / n);
        }

        /// <summary>The upper part of the model, in units of this size.</summary>
        private HeadSurface Surface(float size)
        {
            float from = high.Y - 4f * size;
            var t = new List<int>();
            for (int i = 0; i < triangles.Length; i += 3)
                if (points[triangles[i]].Y > from) { t.Add(triangles[i]); t.Add(triangles[i + 1]); t.Add(triangles[i + 2]); }
            return new HeadSurface(points.Select(p => p / size).ToArray(), t, 0.1f);
        }

        private HeadPlace Start(float size, float top, int turn)
        {
            Quaternion q = Quaternion.CreateFromAxisAngle(Vector3.UnitY, turn * MathF.PI / 2), back = Quaternion.Conjugate(q);
            float eyes = LeftEye.HasValue ? Between.Y : high.Y - top * size;
            Vector3 lo = new Vector3(float.MaxValue), hi = -lo;
            foreach (Vector3 p in points)
            {
                if (p.Y < eyes - 0.6f * size || p.Y > eyes + 0.5f * size) continue;
                Vector3 v = Vector3.Transform(p, q);
                lo = Vector3.Min(lo, v);
                hi = Vector3.Max(hi, v);
            }
            if (lo.X > hi.X) return default;
            // The nose stands about a third in front of the eyes.
            var at = new Vector3((lo.X + hi.X) / 2, eyes, hi.Z - 0.35f * size);
            return new HeadPlace { Eyes = Vector3.Transform(at, back), Size = size, Turn = q };
        }

        /// <summary>One step of moving, turning and stretching the face towards the model.</summary>
        private void Closer(Try t, float reach)
        {
            Quaternion back = Quaternion.Conjugate(t.At.Turn);
            float grow = t.At.Size / t.Size;
            Vector3 eyes = t.At.Eyes / t.Size;
            var a = new List<Vector3>();
            var b = new List<Vector3>();
            float off = 0;
            for (int i = 0; i < face.Length; i++)
            {
                Vector3 p = eyes + Vector3.Transform(face[i], back) * grow;
                HeadSurface.Hit h = t.Surface.Near(p, Vector3.Transform(faceNormals[i], back), reach * grow, 0.5f);
                off += h.Triangle < 0 ? 0.35f : Math.Min(0.35f, h.Distance / grow);
                if (h.Triangle < 0) continue;
                a.Add(p);
                b.Add(h.Place);
            }
            t.Off = off / face.Length;
            if (a.Count < face.Length / 5) { t.Off = 0.35f; return; }
            HeadPlace next = Move(t.At, t.Size, a, b);
            float wide = next.Size / t.Size;
            if (wide > 0.55f && wide < 1.8f) t.At = next;
        }

        /// <summary>The turn, stretch and move that bring "a" nearest to "b", for small turns.</summary>
        public static HeadPlace Move(HeadPlace at, float unit, List<Vector3> a, List<Vector3> b)
        {
            Vector3 from = Vector3.Zero, to = Vector3.Zero, side = Vector3.Zero;
            for (int i = 0; i < a.Count; i++) { from += a[i] / a.Count; to += b[i] / a.Count; }
            float xx = 0, yy = 0, zz = 0, xy = 0, xz = 0, yz = 0, along = 0, all = 0;
            for (int i = 0; i < a.Count; i++)
            {
                Vector3 r = a[i] - from, d = b[i] - to;
                side += Vector3.Cross(r, d);
                along += Vector3.Dot(r, d);
                all += r.LengthSquared();
                xx += r.Y * r.Y + r.Z * r.Z;
                yy += r.X * r.X + r.Z * r.Z;
                zz += r.X * r.X + r.Y * r.Y;
                xy -= r.X * r.Y;
                xz -= r.X * r.Z;
                yz -= r.Y * r.Z;
            }
            var m = new Matrix4x4(xx, xy, xz, 0, xy, yy, yz, 0, xz, yz, zz, 0, 0, 0, 0, 1);
            Quaternion q = Quaternion.Identity;
            if (Matrix4x4.Invert(m, out Matrix4x4 inverse))
            {
                Vector3 w = Vector3.TransformNormal(side, inverse);
                float turn = w.Length();
                if (turn > 1e-6f && turn < 10) q = Quaternion.CreateFromAxisAngle(w / turn, Math.Min(turn, 0.25f));
            }
            float grow = Math.Clamp(along / Math.Max(1e-9f, all), 0.85f, 1.18f);
            Vector3 eyes = to + Vector3.Transform(at.Eyes / unit - from, q) * grow;
            return new HeadPlace { Eyes = eyes * unit, Size = at.Size * grow, Turn = Quaternion.Normalize(at.Turn * Quaternion.Conjugate(q)) };
        }
    }
}
