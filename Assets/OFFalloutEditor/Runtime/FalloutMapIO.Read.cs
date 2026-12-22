using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    public static partial class FalloutMapIO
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
                    // Slots past the extent length are padding: the engine does not load them.
                    int live = Math.Min(expected, length);
                    for (int i = 0; i < live; i++) map.Scripts[listIndex].Add(slots[i]);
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
                    MapObject obj;
                    try { obj = ReadObject(r, map, e, subtypeResolver); }
                    catch (InvalidDataException ex) when (map.Objects[e].Count > 0 && map.Objects[e][map.Objects[e].Count - 1] is MapObject last)
                    {
                        throw new InvalidDataException(ex.Message + "\n\nReading went wrong after object " + last.Id + " (PID 0x" + ((uint)last.Pid).ToString("X8") + ", hex " + last.Tile + ", elevation " + e + "). The map is damaged, or an item in it was of another kind when the map was saved. The game reads maps by the same rule.", ex);
                    }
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

        private const int MaxInventoryDepth = 8;

        private static MapObject ReadObject(BigEndianReader r, FalloutMap map, int elevation, Func<int, int?> subtypeResolver, int depth = 0)
        {
            if (depth > MaxInventoryDepth)
                throw new InvalidDataException("Items are nested inside other items more than " + MaxInventoryDepth + " levels deep at 0x" + r.Position.ToString("X") + ". The map is probably damaged.");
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
                entry.Item = ReadObject(r, map, elevation, subtypeResolver, depth + 1);
                obj.Inventory.Add(entry);
            }
            return obj;
        }
    }
}
