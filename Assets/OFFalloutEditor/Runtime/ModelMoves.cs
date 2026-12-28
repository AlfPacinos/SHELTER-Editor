using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Numerics;

namespace OFFalloutEditor
{
    /// <summary>One moment of a move: how far each bone is turned from a body that stands with the arms held level.</summary>
    public sealed class ModelStance
    {
        public Quaternion[] Turns = Enumerable.Repeat(Quaternion.Identity, ModelBones.Count).ToArray();
        /// <summary>How far the hips are from their place, in lengths of a leg.</summary>
        public Vector3 Hips;
        /// <summary>The height of the lowest point of the body, in body heights: 0 on the ground.</summary>
        public float Low;
        /// <summary>How the weapon in the right hand is turned, for moves that know it; all zero for the others.</summary>
        public Quaternion Grip;

        public ModelStance Copy() { return new ModelStance { Turns = (Quaternion[])Turns.Clone(), Hips = Hips, Low = Low, Grip = Grip }; }

        /// <summary>Between two moments. Part 0 is a, part 1 is b.</summary>
        public static ModelStance Mix(ModelStance a, ModelStance b, float part)
        {
            var s = new ModelStance { Hips = Vector3.Lerp(a.Hips, b.Hips, part), Low = a.Low + (b.Low - a.Low) * part };
            for (int i = 0; i < s.Turns.Length; i++) s.Turns[i] = Quaternion.Slerp(a.Turns[i], b.Turns[i], part);
            s.Grip = a.Grip.LengthSquared() < 0.5f || b.Grip.LengthSquared() < 0.5f ? (part < 0.5f ? a.Grip : b.Grip) : Quaternion.Slerp(a.Grip, b.Grip, part);
            return s;
        }

        /// <summary>The legs of this one with the back, arms and head of another.</summary>
        public ModelStance With(ModelStance upper, float part = 1)
        {
            ModelStance s = Copy();
            for (int i = ModelBones.Spine; i <= ModelBones.HandR; i++) s.Turns[i] = Quaternion.Slerp(Turns[i], upper.Turns[i], part);
            return s;
        }

        /// <summary>Turns the whole body round the up axis, in degrees.</summary>
        public ModelStance Turned(float degrees)
        {
            ModelStance s = Copy();
            Quaternion q = Quaternion.CreateFromAxisAngle(Vector3.UnitY, degrees * MathF.PI / 180);
            for (int i = 0; i < s.Turns.Length; i++) s.Turns[i] = q * s.Turns[i];
            s.Hips = Vector3.Transform(s.Hips, q);
            return s;
        }
    }

    /// <summary>
    /// The moves the editor brings along: those of FOnline 3D for men ("m-aa") and women ("f-aa"), used with permission,
    /// and plain ones under CC0 by the Mesh2Motion project. They are kept as bone turns
    /// only, 30 moments a second. No body and no picture is in the file.
    /// </summary>
    public sealed class ModelMoves
    {
        public const int PerSecond = 30;
        private const int Mark = 0x324D4353;
        private readonly Dictionary<string, ModelStance[]> clips = new Dictionary<string, ModelStance[]>();

        public IEnumerable<string> Names { get { return clips.Keys; } }
        public void Add(string name, ModelStance[] clip) { clips[name] = clip; }
        public bool Has(string name) { return clips.ContainsKey(name); }
        public float Length(string name) { return (clips[name].Length - 1) / (float)PerSecond; }

        public ModelStance At(string name, float seconds)
        {
            ModelStance[] c = clips[name];
            float at = Math.Max(0, Math.Min(c.Length - 1, seconds * PerSecond));
            int i = (int)at;
            return i + 1 >= c.Length ? c[i].Copy() : ModelStance.Mix(c[i], c[i + 1], at - i);
        }

        public static ModelMoves Read(byte[] file)
        {
            var m = new ModelMoves();
            using (var zip = new GZipStream(new MemoryStream(file), CompressionMode.Decompress))
            using (var r = new BinaryReader(zip))
            {
                if (r.ReadInt32() != Mark) throw new InvalidDataException("The file of moves is damaged.");
                int count = r.ReadInt32();
                for (int c = 0; c < count; c++)
                {
                    string name = r.ReadString();
                    var clip = new ModelStance[r.ReadInt32()];
                    for (int i = 0; i < clip.Length; i++)
                    {
                        clip[i] = new ModelStance { Hips = new Vector3(Part(r), Part(r), Part(r)) * 4, Low = Part(r) };
                        for (int b = 0; b < ModelBones.Count; b++) clip[i].Turns[b] = Quaternion.Normalize(new Quaternion(Part(r), Part(r), Part(r), Part(r)));
                        var grip = new Quaternion(Part(r), Part(r), Part(r), Part(r));
                        if (grip.LengthSquared() > 0.5f) clip[i].Grip = Quaternion.Normalize(grip);
                    }
                    m.clips[name] = clip;
                }
            }
            return m;
        }

        private static float Part(BinaryReader r) { return r.ReadInt16() / 32767f; }

        public byte[] Write()
        {
            var to = new MemoryStream();
            using (var zip = new GZipStream(to, CompressionLevel.Optimal))
            using (var w = new BinaryWriter(zip))
            {
                void Put(float f) { w.Write((short)Math.Round(Math.Max(-1, Math.Min(1, f)) * 32767)); }
                w.Write(Mark);
                w.Write(clips.Count);
                foreach (KeyValuePair<string, ModelStance[]> c in clips.OrderBy(c => c.Key, StringComparer.Ordinal))
                {
                    w.Write(c.Key);
                    w.Write(c.Value.Length);
                    foreach (ModelStance s in c.Value)
                    {
                        Put(s.Hips.X / 4); Put(s.Hips.Y / 4); Put(s.Hips.Z / 4); Put(s.Low);
                        foreach (Quaternion q in s.Turns.Append(s.Grip)) { Put(q.X); Put(q.Y); Put(q.Z); Put(q.W); }
                    }
                }
            }
            return to.ToArray();
        }
    }
}
