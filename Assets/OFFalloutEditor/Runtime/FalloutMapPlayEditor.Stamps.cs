using System;
using System.Collections.Generic;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Select area: save the selection as a stamp and put a stamp down on any map.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private string stampName = "";
        private Vector2 stampScroll;
        private int stampsSaved;

        private void DrawStampPanel()
        {
            Bold("Stamps");
            Mini("A stamp is a saved part of a map, such as a house or a camp. Put it down again, here or on any other map, also after a new start.");
            stampName = TextField("Stamp name", stampName);
            GUI.enabled = map != null && Group != null;
            if (GUILayout.Button(Tip("Save as stamp", "Stamp:Save"))) { SaveStamp(); GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            if (GUILayout.Button(Tip("Stamp files..."))) { OpenStampFiles(); GUIUtility.ExitGUI(); }
            List<string> names = Stamps.Names();
            if (names.Count == 0) { Mini("No stamps yet."); return; }
            stampScroll = GUILayout.BeginScrollView(stampScroll, GUILayout.Height(96));
            foreach (string n in names)
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(Tip("Place " + n, "Stamp:Place"))) { PlaceStamp(n); GUIUtility.ExitGUI(); }
                if (GUILayout.Button(Tip("×", "Stamp:Delete"), GUILayout.Width(24))) { Stamps.Delete(n); GUIUtility.ExitGUI(); }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
        }

        private void SaveStamp()
        {
            if (map == null || Group == null) { ShowMessage("Save as stamp", "Select an area first with Select area, then click Save as stamp."); return; }
            string safe = Stamps.SafeName(stampName);
            if (safe.Length == 0) { ShowMessage("Name the stamp first", "Type a name for the stamp, such as My house. Use letters, numbers, spaces, - and _."); return; }
            GroupClip clip = ClipOfGroup();
            if (clip == null) return;
            Action write = () =>
            {
                try
                {
                    Stamps.Save(safe, clip, map.Game, SubtypeResolver);
                    stampsSaved++;
                    statusMessage = "Saved the stamp " + safe + ". Pick it under Stamps to put it down on any map.";
                }
                catch (Exception ex) { ShowMessage("Could not save the stamp", ex.Message); }
            };
            if (Stamps.Exists(safe)) ShowConfirm("Replace the stamp " + safe + "?", "A stamp with this name is there already. Saving replaces it.", write);
            else write();
        }

        private void PlaceStamp(string name)
        {
            if (map == null) return;
            if (protos == null || canvas.Art == null) { ShowMessage("Load the game folder first", "A stamp is put together from pieces of the game's own, so the game folder must be loaded."); return; }
            try
            {
                EnsureTileBlend();
                GroupClip clip = Stamps.Load(name, protos, canvas.Art, protos.TileNames, GameSand, gameFolder);
                if (clip == null) { ShowMessage("The stamp is empty", "This stamp has nothing in it that can be put down."); return; }
                string problem = clip.Problem(map, protos, gameFolder);
                if (problem != null) { ShowMessage("This stamp cannot be put down here", problem); return; }
                StartPaste(clip);
            }
            catch (Exception ex) { ShowMessage("Could not read the stamp", ex.Message); }
        }
    }
}
