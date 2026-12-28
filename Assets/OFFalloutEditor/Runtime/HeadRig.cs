using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace OFFalloutEditor
{
    /// <summary>Makes a head that can move its face from any model of a head: with the model's own face shapes, or with those of the
    /// free face laid over it.</summary>
    public sealed class HeadRig
    {
        private const float Fade = 0.05f, Gone = 0.22f;
        private readonly HeadTemplate face;
        private readonly HeadMesh m;
        private Vector3[] places;
        /// <summary>The first triangle of the mouth that was put into the model.</summary>
        public int Added { get; private set; } = int.MaxValue;
        /// <summary>The dots as they are used, found or set by hand.</summary>
        public Vector3[] Dots { get; private set; }
        public bool OwnShapes { get; private set; }
        /// <summary>The lips were one skin and were cut.</summary>
        public bool Cut { get; private set; }

        private HeadRig(HeadTemplate face, HeadMesh m) { this.face = face; this.m = m; }

        /// <summary>The model moved into the units of a head. What is far below the neck is left out.</summary>
        public static HeadMesh Still(ModelFile f, HeadPlace at, bool dress = true)
        {
            var m = new HeadMesh
            {
                Points = f.Points.Select(at.In).ToArray(), Normals = f.Normals.Select(at.Way).ToArray(), Uvs = f.Uvs, Tints = f.Tints,
                Materials = f.Materials.ToList(), Part = new byte[f.Points.Length], Follow = new float[f.Points.Length],
            };
            if (dress) HeadArms.Lower(m.Points, m.Normals, f.Triangles);
            var t = new List<int>();
            var of = new List<int>();
            for (int i = 0; i < f.Triangles.Length; i += 3)
            {
                if (Enumerable.Range(i, 3).All(k => m.Points[f.Triangles[k]].Y < -2.4f)) continue;
                for (int k = 0; k < 3; k++) t.Add(f.Triangles[i + k]);
                of.Add(f.TriangleMaterial[i / 3]);
            }
            m.Triangles = t.ToArray();
            m.TriangleMaterial = of.ToArray();
            return m;
        }

        /// <summary>The dots on a model, without the slow rest.</summary>
        public static Vector3[] Find(HeadTemplate face, HeadMesh still, Vector3[] byHand, out float off)
        {
            var fit = new HeadFit(face, new HeadSurface(still.Points, still.Triangles));
            off = fit.Run(byHand);
            return face.Dots.Select((p, d) => byHand != null && !float.IsNaN(byHand[d].X) ? byHand[d] : fit.Places[p]).ToArray();
        }

        /// <summary>"dots": those set by hand, NaN for the others; or null.</summary>
        public static HeadMesh Make(HeadTemplate face, ModelFile file, HeadPlace at, Vector3[] dots, bool own, out HeadRig rig, Vector3? shirt = null)
        {
            HeadMesh m = Still(file, at);
            rig = new HeadRig(face, m);
            var names = new FaceNames(file.Morphs.Select(s => s.Name).ToArray());
            var fit = new HeadFit(face, new HeadSurface(m.Points, m.Triangles));
            fit.Run(dots);
            rig.places = fit.Places;
            rig.Dots = face.Dots.Select((p, d) => dots != null && !float.IsNaN(dots[d].X) ? dots[d] : fit.Places[p]).ToArray();
            rig.OwnShapes = own && names.Has("jawOpen");
            rig.Eyes();
            if (rig.OwnShapes) rig.Own(file, at, names);
            else rig.Borrow();
            m.Inside = HeadInside.Find(m, rig.Dots, rig.Added);
            // A head that ends at the neck gets shoulders, if a shirt is wanted.
            if (shirt.HasValue && HeadShoulders.Missing(m)) HeadShoulders.Add(m, face, rig.places, HeadShoulders.SkinOf(m), shirt.Value);
            m.Follow = m.Points.Select(Followed).ToArray();
            return m;
        }

        /// <summary>The free face itself as a person, in a shirt.</summary>
        public static HeadMesh Example(HeadTemplate face, Vector3 shirt)
        {
            HeadMesh t = face.Mesh;
            var m = new HeadMesh
            {
                Points = (Vector3[])t.Points.Clone(), Normals = t.Normals, Uvs = t.Uvs, Tints = t.Tints, Materials = t.Materials.ToList(), Part = t.Part,
                Side = (byte[])face.Side.Clone(), LeftEye = t.LeftEye, RightEye = t.RightEye,
            };
            // Bare skin under the shirt goes, or it would show through.
            int[] keep = Enumerable.Range(0, t.TriangleMaterial.Length)
                .Where(i => Enumerable.Range(i * 3, 3).Any(k => t.Points[t.Triangles[k]].Y > -1.2f)).ToArray();
            m.Triangles = keep.SelectMany(i => new[] { t.Triangles[i * 3], t.Triangles[i * 3 + 1], t.Triangles[i * 3 + 2] }).ToArray();
            m.TriangleMaterial = keep.Select(i => t.TriangleMaterial[i]).ToArray();
            m.Inside = m.TriangleMaterial.Select(k => k != HeadTemplate.SkinMaterial && k != HeadTemplate.EyeMaterial).ToArray();
            foreach (string name in t.Shapes.Keys) m.Shapes[name] = t.Shapes[name];
            HeadShoulders.Add(m, face, t.Points, HeadShoulders.SkinOf(t), shirt);
            m.Follow = m.Points.Select(Followed).ToArray();
            return m;
        }

        private static float Followed(Vector3 p)
        {
            float t = Math.Clamp((p.Y + 0.30f * p.Z + 1.55f) / 0.75f, 0, 1);
            return t * t * (3 - 2 * t);
        }

        /// <summary>Separate balls near the eyes are eyes: they turn, and no lid takes them along.</summary>
        private void Eyes()
        {
            Vector3 D(int d) { return Dots[d]; }
            m.LeftEye = (D(HeadDots.EyeIn) + D(HeadDots.EyeOut)) / 2 - new Vector3(0, 0, 0.05f);
            int right = HeadDots.Twin(HeadDots.EyeIn);
            m.RightEye = (D(right) + D(HeadDots.Twin(HeadDots.EyeOut))) / 2 - new Vector3(0, 0, 0.05f);
            int[] one = m.Joined(), root = Enumerable.Range(0, m.Points.Length).ToArray();
            int Root(int i) { while (root[i] != i) i = root[i] = root[root[i]]; return i; }
            for (int i = 0; i < m.Triangles.Length; i += 3)
                for (int k = 1; k < 3; k++) root[Root(one[m.Triangles[i + k]])] = Root(one[m.Triangles[i]]);
            foreach (IGrouping<int, int> g in Enumerable.Range(0, one.Length).GroupBy(i => Root(one[i])).Where(g => g.Count() > 12))
            {
                Vector3 low = g.Select(i => m.Points[i]).Aggregate(Vector3.Min), high = g.Select(i => m.Points[i]).Aggregate(Vector3.Max), box = high - low;
                float large = Math.Max(box.X, Math.Max(box.Y, box.Z));
                if (large < 0.08f || large > 0.6f || box.X < large * 0.5f || box.Y < large * 0.5f) continue;
                Vector3 middle = (low + high) / 2;
                bool left = middle.X > 0;
                Vector3 eye = left ? m.LeftEye : m.RightEye, d = middle - eye;
                if (Math.Abs(d.X) > 0.13f || Math.Abs(d.Y) > 0.13f || Math.Abs(d.Z) > 0.3f) continue;
                foreach (int i in g) m.Part[i] = left ? HeadMesh.EyeLeft : HeadMesh.EyeRight;
                // A flat iris in front of a ball turns round the middle of the ball.
                if (box.Z < large * 0.6f) continue;
                if (left) m.LeftEye = middle; else m.RightEye = middle;
            }
        }

        private void Own(ModelFile file, HeadPlace at, FaceNames names)
        {
            foreach (string target in FaceNames.Shapes.Concat(FaceNames.Visemes))
            {
                if (!names.Has(target)) continue;
                var sum = new Dictionary<int, Vector3>();
                foreach (FaceSource s in names[target])
                {
                    ModelMorph morph = file.Morphs[s.Morph];
                    for (int i = 0; i < morph.Points.Length; i++)
                    {
                        sum.TryGetValue(morph.Points[i], out Vector3 o);
                        sum[morph.Points[i]] = o + at.Way(morph.Moves[i]) / at.Size * s.Weight;
                    }
                }
                m.Shapes[target] = new HeadShape { Points = sum.Keys.ToArray(), Moves = sum.Values.ToArray() };
            }
        }

        private void Borrow()
        {
            Vector3 mouth = Dots[HeadDots.Mouth];
            var fine = new HeadFine(m);
            fine.Refine(p => Longest(p, mouth), 160000);
            fine.Put(m);
            var lips = new HeadLine(Dots[HeadDots.MouthEnd], mouth, Dots[HeadDots.Twin(HeadDots.MouthEnd)]);
            Cut = HeadLips.Open(m, lips);
            HeadMesh t = face.Mesh;
            var inside = new List<int>();
            var above = new List<int>();
            var below = new List<int>();
            for (int i = 0; i < t.Triangles.Length; i += 3)
            {
                int k = t.TriangleMaterial[i / 3];
                if (k == HeadTemplate.EyeMaterial) continue;
                if (k != HeadTemplate.SkinMaterial) inside.Add(i / 3);
                byte side = Math.Max(face.Side[t.Triangles[i]], Math.Max(face.Side[t.Triangles[i + 1]], face.Side[t.Triangles[i + 2]]));
                for (int c = 0; c < 3 && side != 2; c++) above.Add(t.Triangles[i + c]);
                for (int c = 0; c < 3 && side != 1; c++) below.Add(t.Triangles[i + c]);
            }
            HeadSurface up = new HeadSurface(places, above), down = new HeadSurface(places, below);
            Take(up, above, down, below);
            new HeadCalm(m).Smooth(Cut ? 5 : 2);
            new HeadLids(m, Dots).Make();
            AddMouth(inside);
        }

        /// <summary>Small triangles where the face moves most.</summary>
        private float Longest(Vector3 p, Vector3 mouth)
        {
            float far = Math.Min((p - mouth).Length(), Math.Min((p - Dots[HeadDots.EyeTop]).Length(), (p - Dots[HeadDots.Twin(HeadDots.EyeTop)]).Length()));
            return p.Z < -0.5f || p.Y < -1.3f || p.Y > 0.6f ? 9 : far < 0.35f ? 0.045f : 0.13f;
        }

        /// <summary>Every point moves like the nearest place of the free face.</summary>
        private void Take(HeadSurface up, List<int> above, HeadSurface down, List<int> below)
        {
            HeadMesh t = face.Mesh;
            var moves = new Dictionary<int, List<(int, Vector3)>>();
            string[] names = t.Shapes.Keys.ToArray();
            for (int s = 0; s < names.Length; s++)
                for (int i = 0; i < t.Shapes[names[s]].Points.Length; i++)
                {
                    int p = t.Shapes[names[s]].Points[i];
                    if (!moves.TryGetValue(p, out var l)) moves[p] = l = new List<(int, Vector3)>();
                    l.Add((s, t.Shapes[names[s]].Moves[i]));
                }
            var points = names.Select(n => new List<int>()).ToArray();
            var by = names.Select(n => new List<Vector3>()).ToArray();
            var sum = new Vector3[names.Length];
            float[] shared = HeadLips.Corners(m);
            for (int i = 0; i < m.Points.Length; i++)
            {
                Vector3 p = m.Points[i];
                if (m.Part[i] != HeadMesh.Skin || p.Z < -0.9f || p.Y < -1.8f || p.Y > 1.1f) continue;
                bool low = m.Side[i] == 2;
                Array.Clear(sum, 0, sum.Length);
                void Lend(HeadSurface on, List<int> of, float part)
                {
                    HeadSurface.Hit h = on.Near(p, m.Normals[i], Gone, 0.1f);
                    if (h.Triangle < 0) h = on.Near(p, Vector3.Zero, Gone);
                    if (h.Triangle < 0) return;
                    part *= 1 - Math.Clamp((h.Distance - Fade) / (Gone - Fade), 0, 1);
                    for (int c = 0; c < 3; c++)
                        if (moves.TryGetValue(of[h.Triangle + c], out var l)) foreach (var (s, v) in l) sum[s] += v * part * (c == 0 ? h.U
                            : c == 1 ? h.V : h.W);
                }
                Lend(low ? down : up, low ? below : above, 1 - shared[i]);
                if (shared[i] > 0) Lend(low ? up : down, low ? above : below, shared[i]);
                for (int s = 0; s < sum.Length; s++)
                    if (sum[s].LengthSquared() > 1e-7f) { points[s].Add(i); by[s].Add(sum[s]); }
            }
            for (int s = 0; s < names.Length; s++) m.Shapes[names[s]] = new HeadShape { Points = points[s].ToArray(), Moves = by[s].ToArray() };
        }

        /// <summary>Behind the lips come the mouth, the teeth and the tongue of the free face, unless the model has teeth of its own.</summary>
        private void AddMouth(List<int> inside)
        {
            if (m.Materials.Any(k => k.Name.IndexOf("teeth", StringComparison.OrdinalIgnoreCase) >= 0
                || k.Name.IndexOf("tooth", StringComparison.OrdinalIgnoreCase) >= 0)) return;
            HeadMesh t = face.Mesh;
            int first = m.Materials.Count, before = m.Points.Length;
            Added = m.TriangleMaterial.Length;
            m.Materials.AddRange(t.Materials);
            int[] of = inside.SelectMany(i => new[] { t.Triangles[i * 3], t.Triangles[i * 3 + 1], t.Triangles[i * 3 + 2] }).Distinct().ToArray();
            var at = new Dictionary<int, int>();
            for (int i = 0; i < of.Length; i++) at[of[i]] = before + i;
            // A little further back, so that it never shows through closed lips.
            Vector3[] back = of.Select(i => places[i] - new Vector3(0, 0, 0.03f)).ToArray();
            new HeadFront(m).Behind(back);
            m.Points = m.Points.Concat(back).ToArray();
            m.Normals = m.Normals.Concat(of.Select(i => t.Normals[i])).ToArray();
            m.Uvs = m.Uvs.Concat(of.Select(i => t.Uvs[i])).ToArray();
            m.Tints = m.Tints.Concat(of.Select(i => Vector4.One)).ToArray();
            m.Part = m.Part.Concat(of.Select(i => HeadMesh.Skin)).ToArray();
            m.Side = m.Side.Concat(of.Select(i => (byte)3)).ToArray();
            m.TriangleMaterial = m.TriangleMaterial.Concat(inside.Select(i => first + t.TriangleMaterial[i])).ToArray();
            m.Triangles = m.Triangles.Concat(inside.SelectMany(i => Enumerable.Range(i * 3, 3).Select(k => at[t.Triangles[k]]))).ToArray();
            foreach (string name in t.Shapes.Keys)
            {
                HeadShape s = t.Shapes[name], mine = m.Shapes[name];
                int[] k = Enumerable.Range(0, s.Points.Length).Where(i => at.ContainsKey(s.Points[i])).ToArray();
                mine.Points = mine.Points.Concat(k.Select(i => at[s.Points[i]])).ToArray();
                mine.Moves = mine.Moves.Concat(k.Select(i => s.Moves[i])).ToArray();
            }
            m.Changed();
        }
    }
}
