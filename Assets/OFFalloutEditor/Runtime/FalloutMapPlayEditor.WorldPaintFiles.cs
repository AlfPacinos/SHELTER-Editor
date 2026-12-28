using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>World Map, Paint the map: pictures in and out, and the way into the game and back.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private void PickWorldPicture(WorldPaint paint)
        {
            pickerExt = ".PNG|.JPG|.JPEG";
            StartPicker(PickerMode.OpenFile, "Choose a picture for the world map (.png or .jpg)", DefaultMapDir(), "", path =>
            {
                try
                {
                    PictureShape p = ReadPicture(path);
                    if (p != null) paint.Lay(MainMenuArt.Fit(p.Pixels, p.Width, p.Height, paint.Width, paint.Height,
                        new MainMenuArt.Cut { Zoom = 1f, X = 0.5f, Y = 0.5f }));
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { ShowMessage("Could not read the picture", ex.Message); }
            });
        }

        private void SaveWorldPicture(WorldPaint paint)
        {
            pickerExt = ".PNG";
            StartPicker(PickerMode.SaveFile, "Save the world map as a picture (.png)", DefaultMapDir(), "worldmap.png", path =>
            {
                var t = new Texture2D(paint.Width, paint.Height, TextureFormat.RGB24, false);
                try
                {
                    Color32[] all = PaintColours(paint);
                    t.SetPixels32(Enumerable.Range(0, paint.Result.Length)
                        .Select(i => all[paint.Result[(paint.Height - 1 - i / paint.Width) * paint.Width + i % paint.Width]]).ToArray());
                    SafeFile.Write(path, t.EncodeToPNG(), false);
                    statusMessage = "Saved " + path;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { ShowMessage("Could not save the picture", ex.Message); }
                finally { Destroy(t); }
            });
        }

        private void AskSavePainting()
        {
            EndPaintStroke();
            if (encounterDirty || encounterChanged) { ShowMessage("Save the encounters first", "The World Map has changes under Encounters that are not saved. They go in the same file."); return; }
            List<string> wet = worldPainting.Drowned(worldLocations.Locations);
            string text = "Close the game first.\n\nThe painted parts go into " + gameFs.WriteFolder + ": the pictures of the map, where one cannot walk, and which ground each square has. "
                + "Painted squares get the random encounters of the nearest square with the same ground.\n\nEvery old file is kept, and Bring the old map back... undoes it all.";
            if (wet.Count > 0) text += "\n\nThese places are under water now, and nobody can reach them: " + string.Join(", ", wet.Take(8)) + (wet.Count > 8 ? " and " + (wet.Count - 8) + " more" : "") + ".";
            ShowConfirm("Put the map in the game?", text, SavePainting);
        }

        private void SavePainting()
        {
            int files;
            try { files = worldPainting.Save(gameFs); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException
                || ex is InvalidOperationException) { ShowMessage("The world map was not changed", ex.Message); return; }
            KeepPainting();
            WorldPictureChanged();
            if (files == 0) statusMessage = "The game already has this map.";
            else ShowMessage("The map is in the game", files + (files == 1 ? " file was" : " files were") + " written. Start a new game to see it: saved games remember their own world map.");
        }

        private void AskTakeOutPainting()
        {
            EndPaintStroke();
            if (encounterDirty || encounterChanged) { ShowMessage("Save the encounters first", "The World Map has changes under Encounters that are not saved. They go in the same file."); return; }
            ShowConfirm("Bring the old map back?", "Close the game first.\n\nThe game gets the map it had before your painting. Your painting stays here, so you can put it in again.", () =>
            {
                try { worldPainting.TakeOut(gameFs); }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { ShowMessage("Could not bring the old map back", ex.Message); return; }
                KeepPainting();
                WorldPictureChanged();
                statusMessage = "The game has its old world map again.";
            });
        }

        /// <summary>The other screens of the world map read the picture and the squares again.</summary>
        private void WorldPictureChanged()
        {
            if (worldMapTexture != null) Destroy(worldMapTexture);
            worldMapTexture = BuildWorldMapTexture(gameFs, canvas.Art);
            if (encounters != null) LoadEncounters();
        }
    }
}
