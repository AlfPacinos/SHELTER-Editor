using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using System.Text;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// Keeps what the editor learns from the game's maps in a file on disk: streets, road edges, ruins, caves,
    /// building styles, ground and encounter pieces. The next start reads the file instead of the maps.
    /// A change in the game folder or a mod makes a new key. A type that cannot be kept is left out: the editor learns it again.
    /// </summary>
    /// <summary>The house styles of the game, kept together so they can be cached as one value.</summary>
    public sealed class BuildingStyleCache
    {
        public List<BuildingTemplate> Styles = new List<BuildingTemplate>();
    }

    public static class LearnCache
    {
        private const int Format = 1;
        private const string Magic = "OFLC";
        private static readonly Dictionary<Type, FieldInfo[]> fieldCache = new Dictionary<Type, FieldInfo[]>();

        private static string Dir { get { return Path.Combine(Application.persistentDataPath, "Cache"); } }

        private static string PathOf(string area, string key) { return Path.Combine(Dir, "learn_" + area + "_" + key + ".bin"); }

        public static bool TryLoad<T>(string area, GameFileSystem vfs, out T value) where T : class
        {
            value = null;
            if (vfs == null) return false;
            try
            {
                string path = PathOf(area, vfs.Fingerprint());
                if (!File.Exists(path)) return false;
                using (var reader = new BinaryReader(File.OpenRead(path), Encoding.UTF8))
                {
                    if (reader.ReadString() != Magic || reader.ReadInt32() != Format || reader.ReadString() != FalloutMapPlayEditor.Version) return false;
                    value = new GraphReader(reader).Read() as T;
                    return value != null;
                }
            }
            catch (Exception)
            {
                value = null;
                return false;
            }
        }

        public static void Save(string area, GameFileSystem vfs, object value)
        {
            if (vfs == null || value == null) return;
            string path = PathOf(area, vfs.Fingerprint()), temp = path + ".tmp";
            try
            {
                Directory.CreateDirectory(Dir);
                using (var writer = new BinaryWriter(File.Create(temp), Encoding.UTF8))
                {
                    writer.Write(Magic);
                    writer.Write(Format);
                    writer.Write(FalloutMapPlayEditor.Version);
                    new GraphWriter(writer).Write(value);
                }
                if (File.Exists(path)) File.Delete(path);
                File.Move(temp, path);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("S.H.E.L.T.E.R.: could not keep the learned data (" + area + "): " + ex.Message);
                try { if (File.Exists(temp)) File.Delete(temp); }
                catch (Exception) { }
            }
        }

        // ---------- Fields ----------

        /// <summary>The fields written, in the same order for writing and reading. Runtime references are left out and attached again by the caller.</summary>
        private static FieldInfo[] FieldsOf(Type type)
        {
            lock (fieldCache)
            {
                if (fieldCache.TryGetValue(type, out FieldInfo[] cached)) return cached;
                var list = new List<FieldInfo>();
                for (Type c = type; c != null && c != typeof(object) && c != typeof(ValueType); c = c.BaseType)
                    foreach (FieldInfo f in c.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly).OrderBy(f => f.MetadataToken))
                    {
                        if (LeftOut(c, f)) continue;
                        if (Impossible(f.FieldType)) throw new NotSupportedException(type.Name + "." + f.Name + " has type " + f.FieldType.Name);
                        list.Add(f);
                    }
                FieldInfo[] result = list.ToArray();
                fieldCache[type] = result;
                return result;
            }
        }

        private static bool LeftOut(Type owner, FieldInfo f)
        {
            return (owner == typeof(CaveBrush) && f.Name == "Art")
                || (owner == typeof(EncounterKit) && (f.Name == "Db" || f.Name == "Art" || f.Name == "Library" || f.Name == "Pieces" || f.Name == "Streets"));
        }

        private static bool Impossible(Type t)
        {
            return t.IsPointer || t.IsByRef || t == typeof(IntPtr) || t == typeof(UIntPtr) || typeof(Delegate).IsAssignableFrom(t)
                || t == typeof(GameArt) || t == typeof(ProtoDatabase) || typeof(FalloutMapPlayEditor).IsAssignableFrom(t)
                || typeof(UnityEngine.Object).IsAssignableFrom(t) || typeof(Type).IsAssignableFrom(t);
        }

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

        private static object ConvertTo(Type field, object value)
        {
            if (value == null) return null;
            Type under = Nullable.GetUnderlyingType(field);
            if (under != null) return Activator.CreateInstance(field, new[] { ConvertTo(under, value) });
            if (field.IsEnum) return Enum.ToObject(field, value);
            if (field.IsInstanceOfType(value)) return value;
            if (field == typeof(object)) return value;
            return Convert.ChangeType(value, field);
        }

        private static bool IsPrimitive(Type t)
        {
            return t.IsPrimitive || t.IsEnum || t == typeof(decimal);
        }

        private static string TypeName(Type t)
        {
            return t.AssemblyQualifiedName;
        }

        private static Type ResolveType(string name)
        {
            Type t = Type.GetType(name, false);
            if (t == null) throw new InvalidDataException("A type in the learned data is not known: " + name);
            return t;
        }

        private sealed class ReferenceComparer : IEqualityComparer<object>
        {
            public static readonly ReferenceComparer Instance = new ReferenceComparer();
            public new bool Equals(object a, object b) { return ReferenceEquals(a, b); }
            public int GetHashCode(object o) { return RuntimeHelpers.GetHashCode(o); }
        }
    }
}
