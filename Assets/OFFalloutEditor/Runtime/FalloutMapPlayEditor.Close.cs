using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Closing the program, from the top bar, the start screen or Ctrl+Q.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        /// <summary>Set inside Unity, where there is no program to close: it ends Play mode.</summary>
        public static System.Action LeavePlayMode;

        /// <summary>What would be lost: only the map is kept by itself when the program closes.</summary>
        private List<string> UnsavedWork()
        {
            var list = new List<string>();
            if (graphDirty) list.Add("the dialogue");
            if (questsDirty) list.Add("the quests");
            if (worldDirty) list.Add("the world map");
            if (encounterDirty) list.Add("the random encounters");
            if (chrDirty) list.Add("the character");
            if (thdDirty) list.Add("the talking head");
            if (tilesetDirty) list.Add("the tileset");
            if (ProtoDirty) list.Add("the item or scenery");
            if (fixDirty) list.Add("the Fix-Boy recipes");
            if (perksDirty) list.Add("the perks");
            if (usesDirty) list.Add(uses.Day.On ? "the day of " + uses.Title : "what items do on " + uses.Title);
            if (TextLinesUnsaved()) list.Add("the text lines");
            if (cavePlan.Entrances.Count + cavePlan.Count(CavePlan.Floor) > 0 && !cavePlan.SameAs(generatedPlan)) list.Add("the cave plan (not generated yet)");
            string unusable = moduleEdit != null && (dirty || pendingCommit) ? ModuleProblem() : null;
            if (unusable != null) list.Add("the cave module (not usable yet: " + unusable.TrimEnd('.') + ")");
            return list;
        }

        /// <summary>Why the module on screen could not be saved now; null when it can.</summary>
        private string ModuleProblem()
        {
            try { return CaveModuleLibrary.Read(map, protos, caveBrushData.RockTiles, -1, null, out string why) != null ? null : why ?? "it cannot be read"; }
            catch (System.Exception ex) { return ex.Message; }
        }

        private void AskClose()
        {
            StoreActiveTab(); // The tab of the open map knows its newest changes only after this.
            List<string> lost = UnsavedWork();
            var dirtyTabs = mapTabs.Where(t => t.Dirty || t.PendingCommit).Select(t => t.Name).ToList();
            if ((dirty || pendingCommit) && !dirtyTabs.Contains(map.Name)) dirtyTabs.Insert(0, map.Name);
            bool mapToo = dirtyTabs.Count > 0;
            if (lost.Count == 0 && !mapToo) { CloseProgram(); return; }
            string text = lost.Count > 0 ? "Not saved, and lost if you close: " + string.Join(", ", lost) + "." : "";
            if (mapToo && (moduleEdit == null || ModuleProblem() == null))
            {
                string maps = text.Length > 0 ? "\n\n" : "";
                if (moduleEdit != null) maps += "The cave module you are editing is saved for you.";
                else if (mapTabs.Count > 1 || dirtyTabs.Count > 1)
                    maps += "Open maps with unsaved changes (" + dirtyTabs.Count + "): " + string.Join(", ", dirtyTabs.ToArray())
                        + ". They are kept: the editor opens every tab again next time.";
                else maps += map.Name + " is not saved. The editor keeps a copy and opens it again next time.";
                text += maps;
            }
            ShowConfirm("Close S.H.E.L.T.E.R.?", text, CloseProgram);
        }

        private static void CloseProgram()
        {
            if (LeavePlayMode != null) LeavePlayMode();
            else Application.Quit();
        }

        private void HandleCloseKey()
        {
            Event e = Event.current;
            if (e.type != EventType.KeyDown || e.keyCode != KeyCode.Q || !(e.control || e.command)) return;
            e.Use();
            AskClose();
        }
    }
}
