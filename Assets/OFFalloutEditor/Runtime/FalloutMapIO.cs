using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>Reads and writes clean Fallout 1 (version 19) and Fallout 2 (version 20) MAP files.</summary>
    public static partial class FalloutMapIO
    {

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
