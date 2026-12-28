using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;

namespace OFFalloutEditor
{
    /// <summary>One face shape of a model: the points it moves, and how far when it is fully on.</summary>
    public sealed class ModelMorph
    {
        public string Name = "";
        /// <summary>How far the shape is on when the file is opened. The points of the model hold that already.</summary>
        public float Rest;
        /// <summary>Rising numbers of the points that move, and the move of each.</summary>
        public int[] Points = new int[0];
        public Vector3[] Moves = new Vector3[0];
        /// <summary>The own Rest of each point, only when the parts of the shape start with different amounts; else null.</summary>
        public float[] Rests;
        internal readonly List<int[]> PointParts = new List<int[]>();
        internal readonly List<Vector3[]> MoveParts = new List<Vector3[]>();
        internal readonly List<float> RestParts = new List<float>();

        /// <summary>Adds the shape to a copy of the points of the model. The amount counts from Rest: for half on, give 0.5 - Rest.</summary>
        public void Add(Vector3[] to, float amount)
        {
            for (int i = 0; i < Points.Length; i++) to[Points[i]] += Moves[i] * (Rests == null ? amount : amount + Rest - Rests[i]);
        }
    }

    public sealed partial class ModelFile
    {
        public const int MaxMorphs = 400;
        private const int MaxMoves = 12000000, MaxNames = 100000, MaxLoose = 1200000;
        private const long MaxWork = 300000000;

        /// <summary>The face shapes. One name in several parts (face, teeth, eyelashes) is one shape; those that move nothing are left out.</summary>
        public readonly List<ModelMorph> Morphs = new List<ModelMorph>();

        /// <summary>For each node with a mesh: the shape behind each target, or -1 for one that is not kept.</summary>
        private readonly Dictionary<int, int[]> shapesOf = new Dictionary<int, int[]>();
        private readonly List<KeyValuePair<int, byte[]>> lastViews = new List<KeyValuePair<int, byte[]>>();
        private int moves;
        private long work, loose;

        private void Warn(string text) { if (!Warnings.Contains(text)) Warnings.Add(text); }

        private void PlanShapes()
        {
            ModelJson nodes = json["nodes"];
            var all = new List<string>();
            var numberOf = new Dictionary<string, int>();
            var known = new Dictionary<int, int[]>();
            var unnamed = new Dictionary<int, int>();
            int total = 0, next = 0;
            for (int n = 0; n < nodes.Count; n++)
            {
                int which = nodes[n]["mesh"].Int(-1);
                ModelJson mesh = json["meshes"][which], names = mesh["extras"]["targetNames"];
                int count = mesh["primitives"].Items.Select(p => p["targets"].Count).DefaultIfEmpty(0).Max();
                if (count == 0) continue;
                bool own = names.Count == 0 && nodes[n]["extras"]["targetNames"].Count > 0;
                if (!own && known.TryGetValue(which, out int[] same)) { shapesOf[n] = same; continue; }
                if ((total += count) > MaxNames) { Warn("This model has too many face shapes. Some were left out."); break; }
                if (own) names = nodes[n]["extras"]["targetNames"];
                List<string> found = Names(mesh, names, count);
                if (found.Contains(""))
                {
                    // Parts with as many nameless shapes belong together.
                    if (!unnamed.TryGetValue(count, out int first)) { unnamed[count] = first = next; next += count; }
                    for (int k = 0; k < count; k++) if (found[k] == "") found[k] = "Shape " + (first + k + 1);
                }
                var shapes = new int[count];
                var used = new Dictionary<string, int>();
                for (int k = 0; k < count; k++)
                {
                    string name = found[k];
                    while (used.TryGetValue(name, out int times)) { used[name] = times + 1; name += " " + (times + 1); }
                    used[name] = 1;
                    if (!numberOf.TryGetValue(name, out shapes[k])) { numberOf[name] = shapes[k] = all.Count; all.Add(name); }
                }
                shapesOf[n] = shapes;
                if (!own) known[which] = shapes;
            }
            KeepShapes(all);
        }

        private static List<string> Names(ModelJson mesh, ModelJson names, int count)
        {
            ModelJson parts = mesh["primitives"];
            if (names.Count == 0) names = parts.Items.Select(p => p["extras"]["targetNames"]).FirstOrDefault(t => t.Count > 0) ?? names;
            ModelJson part = parts.Items.First(p => p["targets"].Count == count);
            var found = new List<string>(count);
            for (int k = 0; k < count; k++)
            {
                string name = names[k].Text().Trim();
                found.Add(name != "" ? name : part["targets"][k]["extras"]["name"].Text().Trim());
            }
            return found;
        }

        /// <summary>With too many shapes, those with a known face name go first.</summary>
        private void KeepShapes(List<string> all)
        {
            var place = Enumerable.Range(0, all.Count).ToArray();
            if (all.Count > MaxMorphs)
            {
                Warn("This model has " + all.Count.ToString("N0") + " shapes. The editor keeps " + MaxMorphs + ", those with known face names first.");
                var face = new FaceNames(all);
                var keep = new HashSet<int>(place.OrderBy(i => face.Known(i) ? 0 : 1).Take(MaxMorphs));
                int next = 0;
                for (int i = 0; i < place.Length; i++) place[i] = keep.Contains(i) ? next++ : -1;
            }
            for (int i = 0; i < all.Count; i++) if (place[i] >= 0) Morphs.Add(new ModelMorph { Name = all[i] });
            foreach (int[] shapes in shapesOf.Values.Distinct().ToArray())
                for (int k = 0; k < shapes.Length; k++) shapes[k] = place[shapes[k]];
        }

        /// <summary>The shapes of one part, moved by the same matrices as its points. Shapes that are on from the start change the points.</summary>
        private void ReadShapes(int node, ModelJson part, int first, int count, Matrix4x4[] move, float[] joint)
        {
            ModelJson targets = part["targets"], at = json["nodes"][node], on = at["weights"];
            if (targets.Count == 0 || !shapesOf.TryGetValue(node, out int[] shapes)) return;
            if (on.Count == 0) on = json["meshes"][at["mesh"].Int(-1)]["weights"];
            for (int k = 0; k < targets.Count; k++)
            {
                work += 16;
                float rest = on[k].Float();
                if (float.IsNaN(rest) || float.IsInfinity(rest)) rest = 0;
                if (work > MaxWork || moves > MaxMoves) { Warn("This model has too many face shapes. Some were left out."); return; }
                if (!targets[k]["POSITION"].Exists || shapes[k] < 0 && rest == 0) continue;
                ModelMorph morph = shapes[k] < 0 ? null : Morphs[shapes[k]];
                try
                {
                    float[] far = Load(json["accessors"][targets[k]["POSITION"].Int(-1)], ShapeView, count);
                    AddShape(morph, far, first, count, rest, move, joint);
                }
                catch (InvalidDataException)
                {
                    work += 5000;
                    Warn("Some of its face shapes are damaged and were left out.");
                }
            }
        }

        private void AddShape(ModelMorph morph, float[] far, int first, int count, float rest, Matrix4x4[] move, float[] joint)
        {
            int n = 0;
            for (int i = 0; i < count; i++) if (far[i * 3] != 0 || far[i * 3 + 1] != 0 || far[i * 3 + 2] != 0) n++;
            var which = new int[n];
            var way = new Vector3[n];
            n = 0;
            for (int i = 0; i < count; i++)
            {
                var d = new Vector3(far[i * 3], far[i * 3 + 1], far[i * 3 + 2]);
                if (d == Vector3.Zero) continue;
                Vector3 sum = Vector3.Zero;
                for (int k = 0; k < 4; k++)
                {
                    float w = pointWeights[(first + i) * 4 + k];
                    int j = joint == null ? 0 : (int)joint[i * 4 + k];
                    if (w > 0) sum += Vector3.TransformNormal(d, move[j < 0 || j >= move.Length ? 0 : j]) * w;
                }
                Vector3 there = points[first + i] + sum * rest;
                float size = sum.X + sum.Y + sum.Z + there.X + there.Y + there.Z;
                if (float.IsNaN(size) || float.IsInfinity(size)) throw new InvalidDataException("The model file is damaged.");
                which[n] = first + i;
                way[n++] = sum;
            }
            for (int i = 0; i < n && rest != 0; i++) points[which[i]] += way[i] * rest;
            if (morph == null || n == 0) return;
            if (morph.Rest == 0) morph.Rest = rest;
            morph.PointParts.Add(which);
            morph.MoveParts.Add(way);
            morph.RestParts.Add(rest);
            moves += n;
        }

        /// <summary>One list for each shape. Moves below a millionth of the model are noise.</summary>
        private void JoinShapes()
        {
            Vector3 low = Points[0], high = Points[0];
            foreach (Vector3 p in Points) { low = Vector3.Min(low, p); high = Vector3.Max(high, p); }
            float least = (high - low).Length() * 1e-6f;
            foreach (ModelMorph m in Morphs)
            {
                var way = new Vector3[m.MoveParts.Sum(p => p.Count(v => v.Length() > least))];
                var which = new int[way.Length];
                if (m.RestParts.Any(r => r != m.Rest)) m.Rests = new float[way.Length];
                int n = 0;
                for (int part = 0; part < m.MoveParts.Count; part++)
                    for (int i = 0; i < m.MoveParts[part].Length; i++)
                    {
                        if (!(m.MoveParts[part][i].Length() > least)) continue;
                        which[n] = m.PointParts[part][i];
                        if (m.Rests != null) m.Rests[n] = m.RestParts[part];
                        way[n++] = m.MoveParts[part][i];
                    }
                m.Points = which;
                m.Moves = way;
                m.PointParts.Clear();
                m.MoveParts.Clear();
                m.RestParts.Clear();
            }
            Morphs.RemoveAll(m => m.Points.Length == 0);
            shapesOf.Clear();
            lastViews.Clear();
        }

        /// <summary>Keeps only the last three views (points, sparse places, sparse moves): hundreds would fill the memory.</summary>
        private byte[] ShapeView(int index)
        {
            if (views.TryGetValue(index, out byte[] known)) return known;
            int at = lastViews.FindIndex(v => v.Key == index);
            if (at < 0)
            {
                if (lastViews.Count == 3) lastViews.RemoveAt(0);
                // Counted first: a view that turns out to be damaged at its end took as long.
                work += ModelUnpack.Size(json["bufferViews"][index]) / 8;
                lastViews.Add(new KeyValuePair<int, byte[]>(index, ModelUnpack.View(json["bufferViews"][index], body)));
                return lastViews[lastViews.Count - 1].Value;
            }
            KeyValuePair<int, byte[]> found = lastViews[at];
            lastViews.RemoveAt(at);
            lastViews.Add(found);
            return found.Value;
        }

        /// <summary>The numbers of one accessor. A face shape says how many points it needs, and may be all zero.</summary>
        private float[] Load(ModelJson a, Func<int, byte[]> viewOf, int need = -1)
        {
            ModelJson few = a["sparse"];
            int parts = Parts(a["type"].Text()), kind = a["componentType"].Int(), count = a["count"].Int(), from = a["bufferView"].Int(-1);
            bool scaled = a["normalized"].Bool();
            if (need >= 0 && (count != need || parts != 3)) throw new InvalidDataException("The model file is damaged.");
            work += need < 0 ? 0 : count;
            float[] f;
            if (a["bufferView"].Exists || need < 0 && !few.Exists)
                f = Row(viewOf(from), a["byteOffset"].Int(), json["bufferViews"][from]["byteStride"].Int(), count, parts, kind, scaled);
            else
            {
                if (count < 0 || need < 0 && (count > MaxLoose || (loose += (long)count * parts) > 4 * MaxLoose * 4L))
                    throw new InvalidDataException("The model file is damaged.");
                f = new float[count * parts];
            }
            int n = few["count"].Int();
            if (!few.Exists || n == 0) return f;
            ModelJson order = few["indices"], values = few["values"];
            if (n > count) throw new InvalidDataException("The model file is damaged.");
            float[] at = Row(viewOf(order["bufferView"].Int(-1)), order["byteOffset"].Int(), 0, n, 1, order["componentType"].Int(), false);
            float[] v = Row(viewOf(values["bufferView"].Int(-1)), values["byteOffset"].Int(), 0, n, parts, kind, scaled);
            for (int i = 0; i < n; i++)
            {
                if (!(at[i] >= 0 && at[i] < count)) throw new InvalidDataException("The model file is damaged.");
                for (int c = 0; c < parts; c++) f[(int)at[i] * parts + c] = v[i * parts + c];
            }
            return f;
        }

        private static float[] Row(byte[] data, long start, int step, int count, int parts, int kind, bool scaled)
        {
            int size = kind == 5126 || kind == 5125 ? 4 : kind == 5123 || kind == 5122 ? 2 : 1;
            if (step == 0) step = size * parts;
            if (data == null || count < 0 || step < 1 || start < 0 || count > 0 && start + (long)step * (count - 1) + size * parts > data.Length)
                throw new InvalidDataException("The model file is damaged.");
            var f = new float[count * parts];
            for (int i = 0; i < count; i++)
                for (int c = 0; c < parts; c++) f[i * parts + c] = One(data, (int)(start + (long)i * step + c * size), kind, scaled);
            return f;
        }
    }
}
