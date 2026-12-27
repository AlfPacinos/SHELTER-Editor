using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Editing one cave module: it opens as a small map in the normal editor, and the user's own map waits, unchanged, until it is closed.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private sealed class ModuleEdit
        {
            public CaveModuleLibrary.Entry Entry;
            public string Title;
            // The user's map, exactly as it was.
            public FalloutMap Map;
            public List<EdgeBlock> Edges;
            public string Path;
            public bool Dirty;
            public int Elevation;
            public MapHistory History;
            public float Zoom;
            public Vector2 Pan;
        }

        private ModuleEdit moduleEdit;
        private string moduleShape = "";
        private bool moduleShapeOk;
        private float moduleShapeAt = -1f;
        private List<int> moduleFrame;

        private void StartModuleEdit(FalloutMap module, CaveModuleLibrary.Entry entry, string title)
        {
            if (moduleEdit != null) return; // the stored map is the user's; never replace it with a module
            CommitPendingEdit();
            moduleEdit = new ModuleEdit { Entry = entry, Title = title, Map = map, Edges = edges, Path = currentPath, Dirty = dirty, Elevation = activeElevation, History = history, Zoom = canvas.Zoom, Pan = canvas.Pan };
            history = new MapHistory();
            ShowMap(module, MapEdgeFile.CreateDefault(module), null, false, 0);
            history.Reset(map, edges);
            if (canvas.Art != null) canvas.Art.Preload(map);
            canvas.Zoom = 0.8f;
            canvas.CenterOnHex(CaveBrush.HexesOfSquare((CaveModuleLibrary.FrameY + 5) * 100 + CaveModuleLibrary.FrameX + 5).First());
            cavePlannerOpen = caveModulesOpen = false;
            pendingShowGameMapPicker = showGameMapPicker = false;
            moduleShapeAt = -1f;
            statusMessage = "Editing a cave module: the yellow frame is one block of the plan (10 x 10 squares). F1 tells more.";
        }

        private void ShowMap(FalloutMap shown, List<EdgeBlock> shownEdges, string path, bool unsaved, int elevation)
        {
            if (map != shown) StopMusicPreview();
            map = shown;
            edges = shownEdges;
            currentPath = path;
            dirty = unsaved;
            activeElevation = elevation;
            selectedObject = null;
            transferTarget = null;
            hoverTile = -1;
            painting = buildDragging = mapToolDragging = false;
            pendingCommit = false;
            lastIssues = new List<ValidationIssue>();
            RefreshCanvas();
        }

        /// <summary>Puts the user's map back, with its undo steps and view.</summary>
        private void EndModuleEdit()
        {
            ModuleEdit e = moduleEdit;
            if (e == null) return;
            moduleEdit = null;
            history = e.History;
            ShowMap(e.Map, e.Edges, e.Path, e.Dirty, e.Elevation);
            canvas.Zoom = e.Zoom;
            canvas.Pan = e.Pan;
        }

        private void CloseModule()
        {
            EndModuleEdit();
            cavePlannerOpen = caveModulesOpen = true;
        }

        /// <summary>Saves the module to the library. Returns false, and says why, when Generate cave could not use it.</summary>
        private bool SaveModule(bool quiet)
        {
            CommitPendingEdit();
            string why = null;
            try
            {
                CaveModules.Module m = CaveModuleLibrary.Read(map, protos, caveBrushData.RockTiles, -1, null, out why);
                if (m != null)
                {
                    moduleLibrary.Save(moduleEdit.Entry, map, SubtypeResolver);
                    dirty = false;
                    ModulesChanged();
                    statusMessage = "Module saved: " + CaveModules.Describe(m) + ". Generate cave uses it from now on.";
                    return true;
                }
            }
            catch (Exception ex) { why = ex.Message; }
            if (quiet) Debug.LogWarning("S.H.E.L.T.E.R.: the cave module was not saved: " + why);
            else ShowMessage("The module was not saved", why);
            return false;
        }

        /// <summary>The top bar while a module is open: no map can be opened or saved over it.</summary>
        private void DrawModuleBar()
        {
            GUILayout.BeginHorizontal(panelStyle);
            if (GUILayout.Button(Tip("Save module"), accentStyleButton)) SaveModule(false);
            if (GUILayout.Button(Tip("Back to modules")))
            {
                CommitPendingEdit();
                if (dirty) ShowConfirm("Leave without saving?", "The changes to this module are not saved. Your own map is not affected.", CloseModule);
                else CloseModule();
                GUIUtility.ExitGUI();
            }
            Divider();
            GUI.enabled = history.CanUndo || pendingCommit;
            if (GUILayout.Button(Tip("Undo"), GUILayout.Width(55))) UndoEdit(false);
            GUI.enabled = history.CanRedo;
            if (GUILayout.Button(Tip("Redo"), GUILayout.Width(55))) UndoEdit(true);
            GUI.enabled = true;
            Divider();
            if (GUILayout.Button(Tip("Help (F1)"), GUILayout.Width(86))) OpenHelp("cavemodules");
            GUILayout.FlexibleSpace();
            GUILayout.Label("Cave module: " + moduleEdit.Title, boldStyle);
            GUILayout.Label(dirty ? "unsaved" : "saved", dirty ? accentStyle : miniStyle);
            GUILayout.EndHorizontal();
            // What Generate cave would make of the module right now.
            if (Event.current.type == EventType.Layout && Time.realtimeSinceStartup > moduleShapeAt)
            {
                moduleShapeAt = Time.realtimeSinceStartup + 0.5f;
                CaveModules.Module m = CaveModuleLibrary.Read(map, protos, caveBrushData.RockTiles, -1, null, out string why);
                moduleShapeOk = m != null;
                moduleShape = m != null ? "Reads as " + CaveModules.Describe(m) + ", " + Mathf.RoundToInt(m.Fill * 100f) + "% floor." : "Not usable yet: " + why;
            }
            GUILayout.Label(moduleShape, moduleShapeOk ? miniStyle : accentStyle);
        }

        /// <summary>The frame of the module on the map.</summary>
        private void DrawModuleFrame(Rect canvasRect)
        {
            if (moduleEdit == null || activeElevation != 0 || Event.current.type != EventType.Repaint) return;
            if (moduleFrame == null)
            {
                int x0 = CaveModuleLibrary.FrameX * 2, y0 = CaveModuleLibrary.FrameY * 2, n = CaveModules.Size * 2;
                moduleFrame = Enumerable.Range(0, n * n).Where(i => i % n == 0 || i % n == n - 1 || i < n || i >= n * (n - 1)).Select(i => (y0 + i / n) * 200 + x0 + i % n).ToList();
            }
            canvas.DrawHexMarks(canvasRect, moduleFrame, new Color(1f, 0.85f, 0.2f, 0.55f));
        }
    }
}
