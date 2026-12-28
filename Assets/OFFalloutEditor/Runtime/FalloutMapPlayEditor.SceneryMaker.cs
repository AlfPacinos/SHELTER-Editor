using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The New scenery screen: a picture of the user, or a changed copy of an object of the game, becomes scenery of its own.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const int LargestScenery = 600;
        private bool sceneryOpen, sceneryMirror, sceneryNoBack, sceneryBlocks = true, sceneryShots, sceneryFlat;
        private PictureShape sceneryFrom;
        private string sceneryFile = "", sceneryName = "", sceneryText = "", sceneryShownFor;
        private int scenerySize = 100, sceneryNear = 24, sceneryRight, sceneryDown, sceneriesMade;
        private Vector2 sceneryStand, sceneryScroll;
        private Texture2D sceneryShown;

        private void OpenSceneryMaker()
        {
            if (gameFs == null || protos == null || canvas.Art == null) { ShowMessage("Load the game folder first", "The picture gets the colours of the game, so the game folder must be loaded."); return; }
            if (moduleEdit != null) { ShowMessage("Close the cave module first", "Save or close the cave module you are editing first."); return; }
            sceneryOpen = true;
            sceneryShownFor = null;
        }

        private void PickScenery()
        {
            pickerExt = ".PNG|.JPG|.JPEG";
            StartPicker(PickerMode.OpenFile, "Choose a picture for the new scenery (.png or .jpg)", DefaultMapDir(), "", path =>
            {
                try
                {
                    PictureShape p = ReadPicture(path);
                    if (p == null) return;
                    TakeScenery(p, Path.GetFileNameWithoutExtension(path), "", Vector2.zero);
                    // A photo or drawing is mostly much larger than a thing in the game.
                    if (p.Height > 160 || p.Width > 200) scenerySize = Mathf.Max(1, Mathf.FloorToInt(100f * Mathf.Min(160f / p.Height, 200f / p.Width)));
                    sceneryNoBack = p.Pixels.All(c => c >> 24 == 255);
                    sceneryDown = 6;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { ShowMessage("Could not read the picture", ex.Message); }
            });
        }

        private void TakeScenery(PictureShape from, string file, string text, Vector2 stand)
        {
            sceneryFrom = from;
            sceneryFile = ArtImport.CleanName(file);
            sceneryName = file;
            sceneryText = text;
            sceneryStand = stand;
            sceneryMirror = sceneryNoBack = false;
            scenerySize = 100;
            sceneryRight = sceneryDown = 0;
            sceneryShownFor = null;
        }

        private void CopyChosenObject()
        {
            FrmFrame f = selectedProto == null ? null : canvas.Art.GetObjectFrame(selectedProto.Fid, placeRotation,
                0) ?? canvas.Art.GetObjectFrame(selectedProto.Fid, 0, 0);
            if (f == null) { ShowMessage("Choose an object first", "Go back to the map, click a picture in the strip under it, and come here again."); return; }
            string file = Path.GetFileNameWithoutExtension(canvas.Art.ResolveObjectArt(selectedProto.Fid) ?? "copy");
            TakeScenery(PictureShape.Of(f, canvas.Art.PaletteArgb), file, selectedProto.Description, new Vector2(f.ArtOffsetX + f.OffsetX,
                f.ArtOffsetY + f.OffsetY));
            sceneryName = selectedProto.Name;
            uint flags = (uint)selectedProto.Flags;
            sceneryBlocks = (flags & 0x10) == 0;
            sceneryShots = (flags & 0x80000000) != 0;
            sceneryFlat = (flags & 0x8) != 0;
        }

        /// <summary>The picture as it will be, and where it stands. Null when nothing of it is left or it is too large.</summary>
        private PictureShape MakeScenery(out Vector2Int stand)
        {
            stand = Vector2Int.zero;
            PictureShape p = sceneryNoBack ? sceneryFrom.WithoutBackground(sceneryNear) : sceneryFrom;
            float k = scenerySize / 100f;
            int w = Mathf.Max(1, Mathf.RoundToInt(p.Width * k)), h = Mathf.Max(1, Mathf.RoundToInt(p.Height * k));
            if (w > 2000 || h > 2000) return null;
            p = p.Sized(w, h);
            if (sceneryMirror) p = p.Mirrored();
            PictureShape cut = p.Trimmed(out int left, out int top);
            if (cut == null || cut.Width > LargestScenery || cut.Height > LargestScenery) return null;
            // The game puts the middle of the lowest row on the hex. Cutting empty edges off must not move the picture.
            float x = (sceneryMirror ? -sceneryStand.x : sceneryStand.x) * k + left + cut.Width / 2 - w / 2, y = sceneryStand.y * k - (h - top - cut.Height);
            stand = new Vector2Int(Mathf.RoundToInt(x) + sceneryRight, Mathf.RoundToInt(y) + sceneryDown);
            return cut;
        }

        private byte[] SceneryFrm(PictureShape p, Vector2Int stand)
        {
            return FrmPicture.Make(p.Pixels, p.Width, p.Height, canvas.Art.PaletteArgb, new FrmFrame { ArtOffsetX = stand.x, ArtOffsetY = stand.y }, false);
        }

        /// <summary>Like a plain thing of the game, with what the user ticked.</summary>
        private byte[] SceneryProto()
        {
            ProtoInfo like = protos.Catalog.First(p => SprayBrush.IsScenery(p) && !BuildingTemplate.IsBlocker(protos, p.Pid) && p.LightDistance == 0);
            byte[] raw = (byte[])gameFs.ReadFile("proto/scenery/" + like.FileName).Clone();
            uint flags = (sceneryBlocks ? 0u : 0x10u) | (sceneryShots || !sceneryBlocks ? 0xA0000000u : 0x20000000u) | (sceneryFlat ? 0x8u : 0u);
            FrmPicture.Be(raw, 0x14, unchecked((int)flags), 4);
            return raw;
        }

        private void AskAddScenery()
        {
            PictureShape p = MakeScenery(out Vector2Int stand);
            if (p == null) { ShowMessage("Not ready yet", "Nothing of the picture is left, or it is larger than " + LargestScenery + " x " + LargestScenery + " pixels. Change its size or its background."); return; }
            if (sceneryName.Trim().Length == 0) { ShowMessage("Not ready yet", "Type a name first."); return; }
            ShowConfirm("Add " + sceneryName.Trim() + " to the game?", "Close the game first.\n\nThe picture and a prototype go into " + gameFs.WriteFolder
                + ", at the end of the lists, so no number of your game changes.", () => AddScenery(p, stand));
        }

        private void AddScenery(PictureShape p, Vector2Int stand)
        {
            int pid;
            try
            {
                string file = sceneryFile.Length > 0 ? sceneryFile : "scenery";
                pid = PieceImport.AddScenery(new PieceImport.Side(gameFs, protos, canvas.Art), file, SceneryFrm(p, stand), SceneryProto(),
                    sceneryName.Trim(), sceneryText.Trim());
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException
                || ex is InvalidOperationException) { ShowMessage("The scenery was not added", ex.Message); return; }
            ReloadGameFolder();
            sceneriesMade++;
            sceneryOpen = false;
            var made = new PaletteEntry(PaletteKind.Object, pid);
            RememberUsed(made.Kind, made.Id);
            stripCategory = StripCategory.Recent;
            stripPage = 0;
            if (tool == ToolMode.Spray) tool = ToolMode.Object;
            TakeEntry(made);
            statusMessage = sceneryName.Trim() + " is in your game now, under Recent, and on the mouse: click the map to put it down.";
        }

        private void DropSceneryPicture()
        {
            if (sceneryShown != null) DestroyImmediate(sceneryShown);
            sceneryShown = null;
            sceneryShownFor = null;
        }
    }
}
