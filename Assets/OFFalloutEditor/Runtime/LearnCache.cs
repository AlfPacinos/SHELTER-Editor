using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// Keeps what the editor learns from the game's maps in a file on disk: streets, road edges, ruins, caves,
    /// building styles, ground and encounter pieces. The next start reads the file instead of the maps.
    /// A change in the game folder or a mod makes a new key. A type that cannot be kept is left out: the editor learns it again.
    /// </summary>
    public static partial class LearnCache
    {
        private const int Format = 1;
        /// <summary>One set takes about 45 MB, and every save into the game folder makes a new one.</summary>
        private const int KeepFiles = 2;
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
                Prune(area);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("S.H.E.L.T.E.R.: could not keep the learned data (" + area + "): " + ex.Message);
                try { if (File.Exists(temp)) File.Delete(temp); }
                catch (Exception ex2) { Debug.LogWarning(ex2.Message); }
            }
        }

        /// <summary>Keeps only the newest files of an area.</summary>
        private static void Prune(string area)
        {
            foreach (string old in Directory.GetFiles(Dir, "learn_" + area + "_*.bin").OrderByDescending(f => File.GetLastWriteTimeUtc(f)).Skip(KeepFiles))
                try { File.Delete(old); } catch (Exception ex) { Debug.LogWarning(ex.Message); }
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

    /// <summary>The house styles of the game, kept together so they can be cached as one value.</summary>
    public sealed class BuildingStyleCache
    {
        public List<BuildingTemplate> Styles = new List<BuildingTemplate>();
    }
}
