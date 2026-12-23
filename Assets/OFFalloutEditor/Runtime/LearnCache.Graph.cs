using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;

namespace OFFalloutEditor
{
    /// <summary>Learned data as a file: every object once, the next time only its number.</summary>
    public static partial class LearnCache
    {
        // ---------- Writing ----------

        private sealed class GraphWriter
        {
            private readonly BinaryWriter w;
            private readonly Dictionary<Type, int> typeIds = new Dictionary<Type, int>();
            private readonly Dictionary<object, int> refs = new Dictionary<object, int>(ReferenceComparer.Instance);
            private int nextRef = 1;

            public GraphWriter(BinaryWriter writer) { w = writer; }

            public void Write(object value)
            {
                if (value == null) { w.Write((byte)0); return; }
                Type t = value.GetType();
                if (t == typeof(string)) { w.Write((byte)1); w.Write((string)value); return; }
                if (IsPrimitive(t)) { w.Write((byte)2); WritePrimitive(value, t); return; }
                bool track = !t.IsValueType;
                if (track && refs.TryGetValue(value, out int seen)) { w.Write((byte)4); w.Write(seen); return; }
                if (typeIds.TryGetValue(t, out int id)) { w.Write((byte)3); w.Write(id); }
                else
                {
                    id = typeIds.Count;
                    typeIds[t] = id;
                    w.Write((byte)5);
                    w.Write(TypeName(t));
                }
                if (track) refs[value] = nextRef++;
                WriteContent(t, value);
            }

            private void WriteContent(Type t, object value)
            {
                if (t.IsArray)
                {
                    if (t.GetArrayRank() != 1) throw new NotSupportedException("Only rows of values are kept: " + t.Name);
                    var a = (Array)value;
                    w.Write(a.Length);
                    foreach (object item in a) Write(item);
                    return;
                }
                if (t.IsGenericType)
                {
                    Type def = t.GetGenericTypeDefinition();
                    if (def == typeof(List<>))
                    {
                        var list = (IList)value;
                        w.Write(list.Count);
                        foreach (object item in list) Write(item);
                        return;
                    }
                    if (def == typeof(Dictionary<,>))
                    {
                        var dict = (IDictionary)value;
                        w.Write(dict.Count);
                        foreach (DictionaryEntry pair in dict) { Write(pair.Key); Write(pair.Value); }
                        return;
                    }
                    if (def == typeof(HashSet<>) || def == typeof(SortedSet<>))
                    {
                        int count = 0;
                        foreach (object item in (IEnumerable)value) { count++; }
                        w.Write(count);
                        foreach (object item in (IEnumerable)value) Write(item);
                        return;
                    }
                }
                foreach (FieldInfo f in FieldsOf(t)) Write(f.GetValue(value));
            }

            private void WritePrimitive(object value, Type t)
            {
                if (t.IsEnum) value = Convert.ChangeType(value, Enum.GetUnderlyingType(t));
                Type c = value.GetType();
                if (c == typeof(bool)) { w.Write((byte)10); w.Write((bool)value); }
                else if (c == typeof(byte)) { w.Write((byte)11); w.Write((byte)value); }
                else if (c == typeof(sbyte)) { w.Write((byte)12); w.Write((sbyte)value); }
                else if (c == typeof(short)) { w.Write((byte)13); w.Write((short)value); }
                else if (c == typeof(ushort)) { w.Write((byte)14); w.Write((ushort)value); }
                else if (c == typeof(int)) { w.Write((byte)15); w.Write((int)value); }
                else if (c == typeof(uint)) { w.Write((byte)16); w.Write((uint)value); }
                else if (c == typeof(long)) { w.Write((byte)17); w.Write((long)value); }
                else if (c == typeof(ulong)) { w.Write((byte)18); w.Write((ulong)value); }
                else if (c == typeof(float)) { w.Write((byte)19); w.Write((float)value); }
                else if (c == typeof(double)) { w.Write((byte)20); w.Write((double)value); }
                else if (c == typeof(char)) { w.Write((byte)21); w.Write((char)value); }
                else throw new NotSupportedException("A value of type " + c.Name + " cannot be kept.");
            }
        }

        // ---------- Reading ----------

        private sealed class GraphReader
        {
            private readonly BinaryReader r;
            private readonly List<Type> types = new List<Type>();
            private readonly List<object> objects = new List<object> { null };

            public GraphReader(BinaryReader reader) { r = reader; }

            public object Read()
            {
                byte marker = r.ReadByte();
                switch (marker)
                {
                    case 0: return null;
                    case 1: return r.ReadString();
                    case 2: return ReadPrimitive();
                    case 4: return objects[r.ReadInt32()];
                    case 3: return ReadContent(types[r.ReadInt32()], objects.Count);
                    case 5:
                        Type made = ResolveType(r.ReadString());
                        types.Add(made);
                        return ReadContent(made, objects.Count);
                    default: throw new InvalidDataException("Unknown mark " + marker + " in the learned data.");
                }
            }

            private object ReadContent(Type t, int id)
            {
                bool track = !t.IsValueType;
                if (t == typeof(string) || IsPrimitive(t)) throw new InvalidDataException("A plain value was kept as an object.");
                object value;
                if (t.IsArray)
                {
                    if (t.GetArrayRank() != 1) throw new NotSupportedException("Only rows of values are kept: " + t.Name);
                    Type element = t.GetElementType();
                    int count = r.ReadInt32();
                    Array array = Array.CreateInstance(element, count);
                    if (track) { objects.Add(array); }
                    for (int i = 0; i < count; i++) array.SetValue(ConvertTo(element, Read()), i);
                    return array;
                }
                if (t.IsGenericType)
                {
                    Type def = t.GetGenericTypeDefinition();
                    if (def == typeof(List<>))
                    {
                        var list = (IList)Activator.CreateInstance(t);
                        if (track) { objects.Add(list); }
                        int count = r.ReadInt32();
                        for (int i = 0; i < count; i++) list.Add(Read());
                        return list;
                    }
                    if (def == typeof(Dictionary<,>))
                    {
                        var dict = (IDictionary)Activator.CreateInstance(t);
                        if (track) { objects.Add(dict); }
                        int count = r.ReadInt32();
                        for (int i = 0; i < count; i++) { object k = Read(); object v = Read(); dict.Add(k, v); }
                        return dict;
                    }
                    if (def == typeof(HashSet<>) || def == typeof(SortedSet<>))
                    {
                        object set = Activator.CreateInstance(t);
                        if (track) { objects.Add(set); }
                        MethodInfo add = t.GetMethod("Add", new[] { t.GetGenericArguments()[0] });
                        int count = r.ReadInt32();
                        for (int i = 0; i < count; i++) add.Invoke(set, new[] { Read() });
                        return set;
                    }
                }
                value = t.IsValueType ? Activator.CreateInstance(t) : FormatterServices.GetUninitializedObject(t);
                if (track) { objects.Add(value); }
                foreach (FieldInfo f in FieldsOf(t))
                {
                    object read = Read();
                    f.SetValue(value, ConvertTo(f.FieldType, read));
                }
                return value;
            }

            private object ReadPrimitive()
            {
                byte code = r.ReadByte();
                switch (code)
                {
                    case 10: return r.ReadBoolean();
                    case 11: return r.ReadByte();
                    case 12: return r.ReadSByte();
                    case 13: return r.ReadInt16();
                    case 14: return r.ReadUInt16();
                    case 15: return r.ReadInt32();
                    case 16: return r.ReadUInt32();
                    case 17: return r.ReadInt64();
                    case 18: return r.ReadUInt64();
                    case 19: return r.ReadSingle();
                    case 20: return r.ReadDouble();
                    case 21: return r.ReadChar();
                    default: throw new InvalidDataException("Unknown plain value " + code + " in the learned data.");
                }
            }
        }

    }
}
