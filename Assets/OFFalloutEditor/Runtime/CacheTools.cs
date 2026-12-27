using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Shows and clears the cache files the editor keeps for prototypes and learned map data.</summary>
    public static class CacheTools
    {
        public sealed class Info
        {
            public string Name = "";
            public long Bytes;
            public string Kind = "";
            public string Age = "";
        }

        public static string Dir { get { return Path.Combine(Application.persistentDataPath, "Cache"); } }

        public static List<Info> List()
        {
            var list = new List<Info>();
            try
            {
                if (!Directory.Exists(Dir)) return list;
                foreach (string path in Directory.GetFiles(Dir))
                {
                    var fi = new FileInfo(path);
                    string name = fi.Name;
                    if (!(name.StartsWith("protos_", StringComparison.Ordinal) || name.StartsWith("learn_", StringComparison.Ordinal))) continue;
                    if (!(name.EndsWith(".bin", StringComparison.Ordinal) || name.EndsWith(".tmp", StringComparison.Ordinal))) continue;
                    string kind = name.StartsWith("protos_", StringComparison.Ordinal) ? "Prototypes" : "Learned map data";
                    list.Add(new Info { Name = name, Bytes = fi.Length, Kind = kind, Age = fi.LastWriteTime.ToString("yyyy-MM-dd HH:mm") });
                }
            }
            catch (Exception ex) { Debug.LogWarning(ex.Message); }
            return list.OrderByDescending(i => i.Bytes).ToList();
        }

        public static long TotalBytes() { return List().Sum(i => i.Bytes); }

        public static string SizeText(long bytes)
        {
            if (bytes >= 1024L * 1024L) return (bytes / (1024f * 1024f)).ToString("0.0", CultureInfo.InvariantCulture) + " MB";
            if (bytes >= 1024L) return (bytes / 1024f).ToString("0", CultureInfo.InvariantCulture) + " KB";
            return bytes + " bytes";
        }

        /// <summary>Deletes all cache files. The next start reads prototypes and learns map data again.</summary>
        public static int Clear()
        {
            int n = 0;
            try
            {
                if (!Directory.Exists(Dir)) return 0;
                foreach (string path in Directory.GetFiles(Dir, "protos_*.bin").Concat(Directory.GetFiles(Dir, "learn_*.bin")).Concat(Directory.GetFiles(Dir, "*.tmp")))
                    try { File.Delete(path); n++; }
                    catch (Exception ex) { Debug.LogWarning(ex.Message); }
            }
            catch (Exception ex) { Debug.LogWarning(ex.Message); }
            return n;
        }
    }
}
