using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>World Map, Paint the map: land copied from this map or that of another game.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private enum CutFor { Nothing, Piece, Ground }

        private CutFor cutFor;
        private bool cutting;
        private Vector2 cutStart;
        private WorldPaint cutFrom;
        private Texture2D cutTexture;
        private LandPiece landPiece;
        private LandLibrary<LandPiece> ownPieces;
        private string pieceName = "";
        private readonly Dictionary<LandPiece, Texture2D> pieceTextures = new Dictionary<LandPiece, Texture2D>();

        private LandLibrary<LandPiece> OwnPieces
        {
            get { return ownPieces ?? (ownPieces = new LandLibrary<LandPiece>(Path.Combine(Application.persistentDataPath, "WorldPieces"), LandPiece.Extension,
                LandPiece.FromFile, p => p.ToFile(), p => p.Name)); }
        }

        private void DrawCopySide(WorldPaint paint)
        {
            Section("Copy land");
            if (cutFor == CutFor.Piece)
            {
                Wrap("Drag a box over the land you want" + (cutFrom != null ? " on the map of the other game." : "."));
                if (GUILayout.Button(Tip("Stop copying"))) StopCutting();
            }
            else
            {
                if (GUILayout.Button(Tip("Copy from this map"), landPiece == null ? accentStyleButton : GUI.skin.button)) cutFor = CutFor.Piece;
                if (GUILayout.Button(Tip("Copy from another game...", "Copy land from another game"))) PickOtherWorld(CutFor.Piece);
                if (GUILayout.Button(Tip("Open a piece file..."))) OpenPieceFile();
            }
            if (landPiece != null)
            {
                Section("The piece at the mouse");
                Texture2D t = PieceTexture(landPiece);
                float width = Mathf.Min(PaintSideWidth - 60f, 150f * landPiece.Across / landPiece.Down);
                GUI.DrawTexture(GUILayoutUtility.GetRect(width, width * landPiece.Down / landPiece.Across, GUILayout.ExpandWidth(false)), t);
                Mini(landPiece.Across + " x " + landPiece.Down + " squares. Click the map to put it down.");
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(Tip("Turn", "Turn piece"))) TakePiece(landPiece.Turned(false));
                if (GUILayout.Button(Tip("Mirror", "Mirror piece"))) TakePiece(landPiece.Turned(true));
                GUILayout.EndHorizontal();
                GUILayout.Label(Tip("Name of the piece"));
                pieceName = GUILayout.TextField(pieceName, 40);
                GUI.enabled = pieceName.Trim().Length > 0;
                if (GUILayout.Button(Tip("Keep this piece"))) KeepPiece();
                GUI.enabled = true;
            }
            Section("Pieces you kept");
            if (OwnPieces.Items.Count == 0) Mini("None yet. A copied piece can be kept for other maps and mods.");
            LandPiece gone = null;
            foreach (LandPiece p in OwnPieces.Items)
            {
                GUILayout.BeginHorizontal();
                var c = new GUIContent(" " + p.Name + "  (" + p.Across + " x " + p.Down + ")", PieceTexture(p), Tip("Kept piece").tooltip);
                if (GUILayout.Button(c, ReferenceEquals(p, landPiece) ? accentStyleButton
                    : GUI.skin.button, GUILayout.Height(46f), GUILayout.Width(PaintSideWidth - 92f))) { landPiece = p; pieceName = p.Name; }
                if (GUILayout.Button(Tip("x", "Delete kept piece"), GUILayout.Width(28f), GUILayout.Height(46f))) gone = p;
                GUILayout.EndHorizontal();
            }
            if (gone != null) ShowConfirm("Delete " + gone.Name + "?", "The piece goes out of your list. Maps that have it keep it.", () => ForgetPiece(gone));
        }

        private void TakePiece(LandPiece p) { landPiece = p; }

        /// <summary>A .land file of somebody else. It goes into the own list too.</summary>
        private void OpenPieceFile()
        {
            pickerExt = LandPiece.Extension.ToUpperInvariant();
            StartPicker(PickerMode.OpenFile, "Open a piece of land (.land)", DefaultMapDir(), "", path =>
            {
                try
                {
                    LandPiece p = LandPiece.FromFile(File.ReadAllBytes(path));
                    if (p.Name.Trim().Length == 0) p.Name = Path.GetFileNameWithoutExtension(path);
                    if (p.Name.Length > 40) p.Name = p.Name.Substring(0, 40);
                    OwnPieces.Save(p);
                    TakePiece(p);
                    pieceName = p.Name;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException
                    || ex is InvalidDataException) { ShowMessage("Could not open the piece", ex.Message); }
            });
        }

        private void KeepPiece()
        {
            LandPiece p = LandPiece.FromFile(landPiece.ToFile());
            p.Name = pieceName.Trim();
            try { OwnPieces.Save(p); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { ShowMessage("Could not keep the piece", ex.Message); return; }
            landPiece = p;
            statusMessage = "Kept " + p.Name + ".";
        }

        private void ForgetPiece(LandPiece p)
        {
            try { OwnPieces.Delete(p); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { ShowMessage("Could not delete the piece", ex.Message); }
        }

        private void PutPiece(Vector2 at)
        {
            if (landPiece == null) return;
            Vector2Int c = CornerOf(at, landPiece.Across, landPiece.Down);
            WorldPaint paint = worldPainting.Paint;
            paint.Begin();
            paint.Place(landPiece, c.x, c.y);
            paint.End();
        }

        private Texture2D PieceTexture(LandPiece p)
        {
            if (pieceTextures.TryGetValue(p, out Texture2D t) && t != null) return t;
            if (pieceTextures.Count > 60) DropPieceTextures();
            int w = p.Across * WorldPaint.Size / 2, h = p.Down * WorldPaint.Size / 2;
            var px = new uint[w * h];
            for (int i = 0; i < px.Length; i++)
            {
                int at = ((i / w * 2 + LandPiece.Around) * p.Width + i % w * 2 + LandPiece.Around) * 3;
                px[i] = (uint)p.Rgb[at] << 16 | (uint)p.Rgb[at + 1] << 8 | p.Rgb[at + 2];
            }
            return pieceTextures[p] = TextureOf(px, w, h);
        }

        private void DropPieceTextures()
        {
            foreach (Texture2D t in pieceTextures.Values) if (t != null) Destroy(t);
            pieceTextures.Clear();
        }

        // ---- Taking land out of a map

        private void StopCutting()
        {
            cutFor = CutFor.Nothing;
            cutting = false;
            if (cutTexture != null) Destroy(cutTexture);
            cutTexture = null;
            cutFrom = null;
        }

        private void DrawCutBox(Rect local, Vector2 w, WorldPaint shown)
        {
            Vector2 a = cutting ? cutStart : w;
            Rect box = cutFor == CutFor.Piece ? SquareBox(a, w, shown)
                : Rect.MinMaxRect(Mathf.Min(a.x, w.x), Mathf.Min(a.y, w.y), Mathf.Max(a.x, w.x), Mathf.Max(a.y, w.y));
            Vector2 p = WorldToScreen(local, box.x, box.y);
            DrawFrame(new Rect(p.x, p.y, Mathf.Max(3f, box.width * worldZoom), Mathf.Max(3f, box.height * worldZoom)), new Color(0.4f, 1f, 0.5f), 2f);
        }

        /// <summary>Whole squares under a box, in pixels.</summary>
        private static Rect SquareBox(Vector2 a, Vector2 b, WorldPaint on)
        {
            int size = WorldPaint.Size, across = on.Width / size, down = on.Height / size;
            int l = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(a.x, b.x) / size), 0, across - 1), t = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(a.y,
                b.y) / size), 0, down - 1);
            int r = Mathf.Clamp(Mathf.FloorToInt(Mathf.Max(a.x, b.x) / size), l, across - 1), d = Mathf.Clamp(Mathf.FloorToInt(Mathf.Max(a.y,
                b.y) / size), t, down - 1);
            return new Rect(l * size, t * size, (r - l + 1) * size, (d - t + 1) * size);
        }

        private void TakeCut(Vector2 a, Vector2 b)
        {
            WorldPaint on = ShownPaint;
            if (cutFor == CutFor.Ground)
            {
                int l = Mathf.Clamp((int)Mathf.Min(a.x, b.x), 0, on.Width - 1), t = Mathf.Clamp((int)Mathf.Min(a.y, b.y), 0, on.Height - 1);
                int w = Mathf.Clamp((int)Mathf.Max(a.x, b.x), 0, on.Width - 1) - l, h = Mathf.Clamp((int)Mathf.Max(a.y, b.y), 0, on.Height - 1) - t;
                if (w < 30 || h < 30) { statusMessage = "That box is too small. Drag over at least 30 x 30 points, better 100 x 100."; return; }
                on.Cut(landEdit, l, t, w, h);
                StopCutting();
                LandEdited();
                return;
            }
            Rect box = SquareBox(a, b, on);
            int size = WorldPaint.Size;
            TakePiece(on.CopyOf((int)box.x / size, (int)box.y / size, (int)box.width / size, (int)box.height / size));
            pieceName = "";
            StopCutting();
        }

        /// <summary>Shows the world map of another game, to copy from. That game is only read.</summary>
        private void PickOtherWorld(CutFor why)
        {
            StartPicker(PickerMode.GameFolder, "Choose the folder of the other game", gameFs.GameRoot, "", path =>
            {
                try
                {
                    using (GameFileSystem fs = GameFileSystem.Open(path))
                    {
                        if (fs.IsFallout1) { ShowMessage("Fallout 1 has another kind of world map", "Choose Fallout 2 or a game built on it."); return; }
                        WorldPainting other = WorldPainting.Open(fs, new GameArt(fs).PaletteArgb, null, out string problem);
                        if (other == null) { ShowMessage("No world map found there", problem); return; }
                        StopCutting();
                        cutFrom = other.Paint;
                        cutTexture = TextureOf(cutFrom.Result.Select(b => cutFrom.Palette[b]).ToArray(), cutFrom.Width, cutFrom.Height);
                        cutFor = why;
                    }
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException
                    || ex is InvalidDataException) { ShowMessage("Could not read that game", ex.Message); }
            });
        }
    }
}
