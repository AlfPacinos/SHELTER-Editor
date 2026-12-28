using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The Stamp files screen: pictures of the ready-made stamps that come with M.U.C.K. and Gecko. A click puts one on the mouse.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const string PrefStampDir = "OFFalloutEditor.Play.StampFiles";
        private bool stampFilesOpen;
        private StampLibrary stampLibrary;
        private GameFileSystem stampLibraryFor;
        private StampLibrary.Set stampSet;
        private string stampShelf = "", stampSearch = "";
        private Vector2 stampShelfScroll, stampGridScroll;
        private readonly MapPreviewCache stampPictures = new MapPreviewCache(160);
        private int stampFilesPlaced, stampDrawn = -1;

        private void OpenStampFiles()
        {
            if (gameFs == null || protos == null) { ShowMessage("Load the game folder first", "A stamp is put together from pieces of the game's own, so the game folder must be loaded."); return; }
            if (moduleEdit != null) { ShowMessage("Close the cave module first", "Save or close the cave module you are editing first."); return; }
            CheckOtherGame();
            stampFilesOpen = true;
            string dir = PlayerPrefs.GetString(PrefStampDir, "");
            if ((stampLibrary == null || stampLibraryFor != gameFs) && Directory.Exists(dir)) LoadStampFiles(dir);
        }

        private void PickStampFolder()
        {
            StartPicker(PickerMode.GameFolder, "Choose the stamps folder of M.U.C.K. or Gecko", PlayerPrefs.GetString(PrefStampDir, ""), "", LoadStampFiles);
        }

        private void LoadStampFiles(string dir)
        {
            try
            {
                StampLibrary lib = StampLibrary.Open(dir);
                if (lib.Count == 0) { ShowMessage("No stamps there", "No stamp files (.json) were found in:\n" + dir + "\n\nWith M.U.C.K., choose its folder or the folder stamps in it."); return; }
                lib.Compare(gameFs, protos);
                stampOtherSet = null;
                stampLibrary = lib;
                stampLibraryFor = gameFs;
                stampPictures.Clear();
                PlayerPrefs.SetString(PrefStampDir, dir);
                ShowStampSet(lib.Sets.FirstOrDefault(s => s.Fit == StampLibrary.Fit.Yes) ?? lib.Sets.FirstOrDefault(s => s.Fit != StampLibrary.Fit.No));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { ShowMessage("Could not read the stamps", ex.Message); }
        }

        private void ShowStampSet(StampLibrary.Set set)
        {
            stampSet = set;
            stampShelf = "";
            stampGridScroll = Vector2.zero;
        }

        private List<StampLibrary.Item> StampsShown()
        {
            if (stampSet == null) return new List<StampLibrary.Item>();
            string find = stampSearch.Trim();
            bool Has(string text) { return text.IndexOf(find, StringComparison.OrdinalIgnoreCase) >= 0; }
            return stampSet.Items.Where(i => (stampShelf.Length == 0 || i.Shelf == stampShelf)
                && (find.Length == 0 || Has(i.Name) || Has(i.Shelf))).ToList();
        }

        private void DrawStampFiles()
        {
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, TopBarHeight - 26f), panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Back"))) { stampFilesOpen = false; GUIUtility.ExitGUI(); }
            Divider();
            GUILayout.Label("Stamp files", accentStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(Tip("Choose stamps folder..."))) { PickStampFolder(); GUIUtility.ExitGUI(); }
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();
            float top = TopBarHeight - 24f, side = Mathf.Clamp(UiWidth * 0.26f, 220f, 340f);
            // A game that was opened since has other pieces under the same numbers.
            bool ready = stampLibrary != null && stampLibraryFor == gameFs;
            GUILayout.BeginArea(new Rect(0, top, ready ? side : UiWidth, UiHeight - top), panelStyle);
            if (ready) DrawStampShelves();
            else
            {
                Wrap("M.U.C.K. and Gecko, two other map editors, come with ready-made buildings, ruins, junkyards and graveyards, cut from the maps of Fallout 1, Fallout 2 and total conversions. This screen shows them as pictures and puts them on your map.");
                Wrap("Click Choose stamps folder... and pick the folder of M.U.C.K., or its folder stamps. The files are only read.");
            }
            KeepTip(); GUILayout.EndArea();
            if (ready) DrawStampGrid(new Rect(side + 4f, top, UiWidth - side - 4f, UiHeight - top));
        }

        private void DrawStampShelves()
        {
            stampSearch = TextField("Find a stamp", stampSearch);
            stampShelfScroll = GUILayout.BeginScrollView(stampShelfScroll);
            foreach (StampLibrary.Set set in stampLibrary.Sets)
            {
                bool other = set.Fit == StampLibrary.Fit.No;
                string label = set.Name + " (" + set.Items.Count + ")" + (other ? ", other game" : "");
                if (GUILayout.Button(Tip(label, other ? "StampFiles:Other" : "StampFiles:Set"), set == stampSet ? accentStyleButton : GUI.skin.button))
                {
                    if (other) OpenOtherSet(set); else ShowStampSet(set);
                    GUIUtility.ExitGUI();
                }
                if (set != stampSet || set.Shelves.Count < 2) continue;
                foreach (string shelf in new[] { "" }.Concat(set.Shelves))
                {
                    bool on = GUILayout.Toggle(stampShelf == shelf, Tip(" " + (shelf.Length == 0 ? "All" : shelf), "StampFiles:Shelf"));
                    if (on && stampShelf != shelf) { stampShelf = shelf; stampGridScroll = Vector2.zero; }
                }
            }
            if (stampSet != null && stampSet.Fit == StampLibrary.Fit.Yes && stampSet.Mostly)
                Mini("The open mod changed some of the maps these come from, so a piece here and there can be another one. Look at the picture before you use it.");
            if (stampLibrary.Sets.Any(s => s.Fit == StampLibrary.Fit.No))
                Mini("Other game: these stamps are made of pieces of another game. Click one, choose that game, and the pieces you do not have are brought into yours.");
            GUILayout.EndScrollView();
        }

        private void DrawStampGrid(Rect area)
        {
            List<StampLibrary.Item> items = StampsShown();
            const float w = 214f, h = 180f;
            int columns = Mathf.Max(1, (int)((area.width - 20f) / w)), rows = (items.Count + columns - 1) / columns;
            if (items.Count == 0) { GUI.Label(new Rect(area.x + 12f, area.y + 12f, area.width - 24f, 60f), stampSet == null ? "None of these stamps is made for the open game." : "No stamp has this name.", wrapStyle); return; }
            MarkArea(GuideTarget.Pictures, area);
            stampGridScroll = GUI.BeginScrollView(area, stampGridScroll, new Rect(0f, 0f, columns * w, rows * h));
            StampLibrary.Item clicked = null;
            for (int row = Mathf.Max(0, (int)(stampGridScroll.y / h)); row < rows && row * h < stampGridScroll.y + area.height; row++)
                for (int i = row * columns; i < Mathf.Min(items.Count, (row + 1) * columns); i++)
                {
                    var cell = new Rect((i - row * columns) * w + 4f, row * h + 4f, w - 8f, h - 8f);
                    if (GUI.Button(cell, Tip("", "StampFiles:Place"))) clicked = items[i];
                    Texture2D picture = StampPicture(items[i], out string about);
                    if (picture != null) GUI.DrawTexture(new Rect(cell.x + 3f, cell.y + 3f, cell.width - 6f, 124f), picture, ScaleMode.ScaleToFit);
                    GUI.Label(new Rect(cell.x + 5f, cell.yMax - 43f, cell.width - 10f, 41f), items[i].Name + "\n" + about, miniStyle);
                }
            KeepTip();
            GUI.EndScrollView();
            if (clicked == null) return;
            MarkUsed(GuideTarget.Pictures);
            PlaceStampFile(clicked);
            GUIUtility.ExitGUI();
        }

        /// <summary>One new picture for each frame, so the list stays quick. Without roofs, to show the rooms.</summary>
        private Texture2D StampPicture(StampLibrary.Item item, out string about)
        {
            if (stampPictures.TryGet(item.Path, out Texture2D picture, out about)) return picture;
            if (Event.current.type != EventType.Repaint || stampDrawn == Time.frameCount) return null;
            stampDrawn = Time.frameCount;
            try
            {
                StampFile file = StampFile.Read(item.Path);
                picture = StampIsOther ? StampFile.Picture(file.ToMap(GameOf(otherSide.Fs), otherSide.Db, false), otherSide.Art, 400, 248)
                    : StampFile.Picture(file.ToMap(GameOf(gameFs), protos, false), canvas.Art, 400, 248);
                about = file.variants[0].objects.Count + " objects" + (file.variants[0].roof.Count > 0 ? ", " + file.variants[0].roof.Count + " squares of roof" : "");
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidDataException) { about = "cannot be read"; }
            stampPictures.Put(item.Path, picture, about);
            return picture;
        }


        private void PlaceStampFile(StampLibrary.Item item)
        {
            if (map == null) return;
            try
            {
                if (StampIsOther) { PlaceOtherStamp(item); return; }
                StampFile file = StampFile.Read(item.Path);
                int unknown = file.Unknown(protos);
                if (unknown > 0) { ShowMessage("This stamp cannot be put down here", unknown + " of its objects are not in the open game. It was made with a mod or for another game."); return; }
                PutOnMouse(item, file);
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidDataException) { ShowMessage("Could not read the stamp", ex.Message); }
        }

        private bool PutOnMouse(StampLibrary.Item item, StampFile file)
        {
            GroupClip clip = Stamps.ClipOf(file.ToMap(GameOf(gameFs), protos), protos, canvas.Art, null, null, gameFolder, true);
            if (clip == null) { ShowMessage("The stamp is empty", "This stamp has nothing in it that can be put down."); return false; }
            stampFilesOpen = false;
            StartPaste(clip);
            if (pasting != clip) return false;
            stampFilesPlaced++;
            statusMessage = item.Name + ": click the map to put it down. Esc or a right click stops." + (file.credit.Length > 0 ? " From " + file.credit : "");
            return true;
        }
    }
}
