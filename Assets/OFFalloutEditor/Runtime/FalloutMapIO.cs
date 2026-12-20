using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>Reads and writes clean Fallout 1 (version 19) and Fallout 2 (version 20) MAP files.</summary>
    public static class FalloutMapIO
    {
        public const int HeaderSize = 0xEC;

        public static FalloutMap ReadBytes(byte[] data, Func<int, int?> subtypeResolver = null)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            var r = new BigEndianReader(data);
            if (data.Length < HeaderSize) throw new InvalidDataException("File is smaller than the 0xEC-byte MAP header.");

            var map = new FalloutMap();
            map.Version = r.Int32();
            if (map.Version != 19 && map.Version != 20)
                throw new InvalidDataException("Unsupported map version " + map.Version + ". Only Fallout 1 (19) and Fallout 2 (20) maps are supported.");

            byte[] nameBytes = r.Bytes(16);
            map.Name = MapNaming.Normalize(DecodeFixedString(nameBytes));
            map.EnteringTile = r.Int32();
            map.EnteringElevation = r.Int32();
            map.EnteringRotation = r.Int32();
            int localCountRaw = r.Int32();
            map.ScriptIndex = r.Int32();
            map.Flags = r.Int32();
            map.Darkness = r.Int32();
            int globalCountRaw = r.Int32();
            map.MapIndex = r.Int32();
            map.LastVisitTime = r.UInt32();
            for (int i = 0; i < 44; i++) map.Reserved[i] = r.Int32();

            int globalCount = Math.Max(globalCountRaw, 0);
            int localCount = Math.Max(localCountRaw, 0);
            for (int i = 0; i < globalCount; i++) map.GlobalVars.Add(r.Int32());
            for (int i = 0; i < localCount; i++) map.LocalVars.Add(r.Int32());

            for (int e = 0; e < MapConstants.ElevationCount; e++)
            {
                if ((map.Flags & MapConstants.ElevationAbsentBit(e)) != 0) continue;
                var block = new uint[MapConstants.SquareCount];
                for (int i = 0; i < block.Length; i++) block[i] = r.UInt32();
                map.Tiles[e] = block;
            }

            for (int listIndex = 0; listIndex < 5; listIndex++)
            {
                int count = r.Int32();
                if (count < 0 || count > 500000) throw new InvalidDataException("Invalid script count at 0x" + (r.Position - 4).ToString("X") + ".");
                if (count == 0) continue;
                int extents = (count + 15) / 16;
                int readSoFar = 0;
                for (int e = 0; e < extents; e++)
                {
                    int expected = Math.Min(16, count - readSoFar);
                    var slots = new List<MapScriptRecord>(16);
                    bool legacyShort = false;
                    for (int slot = 0; slot < 16; slot++)
                    {
                        // Old mappers wrote the final partial extent without padding. Detect that
                        // case only at the point where the object counts would start.
                        // Only the last list can be followed by the object section.
                        if (listIndex == 4 && slot >= expected && e == extents - 1 && LooksLikeObjectCount(r))
                        {
                            legacyShort = true;
                            break;
                        }
                        slots.Add(ReadScriptRecord(r));
                    }
                    if (legacyShort)
                    {
                        for (int i = 0; i < Math.Min(expected, slots.Count); i++) map.Scripts[listIndex].Add(slots[i]);
                        readSoFar += Math.Min(expected, slots.Count);
                        break;
                    }
                    int length = r.Int32();
                    r.Int32(); // next pointer placeholder; the engine ignores it
                    if (length < 0 || length > 16)
                        throw new InvalidDataException("Invalid script extent length " + length + " at 0x" + (r.Position - 8).ToString("X") + ".");
                    for (int i = 0; i < expected; i++) map.Scripts[listIndex].Add(slots[i]);
                    readSoFar += expected;
                }
            }

            int totalObjects = r.Int32();
            if (totalObjects < 0 || totalObjects > 1000000)
                throw new InvalidDataException("Implausible object count " + totalObjects + " at 0x" + (r.Position - 4).ToString("X") + ".");
            int sum = 0;
            for (int e = 0; e < MapConstants.ElevationCount; e++)
            {
                int count = r.Int32();
                if (count < 0 || count > totalObjects - sum)
                    throw new InvalidDataException("Invalid object count for elevation " + e + ".");
                sum += count;
                for (int i = 0; i < count; i++)
                {
                    var obj = ReadObject(r, map, e, subtypeResolver);
                    map.Objects[e].Add(obj);
                }
            }
            if (sum != totalObjects)
                throw new InvalidDataException("Object total " + totalObjects + " does not match the sum of the elevation counts " + sum + ".");
            // Some original mapper files carry an extra zero-padded block after the object
            // section. The engine ignores it. Keep reading the map and drop the block on save.
            map.IgnoredTrailingBytes = r.Remaining;

            map.ResolveAbsentFlags();
            return map;
        }

        private static bool LooksLikeObjectCount(BigEndianReader r)
        {
            // Object section = total + three elevation counts. Legacy short extents are rare;
            // accept only a strictly plausible header so normal padded extents still parse.
            if (r.Remaining < 16) return false;
            int p = r.Position;
            int total = r.PeekInt32(0), c0 = r.PeekInt32(4), c1 = r.PeekInt32(8), c2 = r.PeekInt32(12);
            if (total < 0 || total > 200000) return false;
            if (c0 < 0 || c1 < 0 || c2 < 0 || c0 + c1 + c2 != total) return false;
            // Four zero words are also what zero-filled padding records look like. Accept an
            // empty object section only when it is the end of the file.
            if (total == 0 && r.Remaining != 16) return false;
            return true;
        }

        private static string DecodeFixedString(byte[] bytes)
        {
            int length = Array.IndexOf(bytes, (byte)0);
            if (length < 0) length = bytes.Length;
            var chars = new char[length];
            for (int i = 0; i < length; i++) chars[i] = (char)bytes[i];
            return new string(chars).Trim();
        }

        private static MapScriptRecord ReadScriptRecord(BigEndianReader r)
        {
            var rec = new MapScriptRecord();
            rec.Sid = r.Int32();
            rec.Field4 = r.Int32();
            int type = PidUtil.ScriptTypeOfSid(rec.Sid);
            if (type == (int)ScriptType.Spatial)
            {
                rec.BuiltTile = r.Int32();
                rec.Radius = r.Int32();
            }
            else if (type == (int)ScriptType.Timed)
            {
                rec.Time = r.Int32();
            }
            rec.Flags = r.Int32();
            rec.Index = r.Int32();
            rec.Program = r.Int32();
            rec.OwnerId = r.Int32();
            rec.LocalVarsOffset = r.Int32();
            rec.LocalVarsCount = r.Int32();
            rec.ReturnValue = r.Int32();
            rec.Action = r.Int32();
            rec.FixedParam = r.Int32();
            rec.ActionBeingUsed = r.Int32();
            rec.ScriptOverrides = r.Int32();
            rec.Field48 = r.Int32();
            rec.HowMuch = r.Int32();
            rec.Field50 = r.Int32();
            return rec;
        }

        private static MapObject ReadObject(BigEndianReader r, FalloutMap map, int elevation, Func<int, int?> subtypeResolver)
        {
            var obj = new MapObject();
            obj.Id = r.Int32();
            obj.Tile = r.Int32();
            obj.X = r.Int32();
            obj.Y = r.Int32();
            obj.Sx = r.Int32();
            obj.Sy = r.Int32();
            obj.Frame = r.Int32();
            obj.Rotation = r.Int32();
            obj.Fid = r.Int32();
            obj.Flags = r.Int32();
            r.Int32(); // stored elevation; the engine forces the list elevation
            obj.Elevation = elevation;
            obj.Pid = r.Int32();
            obj.Cid = r.Int32();
            obj.LightDistance = r.Int32();
            obj.LightIntensity = r.Int32();
            obj.Outline = r.Int32();
            obj.Sid = r.Int32();
            obj.ScriptIndex = r.Int32();
            int invLength = r.Int32();
            obj.InventoryCapacity = r.Int32();
            obj.InventoryPointer = r.Int32();
            if (invLength < 0 || invLength > 100000) throw new InvalidDataException("Invalid inventory length " + invLength + " for object " + obj.Id + " (PID 0x" + ((uint)obj.Pid).ToString("X8") + ", tile " + obj.Tile + ", at 0x" + (r.Position - 12).ToString("X") + ").");

            int? subtype = null;
            int type = PidUtil.TypeOf(obj.Pid);
            if (type == (int)ObjectType.Item || type == (int)ObjectType.Scenery)
            {
                if (subtypeResolver == null)
                    throw new InvalidDataException("Object " + obj.Id + " (PID 0x" + obj.Pid.ToString("X8") + ") needs its prototype subtype. Load the game folder first.");
                subtype = subtypeResolver(obj.Pid);
                if (!subtype.HasValue)
                    throw new InvalidDataException("Prototype PID 0x" + obj.Pid.ToString("X8") + " was not found in the game data. Load the matching Fallout game folder.");
            }

            string[] labels = ObjectLayouts.Labels(obj.Pid, subtype, map.Version);
            obj.Data = new int[labels.Length];
            for (int i = 0; i < obj.Data.Length; i++) obj.Data[i] = r.Int32();

            for (int i = 0; i < invLength; i++)
            {
                var entry = new InventoryEntry();
                entry.Quantity = r.Int32();
                entry.Item = ReadObject(r, map, elevation, subtypeResolver);
                obj.Inventory.Add(entry);
            }
            return obj;
        }

        public static byte[] WriteBytes(FalloutMap map, Func<int, int?> subtypeResolver = null)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));
            if (map.Version != 19 && map.Version != 20) throw new InvalidDataException("Unsupported map version " + map.Version + ".");
            if (!MapNaming.IsValidMapName(map.Name, out string nameError)) throw new InvalidDataException(nameError);

            var w = new BigEndianWriter();
            w.Int32(map.Version);
            byte[] name = new byte[16];
            byte[] ascii = Encoding.GetEncoding(28591).GetBytes(MapNaming.Normalize(map.Name));
            Array.Copy(ascii, name, Math.Min(16, ascii.Length));
            w.Bytes(name);
            w.Int32(map.EnteringTile);
            w.Int32(map.EnteringElevation);
            w.Int32(map.EnteringRotation);
            w.Int32(map.LocalVars.Count);
            w.Int32(map.ScriptIndex);
            int flags = (map.Flags & ~MapConstants.ElevationAbsentMask) & ~MapConstants.FlagSaved; // clean map
            for (int e = 0; e < MapConstants.ElevationCount; e++)
            {
                if (map.Tiles[e] == null) flags |= MapConstants.ElevationAbsentBit(e);
            }
            w.Int32(flags);
            w.Int32(map.Darkness);
            w.Int32(map.GlobalVars.Count);
            w.Int32(map.MapIndex);
            w.UInt32(map.LastVisitTime);
            for (int i = 0; i < map.Reserved.Length; i++) w.Int32(map.Reserved[i]);

            foreach (int v in map.GlobalVars) w.Int32(v);
            foreach (int v in map.LocalVars) w.Int32(v);

            for (int e = 0; e < MapConstants.ElevationCount; e++)
            {
                if (map.Tiles[e] == null) continue;
                if (map.Tiles[e].Length != MapConstants.SquareCount)
                    throw new InvalidDataException("Elevation " + e + " does not contain exactly " + MapConstants.SquareCount + " squares.");
                for (int i = 0; i < MapConstants.SquareCount; i++) w.UInt32(map.Tiles[e][i]);
            }

            for (int listIndex = 0; listIndex < 5; listIndex++)
            {
                var live = map.Scripts[listIndex];
                w.Int32(live.Count);
                for (int start = 0; start < live.Count; start += 16)
                {
                    int length = Math.Min(16, live.Count - start);
                    for (int slot = 0; slot < 16; slot++)
                    {
                        int index = start + Math.Min(slot, length - 1);
                        WriteScriptRecord(w, live[index]);
                    }
                    w.Int32(length);
                    w.Int32(0); // extent next pointer placeholder
                }
            }

            int total = 0;
            for (int e = 0; e < MapConstants.ElevationCount; e++)
            {
                total += map.Objects[e].Count(o => (o.Flags & MapConstants.ObjectNoSave) == 0);
            }
            w.Int32(total);
            for (int e = 0; e < MapConstants.ElevationCount; e++)
            {
                var block = map.Objects[e].Where(o => (o.Flags & MapConstants.ObjectNoSave) == 0).OrderBy(o => o.Tile).ToList();
                w.Int32(block.Count);
                foreach (var obj in block) WriteObject(w, obj, map, e, false, subtypeResolver);
            }
            return w.ToArray();
        }

        private static void WriteScriptRecord(BigEndianWriter w, MapScriptRecord rec)
        {
            w.Int32(rec.Sid);
            w.Int32(rec.Field4);
            int type = PidUtil.ScriptTypeOfSid(rec.Sid);
            if (type == (int)ScriptType.Spatial)
            {
                w.Int32(rec.BuiltTile);
                w.Int32(rec.Radius);
            }
            else if (type == (int)ScriptType.Timed)
            {
                w.Int32(rec.Time);
            }
            w.Int32(rec.Flags);
            w.Int32(rec.Index);
            w.Int32(0); // program pointer is always zero in clean maps
            w.Int32(rec.OwnerId);
            w.Int32(rec.LocalVarsOffset);
            w.Int32(rec.LocalVarsCount);
            w.Int32(rec.ReturnValue);
            w.Int32(rec.Action);
            w.Int32(rec.FixedParam);
            w.Int32(rec.ActionBeingUsed);
            w.Int32(rec.ScriptOverrides);
            w.Int32(rec.Field48);
            w.Int32(rec.HowMuch);
            w.Int32(rec.Field50);
        }

        private static void WriteObject(BigEndianWriter w, MapObject obj, FalloutMap map, int elevation, bool nested, Func<int, int?> subtypeResolver)
        {
            if ((obj.Flags & MapConstants.ObjectNoSave) != 0)
            {
                if (nested) throw new InvalidDataException("Inventory item " + obj.Id + " has the No Save flag and cannot be written.");
                return;
            }

            w.Int32(obj.Id);
            w.Int32(obj.Tile);
            w.Int32(obj.X);
            w.Int32(obj.Y);
            w.Int32(obj.Sx);
            w.Int32(obj.Sy);
            w.Int32(obj.Frame);
            w.Int32(obj.Rotation);
            w.Int32(obj.Fid);
            w.Int32(obj.Flags);
            w.Int32(elevation);
            w.Int32(obj.Pid);
            w.Int32(obj.Cid);
            w.Int32(obj.LightDistance);
            w.Int32(obj.LightIntensity);
            w.Int32(obj.Outline);
            w.Int32(obj.Sid);
            w.Int32(obj.ScriptIndex);
            w.Int32(obj.Inventory.Count);
            w.Int32(obj.InventoryCapacity);
            w.Int32(obj.InventoryPointer);

            int? subtype = null;
            int type = PidUtil.TypeOf(obj.Pid);
            if (type == (int)ObjectType.Item || type == (int)ObjectType.Scenery)
            {
                if (subtypeResolver == null) throw new InvalidDataException("Object " + obj.Id + " needs the game prototype data to write its subtype fields.");
                subtype = subtypeResolver(obj.Pid);
                if (!subtype.HasValue) throw new InvalidDataException("Prototype PID 0x" + obj.Pid.ToString("X8") + " was not found in the game data.");
            }

            string[] labels = ObjectLayouts.Labels(obj.Pid, subtype, map.Version);
            if (obj.Data == null || obj.Data.Length != labels.Length)
                throw new InvalidDataException("Object " + obj.Id + " has " + (obj.Data == null ? 0 : obj.Data.Length) + " data words; PID 0x" + obj.Pid.ToString("X8") + " needs " + labels.Length + ".");
            foreach (int v in obj.Data) w.Int32(v);

            foreach (var entry in obj.Inventory)
            {
                if (entry.Item == null) throw new InvalidDataException("Null inventory item on object " + obj.Id + ".");
                w.Int32(entry.Quantity);
                WriteObject(w, entry.Item, map, elevation, true, subtypeResolver);
            }
        }
    }

    public sealed class BigEndianReader
    {
        private readonly byte[] data;
        public int Position;

        public BigEndianReader(byte[] data)
        {
            this.data = data ?? throw new ArgumentNullException(nameof(data));
        }

        public int Remaining { get { return data.Length - Position; } }

        public int PeekInt32(int offsetFromPosition)
        {
            return ReadInt32At(Position + offsetFromPosition);
        }

        private int ReadInt32At(int p)
        {
            if (p < 0 || p + 4 > data.Length) throw new EndOfStreamException("Unexpected end of file at 0x" + p.ToString("X") + ".");
            return (data[p] << 24) | (data[p + 1] << 16) | (data[p + 2] << 8) | data[p + 3];
        }

        public int Int32()
        {
            int v = ReadInt32At(Position);
            Position += 4;
            return v;
        }

        public uint UInt32()
        {
            return (uint)Int32();
        }

        public byte[] Bytes(int count)
        {
            if (count < 0 || Position + count > data.Length) throw new EndOfStreamException("Unexpected end of file at 0x" + Position.ToString("X") + ".");
            var result = new byte[count];
            Array.Copy(data, Position, result, 0, count);
            Position += count;
            return result;
        }
    }

    public sealed class BigEndianWriter
    {
        private readonly MemoryStream data = new MemoryStream();

        public void Int32(int value)
        {
            data.WriteByte((byte)(value >> 24));
            data.WriteByte((byte)(value >> 16));
            data.WriteByte((byte)(value >> 8));
            data.WriteByte((byte)value);
        }

        public void UInt32(uint value)
        {
            Int32(unchecked((int)value));
        }

        public void Bytes(byte[] bytes)
        {
            data.Write(bytes, 0, bytes.Length);
        }

        public byte[] ToArray()
        {
            return data.ToArray();
        }
    }
}
