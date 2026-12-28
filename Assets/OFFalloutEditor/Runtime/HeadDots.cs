using System.Numerics;

namespace OFFalloutEditor
{
    /// <summary>The places of a face that a person can set by hand. Those of its left side come first, then their twins.</summary>
    public static class HeadDots
    {
        public const int EyeIn = 0, EyeOut = 1, EyeTop = 2, EyeLow = 3, Brow = 4, MouthEnd = 5, Jaw = 6, Sides = 7;
        public const int Top = 14, Nose = 15, LipTop = 16, Mouth = 17, LipLow = 18, Chin = 19, Count = 20;

        /// <summary>The same place on the other side, or the dot itself.</summary>
        public static int Twin(int dot) { return dot >= 2 * Sides ? dot : dot >= Sides ? dot - Sides : dot + Sides; }

        public static string Name(int dot)
        {
            if (dot >= 2 * Sides) return new[] { "Top of the head", "Tip of the nose", "Upper lip", "Between the lips", "Lower lip", "Chin" }[dot - 2 * Sides];
            return new[] { "Eye, at the nose", "Eye, outer end", "Upper eyelid", "Lower eyelid", "Eyebrow", "End of the mouth", "Jaw" }[dot % Sides]
                + (dot < Sides ? ", its left" : ", its right");
        }
    }

    /// <summary>The free face all others are compared with: its shapes, and where its dots are.</summary>
    public sealed partial class HeadTemplate
    {
        /// <summary>The materials of the face, in this order.</summary>
        public const int SkinMaterial = 0, MouthMaterial = 1, TeethMaterial = 2, TongueMaterial = 3, EyeMaterial = 4;

        public HeadMesh Mesh;
        /// <summary>The point of the face at each dot.</summary>
        public int[] Dots = new int[HeadDots.Count];
        /// <summary>1 on the upper lip and what hangs on it, 2 on the lower one, 0 elsewhere.</summary>
        public byte[] Side;
        private byte[] materials;

        public int MaterialOf(int point)
        {
            if (materials == null)
            {
                materials = new byte[Mesh.Points.Length];
                // The skin comes last, so that a point of the lips belongs to it.
                for (int m = EyeMaterial; m >= 0; m--)
                    for (int i = 0; i < Mesh.Triangles.Length; i++) if (Mesh.TriangleMaterial[i / 3] == m) materials[Mesh.Triangles[i]] = (byte)m;
            }
            return materials[point];
        }

        /// <summary>The part of the skin that looks like a face on every model: not the ears, the back of the head or the neck.</summary>
        public bool IsFace(int point)
        {
            Vector3 p = Mesh.Points[point];
            return MaterialOf(point) == SkinMaterial && Mesh.Part[point] == HeadMesh.Skin && p.Z > -0.45f && p.Y > -1.12f && p.Y < 0.75f;
        }
    }
}
