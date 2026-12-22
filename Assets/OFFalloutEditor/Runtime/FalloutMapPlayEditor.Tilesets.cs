using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Tilesets screen: the user's own sprites for buildings, floors, roads and caves. This part keeps the list, saving and undo.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private static readonly string[] TilesetKindNames = { "Building", "Floor", "Road", "Cave" };

        private bool tilesetsOpen;
        private TilesetLibrary tilesetLib;
        /// <summary>The copy being edited, and the saved one in the library it came from.</summary>
        private Tileset tileset, tilesetSaved;
        private bool tilesetDirty, tilesetTouched;
        private string tilesetState = "";
        private SnapshotUndo<string> tilesetUndo = new SnapshotUndo<string>(s => s);
        private ArtNames artNames;
        private Vector2 tilesetListScroll, tilesetScroll;

        private TilesetLibrary Tilesets { get { return tilesetLib ?? (tilesetLib = new TilesetLibrary(Path.Combine(Application.persistentDataPath, "Tilesets"))); } }
        private ArtNames Names { get { return artNames ?? (artNames = protos != null && canvas.Art != null ? new ArtNames(protos, canvas.Art) : null); } }

        private void OpenTilesets()
        {
            if (Names == null) { ShowMessage("Load the game folder first", "Tilesets are made of the game's sprites. Choose your Fallout folder with Game Folder..."); return; }
            tilesetsOpen = true;
            if (tileset == null && Tilesets.Items.Count > 0) EditTileset(Tilesets.Items[0]);
            if (Tilesets.Problems.Count > 0) { ShowMessage("Some tileset files could not be read", string.Join("\n", Tilesets.Problems)); Tilesets.Problems.Clear(); }
        }

        private void EditTileset(Tileset saved)
        {
            tilesetSaved = saved;
            tilesetState = saved.ToJson();
            tileset = Tileset.FromJson(tilesetState);
            tileset.Path = saved.Path;
            tilesetUndo = new SnapshotUndo<string>(s => s);
            tilesetDirty = tilesetTouched = false;
            tilesetOpening = 0;
            swapFilter = 0;
            spriteTab = tileset.Kind == TilesetKind.Building || tileset.Kind == TilesetKind.Cave ? 0 : 2;
            chosenSprite = "";
            tilesetScroll = Vector2.zero;
            FitTilesetView();
        }

        /// <summary>Call after any change. A whole drag, or a typed word, becomes one undo step.</summary>
        private void TouchTileset() { tilesetTouched = tilesetDirty = true; tilesetViewAt = Time.realtimeSinceStartup + 0.25f; }

        private void CommitTilesetStep()
        {
            if (!tilesetTouched || tileset == null) return;
            tilesetTouched = false;
            string now = tileset.ToJson();
            if (now == tilesetState) return;
            tilesetUndo.Push(tilesetState);
            tilesetState = now;
        }

        private void UndoTileset(bool redo)
        {
            CommitTilesetStep();
            string back = redo ? tilesetUndo.Redo(tilesetState) : tilesetUndo.Undo(tilesetState);
            if (back == null) return;
            string path = tileset.Path;
            tileset = Tileset.FromJson(back);
            tileset.Path = path;
            tilesetState = back;
            tilesetDirty = true;
            tilesetViewAt = 0f;
            GUIUtility.keyboardControl = 0;
        }

        private void NewTileset(TilesetKind kind)
        {
            ConfirmLose(tilesetDirty, "tileset has", () =>
            {
                Tileset t = kind == TilesetKind.Road ? Tileset.NewRoad("", 3) : new Tileset { Kind = kind };
                t.Name = Tilesets.FreeName("My " + TilesetKindNames[(int)kind].ToLowerInvariant());
                if (kind == TilesetKind.Building)
                {
                    // An empty house has some sixty slots to fill: start from one that works.
                    BuildingTemplate style = GameStyles().FirstOrDefault();
                    if (style != null) t = Tileset.FromStyle(style, Names, t.Name);
                    else { t.Back = t.Front = new[] { "", "" }; t.Left = t.Right = new[] { "" }; t.ResetRoof(""); }
                }
                EditTileset(t);
                tilesetDirty = true;
            });
        }

        private bool SaveTileset()
        {
            CommitTilesetStep();
            try
            {
                int at = Tilesets.Items.IndexOf(tilesetSaved);
                if (at >= 0) Tilesets.Items[at] = tileset;
                try { Tilesets.Save(tileset); }
                catch { if (at >= 0) Tilesets.Items[at] = tilesetSaved; throw; }
                tilesetSaved = tileset;
                tileset = Tileset.FromJson(tilesetSaved.ToJson());
                tileset.Path = tilesetSaved.Path;
                tilesetState = tilesetSaved.ToJson();
                tilesetDirty = false;
                ApplyTilesets(tileset.Kind);
                statusMessage = "Tileset " + tileset.Name + " saved.";
                return true;
            }
            catch (Exception ex) { ShowMessage("Could not save the tileset", ex.Message); return false; }
        }

        private void LoadTilesetFile()
        {
            pickerExt = Tileset.Extension.ToUpperInvariant();
            ConfirmLose(tilesetDirty, "tileset has", () => StartPicker(PickerMode.OpenFile, "Load a tileset (" + Tileset.Extension + ")", DefaultMapDir(), "", path =>
            {
                try { Tileset t = Tilesets.Import(path); ApplyTilesets(t.Kind); EditTileset(t); statusMessage = "Tileset " + t.Name + " loaded into your list."; }
                catch (Exception ex) { ShowMessage("Could not load the tileset", ex.Message); }
            }));
        }

        private void ExportTileset()
        {
            pickerExt = Tileset.Extension.ToUpperInvariant();
            StartPicker(PickerMode.SaveFile, "Save a copy to share", DefaultMapDir(), Tileset.FileNameOf(tileset.Name) + Tileset.Extension, path =>
            {
                if (!path.EndsWith(Tileset.Extension, StringComparison.OrdinalIgnoreCase)) path += Tileset.Extension;
                try { TilesetLibrary.Write(tileset, path, true); statusMessage = "Saved a copy: " + path; }
                catch (Exception ex) { ShowMessage("Could not save the copy", ex.Message); }
            });
        }

        private void DuplicateTileset()
        {
            CommitTilesetStep();
            Tileset t = Tileset.FromJson(tileset.ToJson());
            ConfirmLose(tilesetDirty, "tileset has", () => { t.Name = Tilesets.FreeName(t.Name); EditTileset(t); tilesetDirty = true; });
        }

        private void DeleteTileset()
        {
            ShowConfirm("Delete this tileset?", "Delete " + tileset.Name + " and its file? Maps drawn with it stay as they are.", () =>
            {
                try { if (tilesetSaved != null) Tilesets.Delete(tilesetSaved); }
                catch (Exception ex) { ShowMessage("Could not delete the tileset", ex.Message); return; }
                TilesetKind kind = tileset.Kind;
                tileset = tilesetSaved = null;
                tilesetDirty = tilesetTouched = false;
                ApplyTilesets(kind);
                if (Tilesets.Items.Count > 0) EditTileset(Tilesets.Items[0]);
            });
        }

        private void DrawTilesets()
        {
            Event e = Event.current;
            if (e.type == EventType.KeyDown && (e.control || e.command) && GUIUtility.keyboardControl == 0 && tileset != null)
            {
                if (e.keyCode == KeyCode.Z) { UndoTileset(e.shift); e.Use(); }
                else if (e.keyCode == KeyCode.Y) { UndoTileset(true); e.Use(); }
            }
            if (e.type == EventType.Repaint && GUIUtility.hotControl == 0 && GUIUtility.keyboardControl == 0 && !slotDragging) CommitTilesetStep();
            if (e.rawType == EventType.MouseUp) slotDragging = false;
            DrawTilesetBar();
            float top = TopBarHeight - 24f, listW = 190f, spriteW = Mathf.Clamp(UiWidth * 0.29f, 270f, 430f), midW = UiWidth - listW - spriteW - 12f, h = UiHeight - top;
            GUILayout.BeginArea(new Rect(0, top, listW, h), panelStyle);
            DrawTilesetList();
            KeepTip(); GUILayout.EndArea();
            GUILayout.BeginArea(new Rect(UiWidth - spriteW, top, spriteW, h), panelStyle);
            DrawSpriteBrowser(spriteW - 24f);
            KeepTip(); GUILayout.EndArea();
            float viewH = tileset == null || picturesOpen ? 0f : Mathf.Round(h * 0.42f);
            slotAreaWidth = midW - 44f;
            GUILayout.BeginArea(new Rect(listW + 6f, top, midW, h - viewH - (viewH > 0 ? 6f : 0f)), panelStyle);
            tilesetScroll = GUILayout.BeginScrollView(tilesetScroll);
            if (picturesOpen) DrawPicturesPanel();
            else if (tileset == null) Wrap("A tileset is a set of sprites you choose for a drawing tool. Make one with the buttons on the left, or load a file somebody shared.");
            else DrawTilesetPanel();
            GUILayout.EndScrollView();
            KeepTip(); GUILayout.EndArea();
            if (viewH > 0) DrawTilesetView(new Rect(listW + 6f, UiHeight - viewH, midW, viewH));
        }

        private void DrawTilesetBar()
        {
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, TopBarHeight - 26f), panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Back"))) { if (picturesOpen) picturesOpen = false; else ConfirmLose(tilesetDirty, "tileset has", () => { tilesetsOpen = false; if (tilesetDirty) { tileset = null; tilesetDirty = tilesetTouched = false; } }); GUIUtility.ExitGUI(); }
            Divider();
            GUI.enabled = tileset != null && !picturesOpen;
            if (GUILayout.Button(Tip("Save tileset"))) { SaveTileset(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Draw with it"), accentStyleButton)) { DrawWithTileset(); GUIUtility.ExitGUI(); }
            Divider();
            GUI.enabled = tileset != null && !picturesOpen && (tilesetUndo.CanUndo || tilesetTouched);
            if (GUILayout.Button(Tip("Undo", "Undo tileset"))) { UndoTileset(false); GUIUtility.ExitGUI(); }
            GUI.enabled = tileset != null && !picturesOpen && tilesetUndo.CanRedo;
            if (GUILayout.Button(Tip("Redo", "Redo tileset"))) { UndoTileset(true); GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            Divider();
            if (GUILayout.Button(Tip("New pictures..."))) { picturesOpen = !picturesOpen; GUIUtility.ExitGUI(); }
            GUILayout.FlexibleSpace();
            if (tileset != null) OneLine(tilesetDirty ? "unsaved" : "saved", tilesetDirty ? accentStyle : miniStyle);
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();
        }

        private void DrawTilesetList()
        {
            Mini("NEW  (work in progress)");
            int make = GUILayout.SelectionGrid(-1, UiTips.Tips(TilesetKindNames, "New tileset:"), 2);
            if (make >= 0) { picturesOpen = false; NewTileset((TilesetKind)make); GUIUtility.ExitGUI(); }
            GUILayout.Space(4);
            if (GUILayout.Button(Tip("Load a file..."))) { LoadTilesetFile(); GUIUtility.ExitGUI(); }
            GUI.enabled = tileset != null;
            if (GUILayout.Button(Tip("Save a copy..."))) { ExportTileset(); GUIUtility.ExitGUI(); }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("Duplicate", "Duplicate tileset"))) { DuplicateTileset(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Delete", "Delete tileset"))) { DeleteTileset(); GUIUtility.ExitGUI(); }
            GUILayout.EndHorizontal();
            GUI.enabled = true;
            Section("Your tilesets");
            tilesetListScroll = GUILayout.BeginScrollView(tilesetListScroll);
            if (tileset != null && !Tilesets.Items.Contains(tilesetSaved)) GUILayout.Label("> " + tileset.Name + " (new)", accentStyle);
            foreach (Tileset t in Tilesets.Items)
                if (GUILayout.Button(Tip(t.Name, "Tileset row"), t == tilesetSaved ? accentStyleButton : GUI.skin.button) && t != tilesetSaved)
                {
                    ConfirmLose(tilesetDirty, "tileset has", () => EditTileset(t));
                    GUIUtility.ExitGUI();
                }
            if (Tilesets.Items.Count == 0) Mini("None saved yet.");
            GUILayout.EndScrollView();
        }
    }
}
