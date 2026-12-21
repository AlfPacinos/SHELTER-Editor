using System;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Compares a rewritten map with the original one.</summary>
    public static partial class FalloutMapSelfTest
    {
        /// <summary>
        /// Checks that a rewritten real map holds the same data as the original file. Bytes may
        /// differ on purpose: objects are sorted by tile, script blocks are padded, and unused
        /// name bytes and program pointers are cleared.
        /// </summary>
        private static void ReportSourceMatch(string name, byte[] source, byte[] written, ProtoDatabase db)
        {
            if (written.SequenceEqual(source)) sourceSame++;
            else sourceDifferent++;
            string diff = MapDifference(FalloutMapIO.ReadBytes(source, db.SubtypeOf), FalloutMapIO.ReadBytes(written, db.SubtypeOf));
            if (diff != null) Check(false, "Real map " + name + " keeps all data of the original file: " + diff + " changed");
        }

        private static string MapDifference(FalloutMap a, FalloutMap b)
        {
            if (a.Version != b.Version || a.Name != b.Name || a.EnteringTile != b.EnteringTile || a.EnteringElevation != b.EnteringElevation ||
                a.EnteringRotation != b.EnteringRotation || a.ScriptIndex != b.ScriptIndex || a.Darkness != b.Darkness || a.MapIndex != b.MapIndex ||
                a.LastVisitTime != b.LastVisitTime || (a.Flags & ~MapConstants.FlagSaved) != (b.Flags & ~MapConstants.FlagSaved)) return "header";
            if (!a.Reserved.SequenceEqual(b.Reserved)) return "reserved header words";
            if (!a.GlobalVars.SequenceEqual(b.GlobalVars) || !a.LocalVars.SequenceEqual(b.LocalVars)) return "map variables";
            for (int e = 0; e < MapConstants.ElevationCount; e++)
            {
                if ((a.Tiles[e] == null) != (b.Tiles[e] == null) || (a.Tiles[e] != null && !a.Tiles[e].SequenceEqual(b.Tiles[e]))) return "tiles on elevation " + e;
                var sorted = a.Objects[e].OrderBy(o => o.Tile).ToList();
                if (sorted.Count != b.Objects[e].Count) return "object count on elevation " + e;
                for (int i = 0; i < sorted.Count; i++)
                {
                    string d = ObjectDifference(sorted[i], b.Objects[e][i]);
                    if (d != null) return d;
                }
            }
            for (int l = 0; l < 5; l++)
            {
                if (a.Scripts[l].Count != b.Scripts[l].Count) return "script count in list " + l;
                for (int i = 0; i < a.Scripts[l].Count; i++)
                {
                    MapScriptRecord x = a.Scripts[l][i], y = b.Scripts[l][i];
                    if (x.Sid != y.Sid || x.Field4 != y.Field4 || x.BuiltTile != y.BuiltTile || x.Radius != y.Radius || x.Time != y.Time || x.Flags != y.Flags ||
                        x.Index != y.Index || x.OwnerId != y.OwnerId || x.LocalVarsOffset != y.LocalVarsOffset || x.LocalVarsCount != y.LocalVarsCount ||
                        x.ReturnValue != y.ReturnValue || x.Action != y.Action || x.FixedParam != y.FixedParam || x.ActionBeingUsed != y.ActionBeingUsed ||
                        x.ScriptOverrides != y.ScriptOverrides || x.Field48 != y.Field48 || x.HowMuch != y.HowMuch || x.Field50 != y.Field50)
                        return "script record 0x" + x.Sid.ToString("X8");
                }
            }
            return null;
        }

        private static string ObjectDifference(MapObject x, MapObject y)
        {
            if (x.Id != y.Id || x.Tile != y.Tile || x.X != y.X || x.Y != y.Y || x.Sx != y.Sx || x.Sy != y.Sy || x.Frame != y.Frame || x.Rotation != y.Rotation ||
                x.Fid != y.Fid || x.Flags != y.Flags || x.Pid != y.Pid || x.Cid != y.Cid || x.LightDistance != y.LightDistance || x.LightIntensity != y.LightIntensity ||
                x.Outline != y.Outline || x.Sid != y.Sid || x.ScriptIndex != y.ScriptIndex || x.InventoryCapacity != y.InventoryCapacity ||
                x.InventoryPointer != y.InventoryPointer || !x.Data.SequenceEqual(y.Data) || x.Inventory.Count != y.Inventory.Count)
                return "object " + x.Id + " (PID 0x" + x.Pid.ToString("X8") + ")";
            for (int i = 0; i < x.Inventory.Count; i++)
            {
                if (x.Inventory[i].Quantity != y.Inventory[i].Quantity) return "inventory quantity on object " + x.Id;
                string d = ObjectDifference(x.Inventory[i].Item, y.Inventory[i].Item);
                if (d != null) return d;
            }
            return null;
        }
    }
}
