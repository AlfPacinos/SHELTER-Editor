using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Undo and redo for the world map editor. A change counts once it is finished: a drag ends or a text field is left.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private readonly SnapshotUndo<List<WorldLocation>> worldUndo = new SnapshotUndo<List<WorldLocation>>(CopyLocations);
        private List<WorldLocation> worldUndoState;
        private WorldLocations worldUndoFor;
        private string worldUndoSig;

        private static List<WorldLocation> CopyLocations(List<WorldLocation> list) { return list.Select(l => l.Clone()).ToList(); }
        private static string WorldSignature(List<WorldLocation> list) { return string.Join("\n", list.Select(l => l.Signature())); }

        /// <summary>Ctrl+Z undoes, Ctrl+Y or Ctrl+Shift+Z redoes, when no text field has focus.</summary>
        private void HandleWorldUndoKeys()
        {
            Event k = Event.current;
            if (k.type != EventType.KeyDown || !(k.control || k.command) || GUIUtility.keyboardControl != 0) return;
            if (k.keyCode == KeyCode.Z) { UndoWorld(k.shift); k.Use(); }
            else if (k.keyCode == KeyCode.Y) { UndoWorld(true); k.Use(); }
        }

        private void DrawWorldUndoButtons()
        {
            GUI.enabled = encountersOpen ? encounterUndo.CanUndo || encounterChanged : worldUndo.CanUndo;
            if (GUILayout.Button(Tip("Undo world map"))) UndoWorld(false);
            GUI.enabled = encountersOpen ? encounterUndo.CanRedo : worldUndo.CanRedo;
            if (GUILayout.Button(Tip("Redo world map"))) UndoWorld(true);
            GUI.enabled = true;
        }

        /// <summary>Called once a frame: when the locations differ from the last step, the last step goes on the undo list.</summary>
        private void TrackWorldChanges()
        {
            if (worldLocations == null || Event.current.type != EventType.Repaint) return;
            if (worldUndoFor != worldLocations) { worldUndo.Clear(); worldUndoFor = worldLocations; worldUndoSig = null; }
            if (worldDragging || GUIUtility.keyboardControl != 0) return;
            string sig = WorldSignature(worldLocations.Locations);
            if (worldUndoSig == null) { worldUndoState = CopyLocations(worldLocations.Locations); worldUndoSig = sig; return; }
            if (sig == worldUndoSig) return;
            worldUndo.Push(worldUndoState);
            worldUndoState = CopyLocations(worldLocations.Locations);
            worldUndoSig = sig;
        }

        private void UndoWorld(bool redo)
        {
            if (worldLocations == null) return;
            if (encountersOpen) { UndoEncounters(redo); return; }
            TrackWorldNow();
            List<WorldLocation> back = redo ? worldUndo.Redo(worldLocations.Locations) : worldUndo.Undo(worldLocations.Locations);
            if (back == null) return;
            worldLocations.Locations.Clear();
            worldLocations.Locations.AddRange(CopyLocations(back));
            worldUndoState = CopyLocations(back);
            worldUndoSig = WorldSignature(back);
            if (selLocation >= worldLocations.Locations.Count) selLocation = -1;
            worldDirty = true;
            statusMessage = redo ? "World map: redo." : "World map: undo.";
        }

        /// <summary>A change still being typed counts as a step before undo runs.</summary>
        private void TrackWorldNow()
        {
            if (worldUndoSig == null || worldUndoFor != worldLocations) return;
            string sig = WorldSignature(worldLocations.Locations);
            if (sig == worldUndoSig) return;
            worldUndo.Push(worldUndoState);
            worldUndoState = CopyLocations(worldLocations.Locations);
            worldUndoSig = sig;
        }
    }
}
