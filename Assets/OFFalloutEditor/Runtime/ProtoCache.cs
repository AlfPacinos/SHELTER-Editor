using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// Remembers the prototypes read from a game folder in a file on disk, so the next start reads them in one go
    /// instead of opening and parsing every prototype again. A change in the game folder or a mod makes a new key.
    /// </summary>
    public static class ProtoCache
    {
        /// <summary>Change when ProtoInfo or the prototype reader changes.</summary>
        private const int Format = 2;
        private const int Most = 40000, EndMark = 0x5E11, KeepFiles = 6;

        private static string Dir { get { return Path.Combine(Application.persistentDataPath, "Cache"); } }

        private static string PathOf(string key) { return Path.Combine(Dir, "protos_" + key + ".bin"); }

        /// <summary>Reads the cache of this game folder, without the caller making the key.</summary>
        public static bool TryLoad(GameFileSystem vfs, out ProtoDatabase db) { return TryLoad(vfs.Fingerprint(), out db); }

        public static bool TryLoad(string key, out ProtoDatabase db)
        {
            db = null;
            try
            {
                string path = PathOf(key);
                if (!File.Exists(path)) return false;
                using (var reader = new BinaryReader(File.OpenRead(path), Encoding.UTF8))
                {
                    if (reader.ReadInt32() != Format || reader.ReadString() != FalloutMapPlayEditor.Version) return false;
                    var loaded = new ProtoDatabase();
                    loaded.LoadedFileCount = reader.ReadInt32();
                    loaded.MissingFileCount = reader.ReadInt32();
                    int scripts = reader.ReadInt32();
                    if (scripts < 0 || scripts > Most) return false;
                    loaded.ScriptNames = new string[scripts];
                    for (int i = 0; i < scripts; i++) loaded.ScriptNames[i] = reader.ReadString();
                    int tiles = reader.ReadInt32();
                    if (tiles < 0 || tiles > Most) return false;
                    loaded.TileNames = new string[tiles];
                    for (int i = 0; i < tiles; i++) loaded.TileNames[i] = reader.ReadString();
                    int count = reader.ReadInt32();
                    if (count < 0 || count > Most) return false;
                    for (int i = 0; i < count; i++)
                    {
                        ProtoInfo p = Read(reader);
                        loaded.ByPid[p.Pid] = p;
                        loaded.Catalog.Add(p);
                    }
                    if (reader.ReadInt32() != EndMark) return false;
                    db = loaded;
                    return true;
                }
            }
            catch (Exception)
            {
                db = null;
                return false;
            }
        }

        /// <summary>Keeps the database for this game folder, without the caller making the key.</summary>
        public static void Save(GameFileSystem vfs, ProtoDatabase db) { Save(vfs.Fingerprint(), db); }

        public static void Save(string key, ProtoDatabase db)
        {
            try
            {
                Directory.CreateDirectory(Dir);
                string path = PathOf(key), temp = path + ".tmp";
                using (var writer = new BinaryWriter(File.Create(temp), Encoding.UTF8))
                {
                    writer.Write(Format);
                    writer.Write(FalloutMapPlayEditor.Version);
                    writer.Write(db.LoadedFileCount);
                    writer.Write(db.MissingFileCount);
                    writer.Write(db.ScriptNames.Length);
                    foreach (string s in db.ScriptNames) writer.Write(s ?? "");
                    writer.Write(db.TileNames.Length);
                    foreach (string s in db.TileNames) writer.Write(s ?? "");
                    writer.Write(db.Catalog.Count);
                    foreach (ProtoInfo p in db.Catalog) Write(writer, p);
                    writer.Write(EndMark);
                }
                if (File.Exists(path)) File.Delete(path);
                File.Move(temp, path);
                Prune();
            }
            catch (Exception ex) { Debug.LogWarning("S.H.E.L.T.E.R.: could not keep the prototype cache: " + ex.Message); }
        }

        /// <summary>Keeps only the newest few cache files, for other game folders or older mod sets.</summary>
        private static void Prune()
        {
            var files = new List<string>(Directory.GetFiles(Dir, "protos_*.bin"));
            if (files.Count <= KeepFiles) return;
            files.Sort((a, b) => File.GetLastWriteTimeUtc(a).CompareTo(File.GetLastWriteTimeUtc(b)));
            for (int i = 0; i < files.Count - KeepFiles; i++)
                try { File.Delete(files[i]); } catch (Exception ex) { Debug.LogWarning(ex.Message); }
        }

        private static void Write(BinaryWriter w, ProtoInfo p)
        {
            w.Write(p.Pid); w.Write(p.FilePid); w.Write(p.MessageId); w.Write(p.Fid); w.Write(p.Flags); w.Write(p.Sid);
            w.Write(p.Subtype.HasValue);
            if (p.Subtype.HasValue) w.Write(p.Subtype.Value);
            w.Write(p.Name ?? ""); w.Write(p.Description ?? ""); w.Write(p.FileName ?? ""); w.Write(p.TypeName ?? ""); w.Write(p.SubtypeName ?? "");
            w.Write(p.LightDistance); w.Write(p.LightIntensity); w.Write(p.MaxHp); w.Write(p.MaxAp); w.Write(p.AiPacket); w.Write(p.Team);
            w.Write(p.AmmoTypePid); w.Write(p.AmmoCapacity); w.Write(p.Quantity); w.Write(p.Charges);
            w.Write(p.Weight); w.Write(p.Cost); w.Write(p.Size); w.Write(p.Capacity);
            w.Write(p.WeaponLook); w.Write(p.KeyCode); w.Write(p.OpenFlags); w.Write(p.DestBuiltTile); w.Write(p.DestMap);
        }

        private static ProtoInfo Read(BinaryReader r)
        {
            var p = new ProtoInfo();
            p.Pid = r.ReadInt32(); p.FilePid = r.ReadInt32(); p.MessageId = r.ReadInt32(); p.Fid = r.ReadInt32(); p.Flags = r.ReadInt32(); p.Sid = r.ReadInt32();
            if (r.ReadBoolean()) p.Subtype = r.ReadInt32();
            p.Name = r.ReadString(); p.Description = r.ReadString(); p.FileName = r.ReadString(); p.TypeName = r.ReadString(); p.SubtypeName = r.ReadString();
            p.LightDistance = r.ReadInt32(); p.LightIntensity = r.ReadInt32(); p.MaxHp = r.ReadInt32(); p.MaxAp = r.ReadInt32(); p.AiPacket = r.ReadInt32(); p.Team = r.ReadInt32();
            p.AmmoTypePid = r.ReadInt32(); p.AmmoCapacity = r.ReadInt32(); p.Quantity = r.ReadInt32(); p.Charges = r.ReadInt32();
            p.Weight = r.ReadInt32(); p.Cost = r.ReadInt32(); p.Size = r.ReadInt32(); p.Capacity = r.ReadInt32();
            p.WeaponLook = r.ReadInt32(); p.KeyCode = r.ReadInt32(); p.OpenFlags = r.ReadInt32(); p.DestBuiltTile = r.ReadInt32(); p.DestMap = r.ReadInt32();
            return p;
        }
    }
}
