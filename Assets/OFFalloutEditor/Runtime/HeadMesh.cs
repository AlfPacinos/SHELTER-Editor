using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace OFFalloutEditor
{
    /// <summary>One change of the face: which points move, and how far when it is fully on.</summary>
    public sealed class HeadShape
    {
        public int[] Points;
        public Vector3[] Moves;
    }

    /// <summary>
    /// A head that can move its face. Its middle is the point between the eyes, it looks along +Z, +X is its own left, and one unit
    /// is the way from there down to the chin.
    /// </summary>
    public sealed class HeadMesh
    {
        /// <summary>What a point belongs to.</summary>
        public const byte Skin = 0, EyeLeft = 1, EyeRight = 2, Still = 3;

        public Vector3[] Points, Normals;
        public Vector2[] Uvs;
        public Vector4[] Tints;
        public int[] Triangles, TriangleMaterial;
        /// <summary>The triangles that belong inside the mouth; see HeadInside. Those after its end do not.</summary>
        public bool[] Inside = new bool[0];
        public List<ModelMaterial> Materials = new List<ModelMaterial>();
        public byte[] Part;
        /// <summary>1 above the line between the lips, 2 below it: the lips touch, but do not hang together. Null: no lips.</summary>
        public byte[] Side;
        /// <summary>How much of a turn of the head each point follows: 0 on the shoulders, 1 on the head.</summary>
        public float[] Follow;
        public Vector3 Neck = new Vector3(0, -1.0f, -0.9f), LeftEye, RightEye;
        public readonly Dictionary<string, HeadShape> Shapes = new Dictionary<string, HeadShape>();
        private int[] same;
        private bool? balls;
        /// <summary>The eyes are parts of their own, which can turn.</summary>
        public bool HasEyes { get { return balls ?? (balls = Array.IndexOf(Part, EyeLeft) >= 0).Value; } }
        private Vector3[] restNormals;

        /// <summary>Points at one place are one point for the light, also where the picture on them has a seam.</summary>
        public int[] Joined()
        {
            if (same != null) return same;
            var first = new Dictionary<(int, int, int, int), int>();
            same = new int[Points.Length];
            for (int i = 0; i < same.Length; i++)
            {
                Vector3 p = Points[i] * 4000;
                var key = ((int)MathF.Round(p.X), (int)MathF.Round(p.Y), (int)MathF.Round(p.Z), Part[i] * 4 + (Side == null ? 0 : Side[i]));
                if (!first.TryGetValue(key, out int at)) first[key] = at = i;
                same[i] = at;
            }
            return same;
        }

        /// <summary>Does the slow part once, before several threads ask for it.</summary>
        public void Ready()
        {
            if (same == null || restNormals == null) Set(new HeadPose(), new Vector3[Points.Length], new Vector3[Points.Length]);
        }

        /// <summary>To be called when the points or triangles themselves were changed.</summary>
        public void Changed()
        {
            same = null;
            balls = null;
            restNormals = null;
        }

        private Vector3[] Smooth(Vector3[] p)
        {
            int[] one = Joined();
            var n = new Vector3[p.Length];
            for (int i = 0; i < Triangles.Length; i += 3)
            {
                int a = Triangles[i], b = Triangles[i + 1], c = Triangles[i + 2];
                Vector3 face = Vector3.Cross(p[b] - p[a], p[c] - p[a]);
                n[one[a]] += face;
                n[one[b]] += face;
                n[one[c]] += face;
            }
            for (int i = 0; i < n.Length; i++) if (one[i] != i) n[i] = n[one[i]];
            for (int i = 0; i < n.Length; i++) n[i] = n[i].LengthSquared() > 1e-20f ? Vector3.Normalize(n[i]) : Vector3.UnitZ;
            return n;
        }

        /// <summary>The points and their normals in this pose.</summary>
        public void Set(HeadPose pose, Vector3[] points, Vector3[] normals)
        {
            Array.Copy(Points, points, Points.Length);
            foreach (KeyValuePair<string, float> k in pose.Shapes)
            {
                if (k.Value == 0 || !Shapes.TryGetValue(k.Key, out HeadShape s)) continue;
                for (int i = 0; i < s.Points.Length; i++) points[s.Points[i]] += s.Moves[i] * k.Value;
            }
            if (restNormals == null) restNormals = Smooth(Points);
            Vector3[] now = Smooth(points);
            for (int i = 0; i < now.Length; i++)
            {
                Vector3 n = Normals[i] + (now[i] - restNormals[i]);
                normals[i] = n.LengthSquared() > 1e-8f ? Vector3.Normalize(n) : now[i];
            }
            Matrix4x4 look = Turned(pose.EyesAside, pose.EyesDown);
            Matrix4x4 turn = Turned(pose.Aside, pose.Down) * Matrix4x4.CreateRotationZ(pose.Tilt * MathF.PI / 180);
            for (int i = 0; i < points.Length; i++)
            {
                if (Part[i] == EyeLeft || Part[i] == EyeRight)
                {
                    Vector3 middle = Part[i] == EyeLeft ? LeftEye : RightEye;
                    points[i] = middle + Vector3.TransformNormal(points[i] - middle, look);
                    normals[i] = Vector3.TransformNormal(normals[i], look);
                }
                float f = Follow[i];
                if (f <= 0) continue;
                points[i] = Vector3.Lerp(points[i], Neck + Vector3.TransformNormal(points[i] - Neck, turn), f);
                normals[i] = Vector3.Lerp(normals[i], Vector3.TransformNormal(normals[i], turn), f);
            }
        }

        private static Matrix4x4 Turned(float aside, float down)
        {
            return Matrix4x4.CreateRotationX(down * MathF.PI / 180) * Matrix4x4.CreateRotationY(aside * MathF.PI / 180);
        }
    }

    /// <summary>A face at one moment. Degrees: aside to its own left, down, tilted to its own right.</summary>
    public sealed class HeadPose
    {
        public readonly Dictionary<string, float> Shapes = new Dictionary<string, float>();
        public float Aside, Down, Tilt, EyesAside, EyesDown;
    }
}
