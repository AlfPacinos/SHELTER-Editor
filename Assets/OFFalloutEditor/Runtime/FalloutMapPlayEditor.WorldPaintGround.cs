using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>World Map, Paint the map: making and changing a ground of one's own.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private static readonly string[] LandShapes = { "Water", "Flat land", "High land", "River", "Road" };
        private static readonly string[] LandLooks = { "Plain", "Mountains", "Sea", "Own picture" };

        private LandGround landEdit, landWas;
        private Texture2D landShown;
        private string[] landWords;

        /// <summary>"was" is the ground to change, or null for a new one that starts like another.</summary>
        private void EditLand(LandGround was, LandGround like)
        {
            landWas = was;
            landEdit = (like ?? worldPainting.Paint.Grounds[1]).Copy();
            if (was == null) { landEdit.Id = Guid.NewGuid().ToString("N"); landEdit.Name = "My " + landEdit.Name.ToLowerInvariant(); landEdit.Own = true; }
            var words = EncounterBook.Load(gameFs).Squares.Values.Select(s => s.Terrain).Where(w => w.Length > 0)
                .GroupBy(w => w.ToLowerInvariant()).OrderByDescending(g => g.Count()).Select(g => g.First());
            landWords = new[] { "As before" }.Concat(words).ToArray();
            paintScroll = Vector2.zero;
            LandEdited();
        }

        private void LandEdited()
        {
            if (landShown != null) Destroy(landShown);
            landShown = null;
        }

        private void LeaveLandEdit()
        {
            StopCutting();
            LandEdited();
            landEdit = landWas = null;
            paintScroll = Vector2.zero;
        }

        private void DrawLandEdit(WorldPaint paint)
        {
            LandGround g = landEdit;
            string before = LandKey(g);
            Section(landWas == null ? "A new ground" : "Change a ground");
            GUILayout.Label(Tip("Name of the ground"));
            g.Name = GUILayout.TextField(g.Name, 40);
            if (landShown == null) landShown = Swatch(paint, g.Copy(), 150);
            GUI.DrawTexture(GUILayoutUtility.GetRect(150f, 150f, GUILayout.ExpandWidth(false)), landShown);

            Section("What it is");
            var shape = (LandGround.Shape)GUILayout.SelectionGrid((int)g.Is, UiTips.Tips(LandShapes, "Ground shape:"), 3);
            if (shape != g.Is) { g.Is = shape; g.Walk = !g.IsWater; }
            g.Walk = GUILayout.Toggle(g.Walk, Tip("One can walk there"));
            if (!g.IsLine) DrawLandWord(g);

            Section("How it looks");
            if (g.Is != LandGround.Shape.Road) DrawLandPicture(g);
            g.Brightness = IntSlider("Brightness, %", g.Brightness, 30, 250);
            g.Contrast = IntSlider("Contrast, %", g.Contrast, 30, 250);
            g.Colour = IntSlider("Colour, %", g.Colour, 0, 250);
            g.Red = IntSlider("Red, %", g.Red, 40, 200);
            g.Green = IntSlider("Green, %", g.Green, 40, 200);
            g.Blue = IntSlider("Blue, %", g.Blue, 40, 200);

            Section("How it meets its neighbours");
            if (g.IsLine) g.Width = IntSlider("Line width", g.Width, 2, 40);
            else g.Edge = IntSlider("Ragged edge", g.Edge, 0, 100);
            if (g.Is == LandGround.Shape.High) g.Height = IntSlider("Height, %", g.Height, 0, 200);
            if (before != LandKey(g)) LandEdited();

            GUILayout.Space(8);
            GUI.enabled = g.Name.Trim().Length > 0;
            if (GUILayout.Button(Tip("Keep this ground"), accentStyleButton)) { KeepLand(paint); GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("Cancel", "Cancel ground"))) { LeaveLandEdit(); GUIUtility.ExitGUI(); }
            GUI.enabled = landWas != null;
            if (GUILayout.Button(Tip("Delete it...", "Delete ground"))) { AskDeleteLand(); GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }

        private static string LandKey(LandGround g)
        {
            return string.Join(",", new[] { (int)g.Is, (int)g.Look, g.Brightness, g.Contrast, g.Colour, g.Red, g.Green, g.Blue, g.Width });
        }

        private void DrawLandWord(LandGround g)
        {
            GUILayout.Label(Tip("Encounters like"));
            int now = Math.Max(0, Array.FindIndex(landWords, w => w.Equals(g.Word, StringComparison.OrdinalIgnoreCase)));
            int word = GUILayout.SelectionGrid(now, landWords, 3);
            if (word != now) g.Word = word == 0 ? "" : landWords[word];
        }

        private void DrawLandPicture(LandGround g)
        {
            int look = GUILayout.SelectionGrid((int)g.Look, UiTips.Tips(LandLooks, "Ground look:"), 2);
            if (look != (int)g.Look && (look != (int)LandGround.From.Own || g.Picture != null)) g.Look = (LandGround.From)look;
            else if (look != (int)g.Look) statusMessage = "Cut a picture from a map first, or choose a file.";
            if (cutFor == CutFor.Ground)
            {
                Wrap("Drag a box over a place that looks as you want, on the map at the left.");
                if (GUILayout.Button(Tip("Stop cutting"))) StopCutting();
                return;
            }
            if (GUILayout.Button(Tip("Cut it from this map"))) cutFor = CutFor.Ground;
            if (GUILayout.Button(Tip("Cut it from another game...", "Cut ground from another game"))) PickOtherWorld(CutFor.Ground);
            if (GUILayout.Button(Tip("From a picture file..."))) PickLandPicture();
        }

        private void PickLandPicture()
        {
            pickerExt = ".PNG|.JPG|.JPEG";
            StartPicker(PickerMode.OpenFile, "Choose a picture of the ground from above (.png or .jpg)", DefaultMapDir(), "", path =>
            {
                try
                {
                    PictureShape p = ReadPicture(path);
                    if (p == null || landEdit == null) return;
                    if (p.Width < 30 || p.Height < 30) { ShowMessage("The picture is too small", "It needs at least 30 x 30 points, better 200 x 200 or more."); return; }
                    landEdit.TakePicture(p.Pixels, p.Width, p.Height);
                    LandEdited();
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { ShowMessage("Could not read the picture", ex.Message); }
            });
        }

        /// <summary>A .ground file of somebody else goes into the own list.</summary>
        private void OpenGroundFile()
        {
            pickerExt = LandGround.Extension.ToUpperInvariant();
            StartPicker(PickerMode.OpenFile, "Open a ground (.ground)", DefaultMapDir(), "", path =>
            {
                try
                {
                    LandGround g = LandGround.FromFile(File.ReadAllBytes(path));
                    g.Own = true;
                    // The same ground a second time takes the place of the first.
                    if (g.Id.Length < 8) g.Id = Guid.NewGuid().ToString("N");
                    OwnLands.Save(g, OwnLands.Items.Find(x => x.Id == g.Id));
                    if (worldPainting.Paint.Grounds.Any(x => x.Id == g.Id)) worldPainting.Paint.Use(g);
                    paintId = g.Id;
                    DropSwatches();
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException
                    || ex is InvalidDataException) { ShowMessage("Could not open the ground", ex.Message); }
            });
        }

        private void KeepLand(WorldPaint paint)
        {
            landEdit.Name = landEdit.Name.Trim();
            LandGround g = landEdit;
            try { OwnLands.Save(g, landWas); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { ShowMessage("Could not keep the ground", ex.Message); return; }
            // Squares that have it already change with it.
            if (paint.Grounds.Any(x => x.Id == g.Id)) paint.Use(g);
            paintId = g.Id;
            DropSwatches();
            LeaveLandEdit();
        }

        private void AskDeleteLand()
        {
            LandGround g = landWas;
            ShowConfirm("Delete " + g.Name + "?", "The ground goes out of your list. Maps that have it keep it.", () =>
            {
                try { OwnLands.Delete(g); }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { ShowMessage("Could not delete the ground", ex.Message); return; }
                paintId = "plain";
                LeaveLandEdit();
            });
        }
    }
}
