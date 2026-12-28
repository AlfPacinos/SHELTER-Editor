using System;
using System.IO;

namespace OFFalloutEditor
{
    /// <summary>
    /// Unpacks models that were made smaller with "meshopt", as many model sites do. Written from the open description of the
    /// format, EXT_meshopt_compression: points as differences between neighbours, triangles by the edges they share.
    /// </summary>
    public static class ModelUnpack
    {
        private const string Damaged = "The packed data of this model is damaged.";

        private static ModelJson Packed(ModelJson view)
        {
            ModelJson packed = view["extensions"]["EXT_meshopt_compression"];
            return packed.Exists ? packed : view["extensions"]["KHR_meshopt_compression"];
        }

        /// <summary>How many bytes View has to read or make, as the file says it.</summary>
        public static long Size(ModelJson view)
        {
            ModelJson packed = Packed(view);
            long size = packed.Exists ? (long)packed["count"].Int() * packed["byteStride"].Int() : view["byteLength"].Int();
            return size < 0 || size > ModelFile.MaxBytes ? 0 : size;
        }

        /// <summary>The bytes of one part of the file, unpacked when it is packed. Null when it lies outside the file.</summary>
        public static byte[] View(ModelJson view, byte[] body)
        {
            ModelJson packed = Packed(view);
            ModelJson from = packed.Exists ? packed : view;
            int start = from["byteOffset"].Int(), size = from["byteLength"].Int();
            if (!view.Exists || from["buffer"].Int() != 0 || start < 0 || size < 0 || (long)start + size > body.Length) return null;
            var bytes = new byte[size];
            Array.Copy(body, start, bytes, 0, size);
            if (!packed.Exists) return bytes;
            int count = packed["count"].Int(), step = packed["byteStride"].Int();
            if (count < 0 || step < 1 || step > 256 || (long)count * step > ModelFile.MaxBytes) throw new InvalidDataException(Damaged);
            try
            {
                switch (packed["mode"].Text())
                {
                    case "ATTRIBUTES": return Filter(Points(bytes, count, step), count, step, packed["filter"].Text());
                    case "TRIANGLES": return Triangles(bytes, count, step);
                    case "INDICES": return Order(bytes, count, step);
                    default: throw new InvalidDataException(Damaged);
                }
            }
            catch (Exception e) when (e is IndexOutOfRangeException || e is ArgumentException) { throw new InvalidDataException(Damaged); }
        }

        private static byte[] Points(byte[] d, int count, int step)
        {
            if (d[0] != 0xA0) throw new InvalidDataException("This model is packed in a newer way than the editor knows. Export it without compression.");
            var o = new byte[count * step];
            var last = new byte[step];
            Array.Copy(d, d.Length - step, last, 0, step);
            int block = Math.Min(256, 8192 / step & ~15), at = 1;
            var bytes = new byte[256];
            for (int first = 0; first < count; first += block)
            {
                int n = Math.Min(block, count - first), groups = (n + 15) / 16;
                for (int k = 0; k < step; k++)
                {
                    int head = at;
                    at += (groups + 3) / 4;
                    for (int g = 0; g < groups; g++) Group(d, ref at, d[head + g / 4] >> g % 4 * 2 & 3, bytes, g * 16);
                    for (int i = 0; i < n; i++)
                    {
                        int v = bytes[i];
                        last[k] = o[(first + i) * step + k] = (byte)(last[k] + (v >> 1 ^ -(v & 1)));
                    }
                }
            }
            return o;
        }

        /// <summary>Sixteen bytes, written with none, two, four or eight bits each. The largest small value means: a whole byte follows.</summary>
        private static void Group(byte[] d, ref int at, int mode, byte[] to, int o)
        {
            if (mode == 0) { Array.Clear(to, o, 16); return; }
            if (mode == 3)
            {
                Array.Copy(d, at, to, o, 16);
                at += 16;
                return;
            }
            int bits = mode * 2, most = (1 << bits) - 1, each = 8 / bits, start = at;
            at += 16 / each;
            for (int i = 0; i < 16; i++)
            {
                int v = d[start + i / each] >> 8 - bits - i % each * bits & most;
                to[o + i] = v == most ? d[at++] : (byte)v;
            }
        }

        private static int Number(byte[] d, ref int at)
        {
            int v = 0;
            for (int shift = 0; shift < 35; shift += 7)
            {
                byte b = d[at++];
                v |= (b & 127) << shift;
                if (b < 128) break;
            }
            return v;
        }

        private static int Signed(int v) { return (int)((uint)v >> 1) ^ -(v & 1); }

        private static void Put(byte[] o, int i, int step, int v)
        {
            for (int k = 0; k < step; k++) o[i * step + k] = (byte)(v >> k * 8);
        }

        private static byte[] Order(byte[] d, int count, int step)
        {
            if ((d[0] & 0xF0) != 0xD0) throw new InvalidDataException(Damaged);
            var o = new byte[count * step];
            var last = new int[2];
            int at = 1;
            for (int i = 0; i < count; i++)
            {
                int v = Number(d, ref at), which = v & 1;
                last[which] += Signed((int)((uint)v >> 1));
                Put(o, i, step, last[which]);
            }
            return o;
        }

        private static byte[] Triangles(byte[] d, int count, int step)
        {
            if ((d[0] & 0xF0) != 0xE0 || (d[0] & 15) > 1) throw new InvalidDataException(Damaged);
            var o = new byte[count * step];
            var edges = new int[16, 2];
            var points = new int[16];
            int edge = 0, point = 0, next = 0, last = 0, code = 1, at = 1 + count / 3, table = d.Length - 16, near = (d[0] & 15) >= 1 ? 13 : 15;
            void Edge(int a, int b) { edges[edge, 0] = a; edges[edge, 1] = b; edge = edge + 1 & 15; }
            void Point(int v) { points[point] = v; point = point + 1 & 15; }
            for (int i = 0; i < count; i += 3)
            {
                int kind = d[code++], a, b, c;
                if (kind < 0xF0)
                {
                    int e = edge - 1 - (kind >> 4) & 15, f = kind & 15;
                    a = edges[e, 0];
                    b = edges[e, 1];
                    if (f == 0) c = next++;
                    else if (f < near) c = points[point - 1 - f & 15];
                    else c = last = f != 15 ? last + (f - (f ^ 3)) : last + Signed(Number(d, ref at));
                    if (f == 0 || f >= near) Point(c);
                    Edge(c, b);
                    Edge(a, c);
                }
                else
                {
                    bool fixedCode = kind < 0xFE;
                    int more = fixedCode ? d[table + (kind & 15)] : d[at++], fa = kind == 0xFF ? 15 : 0, fb = more >> 4, fc = more & 15;
                    if (!fixedCode && more == 0) next = 0;
                    a = fa == 0 ? next++ : 0;
                    b = fb == 0 ? next++ : points[point - fb & 15];
                    c = fc == 0 ? next++ : points[point - fc & 15];
                    if (!fixedCode)
                    {
                        if (fa == 15) last = a = last + Signed(Number(d, ref at));
                        if (fb == 15) last = b = last + Signed(Number(d, ref at));
                        if (fc == 15) last = c = last + Signed(Number(d, ref at));
                    }
                    Point(a);
                    if (fb == 0 || !fixedCode && fb == 15) Point(b);
                    if (fc == 0 || !fixedCode && fc == 15) Point(c);
                    Edge(b, a);
                    Edge(c, b);
                    Edge(a, c);
                }
                Put(o, i, step, a);
                Put(o, i + 1, step, b);
                Put(o, i + 2, step, c);
            }
            return o;
        }

        private static byte[] Filter(byte[] o, int count, int step, string filter)
        {
            if (filter == "EXPONENTIAL")
                for (int i = 0; i + 4 <= o.Length; i += 4)
                {
                    int v = BitConverter.ToInt32(o, i);
                    BitConverter.GetBytes((float)((v << 8 >> 8) * Math.Pow(2, v >> 24))).CopyTo(o, i);
                }
            else if (filter == "QUATERNION")
                for (int i = 0; i < count; i++) Turn(o, i * step);
            else if (filter == "OCTAHEDRAL")
                for (int i = 0; i < count; i++) Way(o, i * step, step == 8 ? 2 : 1);
            return o;
        }

        private static int Short(byte[] o, int at, int size) { return size == 1 ? (sbyte)o[at] : BitConverter.ToInt16(o, at); }

        private static void Whole(byte[] o, int at, int size, double v)
        {
            int n = (int)Math.Round(v * (size == 1 ? 127 : 32767), MidpointRounding.AwayFromZero);
            o[at] = (byte)n;
            if (size == 2) o[at + 1] = (byte)(n >> 8);
        }

        /// <summary>A turn is kept as its three smaller parts; the largest follows from them.</summary>
        private static void Turn(byte[] o, int at)
        {
            int w = Short(o, at + 6, 2), largest = w & 3;
            double scale = 1 / Math.Sqrt(2) / (w | 3), x = Short(o, at, 2) * scale, y = Short(o, at + 2, 2) * scale, z = Short(o, at + 4, 2) * scale;
            double rest = Math.Sqrt(Math.Max(0, 1 - x * x - y * y - z * z));
            Whole(o, at + (largest + 1 & 3) * 2, 2, x);
            Whole(o, at + (largest + 2 & 3) * 2, 2, y);
            Whole(o, at + (largest + 3 & 3) * 2, 2, z);
            Whole(o, at + largest * 2, 2, rest);
        }

        /// <summary>A direction folded onto a square.</summary>
        private static void Way(byte[] o, int at, int size)
        {
            double x = Short(o, at, size), y = Short(o, at + size, size), z = Short(o, at + 2 * size, size) - Math.Abs(x) - Math.Abs(y), t = Math.Min(0, z);
            x += x >= 0 ? t : -t;
            y += y >= 0 ? t : -t;
            double length = Math.Max(1e-9, Math.Sqrt(x * x + y * y + z * z));
            Whole(o, at, size, x / length);
            Whole(o, at + size, size, y / length);
            Whole(o, at + 2 * size, size, z / length);
        }
    }
}
