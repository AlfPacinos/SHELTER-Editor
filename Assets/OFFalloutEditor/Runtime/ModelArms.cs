using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace OFFalloutEditor
{
    /// <summary>The weapons that come with the editor, as small coloured models. The right hand is at 0, the weapon points along +Z, its
    /// top is +Y, and lengths are parts of the body height.</summary>
    public sealed class ModelArms
    {
        private const uint Mark = 0x314D5241;
        /// <summary>Lengths are kept as whole steps of this size.</summary>
        private const float Step = 1f / 8000;
        private readonly Dictionary<char, ModelShape> shapes = new Dictionary<char, ModelShape>();

        public ModelShape Get(char weapon) { return shapes.TryGetValue(weapon, out ModelShape s) ? s : null; }

        /// <summary>Where the fire of a shot begins: the end of the barrel, or the back of a rocket launcher.</summary>
        public Vector3 Muzzle(char weapon)
        {
            ModelShape s = Get(weapon);
            if (s == null || weapon < 'h') return Vector3.Zero;
            float way = weapon == 'm' ? -1 : 1, end = float.MinValue;
            foreach (Vector3 p in s.Points) end = Math.Max(end, p.Z * way);
            Vector3 low = new Vector3(9), high = new Vector3(-9);
            foreach (Vector3 p in s.Points)
            {
                if (p.Z * way < end - 0.012f) continue;
                low = Vector3.Min(low, p);
                high = Vector3.Max(high, p);
            }
            return new Vector3((low.X + high.X) / 2, (low.Y + high.Y) / 2, end * way);
        }

        public static ModelArms Read(byte[] data)
        {
            var all = new ModelArms();
            using (var r = new BinaryReader(new MemoryStream(data)))
            {
                if (r.ReadUInt32() != Mark) throw new InvalidDataException("This is not a file of weapon models.");
                for (int n = r.ReadByte(); n > 0; n--)
                {
                    char letter = (char)r.ReadByte();
                    int points = r.ReadUInt16(), triangles = r.ReadUInt16();
                    var s = new ModelShape { Points = new Vector3[points], Normals = new Vector3[points], Tints = new Vector4[points],
                        Uvs = new Vector2[points],
                        Triangles = new int[triangles * 3], TriangleMaterial = new int[triangles], Materials = new[] { new ModelMaterial() } };
                    for (int i = 0; i < points; i++)
                    {
                        s.Points[i] = new Vector3(r.ReadInt16(), r.ReadInt16(), r.ReadInt16()) * Step;
                        s.Normals[i] = Vector3.Normalize(new Vector3(r.ReadSByte(), r.ReadSByte(), r.ReadSByte()));
                        s.Tints[i] = new Vector4(r.ReadByte() / 255f, r.ReadByte() / 255f, r.ReadByte() / 255f, 1);
                    }
                    for (int i = 0; i < s.Triangles.Length; i++) s.Triangles[i] = r.ReadUInt16();
                    all.shapes[letter] = s;
                }
            }
            return all;
        }
    }
}
