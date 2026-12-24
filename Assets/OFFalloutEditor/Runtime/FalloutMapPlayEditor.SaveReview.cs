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

    }
}
