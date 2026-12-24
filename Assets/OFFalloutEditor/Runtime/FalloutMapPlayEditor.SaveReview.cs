using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Before a map is written: which files go to disk, and what changed since the map was loaded or saved last.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private FalloutMap savedMap;
        private List<EdgeBlock> savedEdges;

        /// <summary>Shows the list and asks. The file is written only when the user says yes.</summary>
        private void AskSaveReview(Action write, string path, string name)
        {
            string text = WhatWillBeWritten(path, name);
            ShowConfirm("Save " + Path.GetFileName(path) + "?", text, write);
        }

        private string WhatWillBeWritten(string path, string name)
        {
            var sb = new StringBuilder();
            bool hiRes = (compat & CompatibilityOptions.HiResPatch) != 0;
            sb.Append("Writes:\n").Append(path).Append('\n');
            if (hiRes) sb.Append("Also writes:\n").Append(MapEdgeFile.GetEdgePath(path)).Append('\n');
            if (OpenMod != null && ModPackage.Inside(path, WriteFolder)) sb.Append("Into your mod: ").Append(OpenMod).Append('\n');
            sb.Append("\nChanges since it was last saved:");
            List<string> lines = ChangesSinceSaved(name);
            if (lines.Count == 0) sb.Append("\n- Nothing changed. Saving writes the same map again.");
            else foreach (string l in lines) sb.Append("\n- ").Append(l);
            return sb.ToString();
        }

        /// <summary>One line for each part of the map that differs from the last saved copy.</summary>
        private List<string> ChangesSinceSaved(string name)
        {
            if (savedMap == null) return new List<string> { "First save of this map in the editor." };
            return MapChangeSummary.Changes(savedMap, map, name, savedEdges, edges);
        }

        /// <summary>Counts objects by their number: added, removed, or there before and changed now.</summary>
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
            var sb = new StringBuilder();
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
            var sb = new StringBuilder();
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
                if (a[i].Elevation != b[i].Elevation || a[i].Left != b[i].Left || a[i].Top != b[i].Top || a[i].Right != b[i].Right || a[i].Bottom != b[i].Bottom) return false;
                bool an = a[i].Version2Data == null, bn = b[i].Version2Data == null;
                if (an != bn || !an && !a[i].Version2Data.SequenceEqual(b[i].Version2Data)) return false;
            }
            return true;
        }
    }
}
