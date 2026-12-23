using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    public sealed class ProtoInfo
    {
        /// <summary>Type and list line, as the game counts. FilePid is the number written in the file, which is wrong in some mods.</summary>
        public int Pid, FilePid;
        public int MessageId;
        public int Fid;
        public int Flags;
        public int Sid = -1;
        public int? Subtype;
        public string Name = "", Description = "";
        public string FileName = "";
        public string TypeName = "";
        public string SubtypeName = "";

        public int LightDistance;
        public int LightIntensity;
        public int MaxHp;
        public int MaxAp;
        public int AiPacket;
        public int Team;
        public int AmmoTypePid;
        public int AmmoCapacity;
        /// <summary>Weapons: which of the critter's pictures shows it in the hand, 0 for none.</summary>
        public int WeaponLook;
        public int Quantity;
        public int Charges;
        /// <summary>Items: weight in pounds, base price, volume; containers: how much volume they hold.</summary>
        public int Weight, Cost, Size, Capacity;
        public int KeyCode;
        public int OpenFlags;
        public int DestBuiltTile;
        public int DestMap;

        public string DisplayLabel
        {
            get
            {
                string kind = string.IsNullOrEmpty(SubtypeName) ? TypeName : SubtypeName;
                return (string.IsNullOrEmpty(Name) ? FileName : Name) + "  [" + kind + ", 0x" + ((uint)Pid).ToString("X8") + "]";
            }
        }
    }

    public sealed class ProtoDatabase
    {
        public readonly Dictionary<int, ProtoInfo> ByPid = new Dictionary<int, ProtoInfo>();
        public readonly List<ProtoInfo> Catalog = new List<ProtoInfo>();
        public string[] ScriptNames = new string[0];
        public string[] TileNames = new string[0];
        public int LoadedFileCount;
        public int MissingFileCount;

        private struct ListDef
        {
            public string Folder;
            public string Lst;
            public string Msg;
            public string TypeName;
        }

        public static ProtoDatabase Load(GameFileSystem vfs)
        {
            // One key for the files the prototypes come from: the same for the cache read and the cache write.
            string key = vfs.Fingerprint();
            if (ProtoCache.TryLoad(key, out ProtoDatabase kept)) return kept;
            var db = new ProtoDatabase();
            bool isFallout1 = vfs.IsFallout1;
            db.LoadScriptList(vfs);
            db.LoadTileList(vfs);
            var defs = new[]
            {
                new ListDef { Folder = "proto/items", Lst = "proto/items/items.lst", Msg = "text/english/game/pro_item.msg", TypeName = "Item" },
                new ListDef { Folder = "proto/critters", Lst = "proto/critters/critters.lst", Msg = "text/english/game/pro_crit.msg", TypeName = "Critter" },
                new ListDef { Folder = "proto/scenery", Lst = "proto/scenery/scenery.lst", Msg = "text/english/game/pro_scen.msg", TypeName = "Scenery" },
                new ListDef { Folder = "proto/walls", Lst = "proto/walls/walls.lst", Msg = "text/english/game/pro_wall.msg", TypeName = "Wall" },
                new ListDef { Folder = "proto/misc", Lst = "proto/misc/misc.lst", Msg = "text/english/game/pro_misc.msg", TypeName = "Misc" }
            };

            foreach (var def in defs)
            {
                byte[] listBytes = vfs.ReadFile(def.Lst);
                if (listBytes == null) continue;
                string[] relNames = SplitLines(listBytes);
                Dictionary<int, string> messages = MsgFile.Read(vfs.ReadFile(def.Msg));
                for (int line = 0; line < relNames.Length; line++)
                {
                    string file = relNames[line];
                    int cut = file.IndexOfAny(new[] { ' ', '\t', ';', ',' });
                    if (cut >= 0) file = file.Substring(0, cut);
                    if (string.IsNullOrEmpty(file)) continue;
                    if (!file.EndsWith(".pro", StringComparison.OrdinalIgnoreCase)) file += ".pro";
                    byte[] raw = vfs.ReadFile(def.Folder + "/" + file);
                    // Misc prototypes are only 28 bytes; item/critter/scenery/wall files are longer.
                    if (raw == null || raw.Length < 28) { db.MissingFileCount++; continue; }
                    try
                    {
                        var info = Parse(raw, def.TypeName, file, isFallout1);
                        if (info.Pid == 0) continue;
                        info.FilePid = info.Pid;
                        info.Pid = PidUtil.TypeOf(info.Pid) << 24 | (line + 1);
                        if (messages.TryGetValue(info.MessageId, out string name)) info.Name = name;
                        if (messages.TryGetValue(info.MessageId + 1, out string about)) info.Description = about;
                        if (string.IsNullOrEmpty(info.Name)) info.Name = System.IO.Path.GetFileNameWithoutExtension(file);
                        db.ByPid[info.Pid] = info;
                        db.Catalog.Add(info);
                        db.LoadedFileCount++;
                    }
                    catch
                    {
                        db.MissingFileCount++;
                    }
                }
            }
            // Engine built-in misc prototypes that have no .pro file on disk.
            AddBuiltin(db, 0x0500000C, 0x05000001, "Scroll Blocker");
            for (int i = 0; i < 8; i++) AddBuiltin(db, 0x05000010 + i, 0x05000011 + i, "Exit Grid " + (i + 1));
            db.Catalog.Sort((a, b) => a.Pid.CompareTo(b.Pid));
            ProtoCache.Save(key, db);
            return db;
        }

        private static void AddBuiltin(ProtoDatabase db, int pid, int fid, string name)
        {
            if (db.ByPid.ContainsKey(pid)) return;
            var info = new ProtoInfo { Pid = pid, Fid = fid, Name = name, TypeName = "Misc", SubtypeName = "Built-in", FileName = "(built-in)", MessageId = -1, Sid = -1 };
            db.ByPid[pid] = info;
            db.Catalog.Add(info);
        }

        internal void LoadScriptList(GameFileSystem vfs)
        {
            byte[] bytes = vfs.ReadFile("scripts/scripts.lst");
            if (bytes == null) return;
            string[] lines = SplitLines(bytes);
            var names = new List<string>();
            foreach (string line in lines)
            {
                int cut = line.IndexOf(".int", StringComparison.OrdinalIgnoreCase);
                names.Add(cut >= 0 ? line.Substring(0, cut) : line.Trim());
            }
            ScriptNames = names.ToArray();
        }

        private void LoadTileList(GameFileSystem vfs)
        {
            byte[] bytes = vfs.ReadFile("art/tiles/tiles.lst");
            if (bytes == null) return;
            string[] lines = SplitLines(bytes);
            var names = new List<string>();
            foreach (string raw in lines)
            {
                int cut = raw.IndexOfAny(new[] { ' ', ',', ';', '\t' });
                names.Add(cut >= 0 ? raw.Substring(0, cut) : raw);
            }
            TileNames = names.ToArray();
        }

        public string ScriptName(int index)
        {
            return index >= 0 && index < ScriptNames.Length ? ScriptNames[index] : null;
        }

        public string TileName(int id)
        {
            return id >= 0 && id < TileNames.Length ? TileNames[id] : null;
        }

        public bool TryGet(int pid, out ProtoInfo info)
        {
            return ByPid.TryGetValue(pid, out info);
        }

        public int? SubtypeOf(int pid)
        {
            ProtoInfo info;
            return ByPid.TryGetValue(pid, out info) ? info.Subtype : null;
        }

        public static string[] SplitLines(byte[] bytes)
        {
            if (bytes == null) return new string[0];
            string text = Encoding.GetEncoding(28591).GetString(bytes);
            if (text.Length > 0 && text[text.Length - 1] == '\n') text = text.Substring(0, text.Length - 1);
            return text.Split('\n').Select(l => l.TrimEnd('\r')).ToArray();
        }

        private static int ReadI32(byte[] raw, int offset)
        {
            if (offset < 0 || offset + 4 > raw.Length) return 0;
            return (raw[offset] << 24) | (raw[offset + 1] << 16) | (raw[offset + 2] << 8) | raw[offset + 3];
        }

        private static ProtoInfo Parse(byte[] raw, string typeName, string fileName, bool isFallout1)
        {
            var p = new ProtoInfo();
            p.Pid = ReadI32(raw, 0);
            p.MessageId = ReadI32(raw, 4);
            p.Fid = ReadI32(raw, 8);
            p.LightDistance = ReadI32(raw, 0x0C);
            p.LightIntensity = ReadI32(raw, 0x10);
            p.Flags = ReadI32(raw, 0x14);
            p.TypeName = typeName;
            p.FileName = fileName;
            int type = PidUtil.TypeOf(p.Pid);
            // Tile and Misc PRO records have no script field (Misc files are only 0x1C bytes long).
            bool hasScript = type != (int)ObjectType.Tile && type != (int)ObjectType.Misc && raw.Length >= 0x20;
            p.Sid = hasScript ? ReadI32(raw, 0x1C) : -1;

            if (type == (int)ObjectType.Item)
            {
                p.Subtype = ReadI32(raw, 0x20);
                p.SubtypeName = PidUtil.ItemSubtypeName(p.Subtype.Value);
                // Common item data: size (volume), weight (pounds) and base price.
                if (raw.Length >= 0x34) { p.Size = ReadI32(raw, 0x28); p.Weight = ReadI32(raw, 0x2C); p.Cost = ReadI32(raw, 0x30); }
                if (p.Subtype.Value == 1 && raw.Length >= 0x3D) p.Capacity = ReadI32(raw, 0x39);
                if (p.Subtype.Value == 3)
                {
                    p.WeaponLook = ReadI32(raw, 0x39);
                    p.AmmoTypePid = ReadI32(raw, 0x39 + 14 * 4);
                    p.AmmoCapacity = ReadI32(raw, 0x39 + 15 * 4);
                }
                else if (p.Subtype.Value == 4) p.Quantity = ReadI32(raw, 0x39 + 1 * 4);
                else if (p.Subtype.Value == 5) p.Charges = ReadI32(raw, 0x39 + 2 * 4);
                else if (p.Subtype.Value == 6) p.KeyCode = ReadI32(raw, 0x39);
            }
            else if (type == (int)ObjectType.Critter)
            {
                p.AiPacket = ReadI32(raw, 0x24);
                p.Team = ReadI32(raw, 0x28);
                p.MaxHp = ReadI32(raw, 0x30 + 7 * 4) + ReadI32(raw, 0x30 + 35 * 4 + 7 * 4);
                p.MaxAp = ReadI32(raw, 0x30 + 8 * 4) + ReadI32(raw, 0x30 + 35 * 4 + 8 * 4);
            }
            else if (type == (int)ObjectType.Scenery)
            {
                p.Subtype = ReadI32(raw, 0x20);
                p.SubtypeName = PidUtil.ScenerySubtypeName(p.Subtype.Value);
                if (p.Subtype.Value == 0) p.OpenFlags = ReadI32(raw, 0x29);
                else if (p.Subtype.Value == 1 || p.Subtype.Value == 2)
                {
                    // Fallout 1 stairs store destination map first, then destination tile.
                    // Fallout 2 stairs and both elevators store destination tile first, then map.
                    if (isFallout1 && p.Subtype.Value == 1)
                    {
                        p.DestMap = ReadI32(raw, 0x29);
                        p.DestBuiltTile = ReadI32(raw, 0x2D);
                    }
                    else
                    {
                        p.DestBuiltTile = ReadI32(raw, 0x29);
                        p.DestMap = ReadI32(raw, 0x2D);
                    }
                }
                else if (p.Subtype.Value == 3 || p.Subtype.Value == 4) p.DestBuiltTile = ReadI32(raw, 0x29);
            }
            return p;
        }
    }

}
