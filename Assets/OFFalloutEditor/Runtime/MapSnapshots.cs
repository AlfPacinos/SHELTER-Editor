using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Keeps named copies of a map, so the user can go back to a known good state later, also after a new start.</summary>
    public static class MapSnapshots
    {
        public sealed class Info
        {
            public string Name = "", MapName = "";
            public DateTime Created;
        }

        private const string CreatedFile = "created.txt";
        private const int MostLetters = 60;

        public static string Dir { get { return Path.Combine(Application.persistentDataPath, "Snapshots"); } }

        /// <summary>The newest first.</summary>
        public static List<Info> List(string dir)
        {
            var list = new List<Info>();
            if (!Directory.Exists(dir)) return list;
            foreach (string folder in Directory.GetDirectories(dir).Where(MapRecovery.Exists))
                try
                {
                    string[] lines = File.ReadAllLines(Path.Combine(folder, CreatedFile));
                    list.Add(new Info { Name = Path.GetFileName(folder), MapName = lines[1], Created = new DateTime(long.Parse(lines[0])) });
                }
                catch (Exception ex) { Debug.LogWarning("S.H.E.L.T.E.R.: a snapshot could not be read: " + ex.Message); }
            return list.OrderByDescending(i => i.Created).ToList();
        }

        /// <summary>A name that can be a folder and is not taken yet.</summary>
        private static string FreeName(string dir, string typed)
        {
            string name = new string((typed ?? "").Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray());
            // Windows drops dots and spaces at the end of a folder name.
            name = name.Substring(0, Math.Min(MostLetters, name.Length)).Trim(' ', '.');
            if (name.Length == 0) name = "Snapshot";
            string free = name;
            for (int n = 2; Directory.Exists(Path.Combine(dir, free)); n++) free = name + " " + n;
            return free;
        }

        /// <summary>Writes the copy and gives its name back, or null and the error.</summary>
        public static string Save(string dir, string typed, FalloutMap map, List<EdgeBlock> edges, string path, Func<int, int?> resolver, out string error)
        {
            string name = FreeName(dir, typed), folder = Path.Combine(dir, name);
            if (!MapRecovery.Save(folder, map, edges, path, resolver, out error)) return null;
            File.WriteAllText(Path.Combine(folder, CreatedFile), DateTime.Now.Ticks + "\n" + map.Name);
            return name;
        }

        public static void Delete(string dir, string name)
        {
            string folder = Path.Combine(dir, name);
            MapRecovery.Clear(folder);
            File.Delete(Path.Combine(folder, CreatedFile));
            // Only when it is empty: a file of somebody else stays.
            if (!Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder);
        }
    }
}
