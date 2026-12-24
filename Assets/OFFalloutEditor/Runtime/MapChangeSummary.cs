using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>Describes what changed between two maps, for the save review.</summary>
    public static class MapChangeSummary
    {
        public static List<string> Changes(FalloutMap oldMap, FalloutMap newMap, string name,
            List<EdgeBlock> oldEdges, List<EdgeBlock> newEdges)
        {
            var lines = new List<string>();
            if (oldMap == null)
            {
                lines.Add("First save of this map in the editor.");
                return lines;
            }
            var head = new List<string>();
            if (oldMap.Name != name) head.Add("file name");
            if (oldMap.Version != newMap.Version) head.Add("game format");
            if (oldMap.EnteringTile != newMap.EnteringTile) head.Add("entering tile");
            if (oldMap.EnteringElevation != newMap.EnteringElevation) head.Add("entering elevation");
            if (oldMap.EnteringRotation != newMap.EnteringRotation) head.Add("entering rotation");
            if (oldMap.ScriptIndex != newMap.ScriptIndex) head.Add("map script");
            if (oldMap.MapIndex != newMap.MapIndex) head.Add("map index");
            if (oldMap.Darkness != newMap.Darkness) head.Add("darkness");
            if ((oldMap.Flags & ~MapConstants.FlagSaved) != (newMap.Flags & ~MapConstants.FlagSaved)) head.Add("map flags");
            if (!oldMap.GlobalVars.SequenceEqual(newMap.GlobalVars)) head.Add("global variables");
            if (!oldMap.LocalVars.SequenceEqual(newMap.LocalVars)) head.Add("local variables");
            if (Scripts(oldMap) != Scripts(newMap)) head.Add("scripts of the map");
            if (head.Count > 0) lines.Add("Map header: " + string.Join(", ", head) + ".");
            for (int e = 0; e < MapConstants.ElevationCount; e++)
            {
                bool had = oldMap.HasElevation(e), has = newMap.HasElevation(e);
                if (!had && !has) continue;
                if (!had) { lines.Add("Elevation " + e + " added."); continue; }
                if (!has) { lines.Add("Elevation " + e + " removed."); continue; }
                int squares = 0;
                for (int s = 0; s < MapConstants.SquareCount; s++)
                    if (oldMap.Tiles[e][s] != newMap.Tiles[e][s]) squares++;
                int added = 0, removed = 0, changed = 0;
                CompareObjects(oldMap.Objects[e], newMap.Objects[e], out added, out removed, out changed);
                var parts = new List<string>();
                if (squares > 0) parts.Add(squares + (squares == 1 ? " floor or roof square" : " floor or roof squares"));
                if (added > 0) parts.Add(added + (added == 1 ? " object added" : " objects added"));
                if (removed > 0) parts.Add(removed + (removed == 1 ? " object removed" : " objects removed"));
                if (changed > 0) parts.Add(changed + (changed == 1 ? " object changed" : " objects changed"));
                if (parts.Count > 0) lines.Add("Elevation " + e + ": " + string.Join(", ", parts) + ".");
            }
            if (oldEdges != null && newEdges != null && !SameEdges(oldEdges, newEdges))
                lines.Add("Hi-Res map edges (.edg) changed.");
            return lines;
        }

        private static void CompareObjects(List<MapObject> before, List<MapObject> after, out int added, out int removed, out int changed)
        {
            added = removed = changed = 0;
            var oldById = before.GroupBy(o => o.Id).ToDictionary(g => g.Key, g => g.Select(Signature).OrderBy(x => x, StringComparer.Ordinal).ToList());
            var newById = after.GroupBy(o => o.Id).ToDictionary(g => g.Key, g => g.Select(Signature).OrderBy(x => x, StringComparer.Ordinal).ToList());
            foreach (var pair in newById)
            {
                if (!oldById.TryGetValue(pair.Key, out List<string> was)) { added += pair.Value.Count; continue; }
                foreach (string sig in pair.Value) { if (was.Remove(sig)) continue; if (was.Count > 0) { was.RemoveAt(0); changed++; } else added++; }
                removed += was.Count;
            }
            foreach (var pair in oldById) if (!newById.ContainsKey(pair.Key)) removed += pair.Value.Count;
        }

        private static string Signature(MapObject o)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(o.Pid).Append(',').Append(o.Fid).Append(',').Append(o.Tile).Append(',').Append(o.Rotation).Append(',').Append(o.Frame)
                .Append(',').Append(o.Flags).Append(',').Append(o.Sid).Append(',').Append(o.ScriptIndex).Append(',').Append(o.LightDistance)
                .Append(',').Append(o.LightIntensity).Append(',').Append(o.Outline).Append(',').Append(o.InventoryCapacity).Append(',');
            if (o.Data != null) foreach (int d in o.Data) sb.Append(d).Append(',');
            foreach (InventoryEntry i in o.Inventory)
            {
                sb.Append('[').Append(i.Quantity).Append(':');
                if (i.Item != null) sb.Append(Signature(i.Item));
                sb.Append(']');
            }
            return sb.ToString();
        }

        private static string Scripts(FalloutMap m)
        {
            var sb = new System.Text.StringBuilder();
            for (int list = 0; list < m.Scripts.Length; list++)
                foreach (MapScriptRecord r in m.Scripts[list])
                    sb.Append(list).Append(':').Append(r.Sid).Append(',').Append(r.BuiltTile).Append(',').Append(r.Index).Append(',').Append(r.Radius)
                        .Append(',').Append(r.Flags).Append(',').Append(r.Time).Append(',').Append(r.OwnerId).Append(',').Append(r.LocalVarsCount)
                        .Append(',').Append(r.Field4).Append(',').Append(r.Program).Append(',').Append(r.LocalVarsOffset).Append(',').Append(r.ReturnValue)
                        .Append(',').Append(r.Action).Append(',').Append(r.FixedParam).Append(',').Append(r.ActionBeingUsed).Append(',').Append(r.ScriptOverrides)
                        .Append(',').Append(r.Field48).Append(',').Append(r.HowMuch).Append(';');
            return sb.ToString();
        }

        private static bool SameEdges(List<EdgeBlock> a, List<EdgeBlock> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
            {
                if (a[i].Elevation != b[i].Elevation || a[i].Left != b[i].Left || a[i].Top != b[i].Top || a[i].Right != b[i].Right
                    || a[i].Bottom != b[i].Bottom) return false;
                bool an = a[i].Version2Data == null, bn = b[i].Version2Data == null;
                if (an != bn || !an && !a[i].Version2Data.SequenceEqual(b[i].Version2Data)) return false;
            }
            return true;
        }
    }
}
