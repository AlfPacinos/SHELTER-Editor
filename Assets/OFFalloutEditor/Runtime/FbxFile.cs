using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>One entry of an .fbx file: a name, its values, and the entries inside it.</summary>
    public sealed class FbxNode
    {
        public string Name = "";
        public readonly List<object> Values = new List<object>();
        public readonly List<FbxNode> Inside = new List<FbxNode>();

        public FbxNode this[string name] { get { return Inside.Find(n => n.Name == name) ?? None; } }
        private static readonly FbxNode None = new FbxNode();
        public bool Exists { get { return this != None && Name.Length > 0; } }

        public string Text(int i = 0) { return i < Values.Count && Values[i] is string s ? s : ""; }
        public long Long(int i = 0) { return i < Values.Count && Values[i] is IConvertible c && !(c is string) ? Convert.ToInt64(c) : 0; }
        public double Double(int i = 0) { return i < Values.Count && Values[i] is IConvertible c && !(c is string) ? Convert.ToDouble(c) : 0; }
        public double[] Doubles() { return Values.Count > 0 && Values[0] is double[] d ? d : new double[0]; }
        public int[] Ints() { return Values.Count > 0 && Values[0] is int[] n ? n : new int[0]; }

        /// <summary>A setting from the list Properties70; its values begin at the fifth place.</summary>
        public FbxNode Setting(string name) { return this["Properties70"].Inside.Find(p => p.Text() == name) ?? None; }

        public System.Numerics.Vector3 Vector(string setting, float otherwise = 0)
        {
            FbxNode p = Setting(setting);
            return p.Values.Count < 7 ? new System.Numerics.Vector3(otherwise)
                : new System.Numerics.Vector3((float)p.Double(4), (float)p.Double(5), (float)p.Double(6));
        }
    }

    /// <summary>Reads the binary kind of .fbx, the one every 3D program writes today.</summary>
    public static class FbxFile
    {
        private const int Deepest = 60, MostNumbers = 60000000;
        private static readonly byte[] Mark = Encoding.ASCII.GetBytes("Kaydara FBX Binary");

        public static FbxNode Read(byte[] data)
        {
            if (data == null || data.Length < 40 || !data.Take(Mark.Length).SequenceEqual(Mark))
            {
                bool text = data != null && Encoding.ASCII.GetString(data, 0, Math.Min(data.Length, 400)).Contains("FBX");
                throw new InvalidDataException(text ? "This .fbx is written as text. Export it as a binary FBX, or as .glb." : "This is not an .fbx model.");
            }
            var all = new FbxNode { Name = "all" };
            bool wide = BitConverter.ToUInt32(data, 23) >= 7500;
            long at = 27;
            try
            {
                while (at < data.Length - 13)
                {
                    FbxNode n = One(data, ref at, wide, 0);
                    if (n == null) break;
                    all.Inside.Add(n);
                }
            }
            catch (Exception ex) when (ex is ArgumentException || ex is IndexOutOfRangeException || ex is OverflowException)
            {
                throw new InvalidDataException("The model file is damaged or cut off.");
            }
            return all;
        }

        private static FbxNode One(byte[] d, ref long at, bool wide, int depth)
        {
            if (depth > Deepest) throw new InvalidDataException("The model file is damaged.");
            int o = checked((int)at), step = wide ? 8 : 4;
            long end = wide ? BitConverter.ToInt64(d, o) : BitConverter.ToUInt32(d, o);
            long count = wide ? BitConverter.ToInt64(d, o + step) : BitConverter.ToUInt32(d, o + step);
            o += step * 3;
            int name = d[o++];
            if (end == 0) { at = o; return null; }
            if (end > d.Length || end <= at) throw new InvalidDataException("The model file is damaged or cut off.");
            var n = new FbxNode { Name = Encoding.ASCII.GetString(d, o, name) };
            o += name;
            for (long i = 0; i < count; i++) n.Values.Add(Value(d, ref o));
            for (long inner = o; inner < end;)
            {
                FbxNode child = One(d, ref inner, wide, depth + 1);
                if (child == null) break;
                n.Inside.Add(child);
            }
            at = end;
            return n;
        }

        private static object Value(byte[] d, ref int o)
        {
            char kind = (char)d[o++];
            int was = o;
            switch (kind)
            {
                case 'Y': o += 2; return BitConverter.ToInt16(d, was);
                case 'C': o += 1; return d[was] != 0;
                case 'I': o += 4; return BitConverter.ToInt32(d, was);
                case 'F': o += 4; return BitConverter.ToSingle(d, was);
                case 'D': o += 8; return BitConverter.ToDouble(d, was);
                case 'L': o += 8; return BitConverter.ToInt64(d, was);
                case 'S':
                case 'R':
                    int size = BitConverter.ToInt32(d, was);
                    if (size < 0 || was + 4L + size > d.Length) throw new InvalidDataException("The model file is damaged.");
                    o += 4 + size;
                    if (kind == 'S') return Encoding.UTF8.GetString(d, was + 4, size);
                    var raw = new byte[size];
                    Array.Copy(d, was + 4, raw, 0, size);
                    return raw;
                case 'f': return Many(d, ref o, 4, (b, i) => (double)BitConverter.ToSingle(b, i));
                case 'd': return Many(d, ref o, 8, BitConverter.ToDouble);
                case 'i': return Many(d, ref o, 4, BitConverter.ToInt32);
                case 'l': return Many(d, ref o, 8, BitConverter.ToInt64);
                case 'b': return Many(d, ref o, 1, (b, i) => (int)b[i]);
                default: throw new InvalidDataException("The model file is damaged.");
            }
        }

        private static T[] Many<T>(byte[] d, ref int o, int size, Func<byte[], int, T> one)
        {
            int count = BitConverter.ToInt32(d, o), packed = BitConverter.ToInt32(d, o + 4), length = BitConverter.ToInt32(d, o + 8);
            o += 12;
            if (count < 0 || count > MostNumbers || length < 0 || (long)o + length > d.Length) throw new InvalidDataException("The model file is damaged.");
            var raw = new byte[checked(count * size)];
            if (packed == 0) Array.Copy(d, o, raw, 0, Math.Min(length, raw.Length));
            // Two bytes of a zlib head come before the packed numbers.
            else using (var s = new DeflateStream(new MemoryStream(d, o + 2, Math.Max(0, length - 2)), CompressionMode.Decompress))
                for (int got = 0, n; got < raw.Length && (n = s.Read(raw, got, raw.Length - got)) > 0;) got += n;
            o += length;
            var all = new T[count];
            for (int i = 0; i < count; i++) all[i] = one(raw, i * size);
            return all;
        }
    }
}
