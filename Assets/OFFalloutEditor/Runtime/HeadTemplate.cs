using System;
using System.IO;
using System.Linq;
using System.Numerics;

namespace OFFalloutEditor
{
    /// <summary>The free face as a file: points in steps of 1/8000, so it stays small.</summary>
    public sealed partial class HeadTemplate
    {
        private const uint Mark = 0x31444846;
        private const float Step = 8000, Fine = 16000;

        public static HeadTemplate Read(byte[] data)
        {
            using (var r = new BinaryReader(new MemoryStream(data)))
            {
                if (r.ReadUInt32() != Mark) throw new InvalidDataException("The free face is damaged.");
                Vector3 V(float step) { return new Vector3(r.ReadInt16() / step, r.ReadInt16() / step, r.ReadInt16() / step); }
                var m = new HeadMesh();
                var t = new HeadTemplate { Mesh = m };
                int n = r.ReadInt32(), k = r.ReadInt32();
                m.Points = Enumerable.Range(0, n).Select(i => V(Step)).ToArray();
                m.Normals = Enumerable.Range(0, n).Select(i => Vector3.Normalize(new Vector3(r.ReadSByte(), r.ReadSByte(), r.ReadSByte()))).ToArray();
                m.Uvs = Enumerable.Range(0, n).Select(i => new Vector2(r.ReadUInt16() / 65535f, r.ReadUInt16() / 65535f)).ToArray();
                m.Tints = Enumerable.Range(0, n).Select(i => new Vector4(r.ReadByte() / 255f, r.ReadByte() / 255f, r.ReadByte() / 255f, 1)).ToArray();
                m.Part = r.ReadBytes(n);
                t.Side = r.ReadBytes(n);
                m.Follow = r.ReadBytes(n).Select(b => b / 255f).ToArray();
                m.Triangles = Enumerable.Range(0, k * 3).Select(i => (int)r.ReadUInt16()).ToArray();
                m.TriangleMaterial = r.ReadBytes(k).Select(b => (int)b).ToArray();
                m.LeftEye = V(Step);
                m.RightEye = V(Step);
                for (int i = 0; i < HeadDots.Count; i++) t.Dots[i] = r.ReadUInt16();
                for (int s = r.ReadByte(); s > 0; s--)
                {
                    string name = r.ReadString();
                    int c = r.ReadUInt16();
                    var shape = new HeadShape { Points = Enumerable.Range(0, c).Select(i => (int)r.ReadUInt16()).ToArray() };
                    shape.Moves = Enumerable.Range(0, c).Select(i => V(Fine)).ToArray();
                    m.Shapes[name] = shape;
                }
                m.Materials.AddRange(new[]
                {
                    new ModelMaterial { Name = "Skin" }, new ModelMaterial { Name = "Mouth", Colour = new Vector4(0.16f, 0.05f, 0.04f, 1) },
                    new ModelMaterial { Name = "Teeth", Colour = new Vector4(0.72f, 0.68f, 0.55f, 1) },
                    new ModelMaterial { Name = "Tongue", Colour = new Vector4(0.42f, 0.16f, 0.14f, 1) },
                    new ModelMaterial { Name = "Eyes", Picture = HeadEye.Picture(new Vector3(0.25f, 0.38f, 0.30f)) },
                });
                return t;
            }
        }

        public byte[] Write()
        {
            var s = new MemoryStream();
            using (var w = new BinaryWriter(s))
            {
                void V(Vector3 v, float step) { foreach (float f in new[] { v.X, v.Y, v.Z }) w.Write((short)Math.Clamp(MathF.Round(f * step), -32767, 32767)); }
                HeadMesh m = Mesh;
                w.Write(Mark);
                w.Write(m.Points.Length);
                w.Write(m.TriangleMaterial.Length);
                foreach (Vector3 p in m.Points) V(p, Step);
                foreach (Vector3 n in m.Normals) foreach (float f in new[] { n.X, n.Y, n.Z }) w.Write((sbyte)MathF.Round(f * 127));
                foreach (Vector2 u in m.Uvs) foreach (float f in new[] { u.X, u.Y }) w.Write((ushort)Math.Clamp(MathF.Round(f * 65535), 0, 65535));
                foreach (Vector4 t in m.Tints) foreach (float f in new[] { t.X, t.Y, t.Z }) w.Write((byte)Math.Clamp(MathF.Round(f * 255), 0, 255));
                w.Write(m.Part);
                w.Write(Side);
                w.Write(m.Follow.Select(f => (byte)MathF.Round(f * 255)).ToArray());
                foreach (int i in m.Triangles) w.Write((ushort)i);
                w.Write(m.TriangleMaterial.Select(i => (byte)i).ToArray());
                V(m.LeftEye, Step);
                V(m.RightEye, Step);
                foreach (int d in Dots) w.Write((ushort)d);
                w.Write((byte)m.Shapes.Count);
                foreach (string name in m.Shapes.Keys)
                {
                    w.Write(name);
                    w.Write((ushort)m.Shapes[name].Points.Length);
                    foreach (int i in m.Shapes[name].Points) w.Write((ushort)i);
                    foreach (Vector3 v in m.Shapes[name].Moves) V(v, Fine);
                }
            }
            return s.ToArray();
        }
    }
}
