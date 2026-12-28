using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The screen "Pieces from other games": choose walls, scenery, containers and tiles of another game and add them to the open one.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private sealed class OtherPiece { public PaletteEntry Entry; public string Name; public bool New; }

        private static readonly string[] PieceKinds = { "Scenery", "Walls", "Containers", "Floor and roof tiles" };
        private bool piecesOpen, piecesOnlyNew = true;
        private int pieceKind, piecesAdded;
        private string pieceSearch = "";
        private List<OtherPiece> pieces;
        private readonly HashSet<PaletteEntry> piecesChosen = new HashSet<PaletteEntry>();
        private Vector2 pieceScroll;

        private void OpenPieces()
        {
            if (gameFs == null || protos == null) { ShowMessage("Load the game folder first", "The pieces are added to your game, so its folder must be loaded."); return; }
            if (moduleEdit != null) { ShowMessage("Close the cave module first", "Save or close the cave module you are editing first."); return; }
            CheckOtherGame();
            piecesOpen = true;
            pieces = null;
        }

        private void AskPieceGame()
        {
            AskOtherGame("Pieces of which game?", "The other game is only read. The pieces you choose are copied into your game.", () => { piecesChosen.Clear(); pieces = null; pieceScroll = Vector2.zero; });
        }

        /// <summary>Everything of the chosen kind, and if the open game has its picture.</summary>
        private void ListPieces()
        {
            pieces = new List<OtherPiece>();
            var mine = new PictureIndex(gameFs, canvas.Art);
            PictureIndex theirs = otherSide.Pictures;
            if (pieceKind == 3)
            {
                string[] names = theirs.Names("tiles");
                for (int i = 2; i < Mathf.Min(names.Length, MapConstants.ArtLimit); i++)
                {
                    string sign = PictureIndex.Sign(theirs.File("tiles", i));
                    if (sign != null) pieces.Add(new OtherPiece { Entry = new PaletteEntry(PaletteKind.Floor, i), Name = names[i].Replace(".frm", ""),
                        New = mine.Find("tiles", sign) < 0 });
                }
                return;
            }
            ObjectType type = pieceKind == 0 ? ObjectType.Scenery : pieceKind == 1 ? ObjectType.Wall : ObjectType.Item;
            string folder = pieceKind == 0 ? "scenery" : pieceKind == 1 ? "walls" : "items";
            foreach (ProtoInfo p in otherSide.Db.Catalog.Where(p => PidUtil.TypeOf(p.Pid) == (int)type && PieceImport.WhyNot(p) == null))
            {
                string sign = PictureIndex.Sign(theirs.File(folder, p.Fid & 0x0FFF));
                if (sign != null) pieces.Add(new OtherPiece { Entry = new PaletteEntry(PaletteKind.Object, p.Pid), Name = p.Name,
                    New = mine.Find(folder, sign) < 0 });
            }
        }

        private List<OtherPiece> PiecesShown()
        {
            string find = pieceSearch.Trim();
            return pieces.Where(p => (!piecesOnlyNew || p.New) && (find.Length == 0 || p.Name.IndexOf(find, StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
        }

        private void DrawPieces()
        {
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, TopBarHeight - 26f), panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Back"))) { piecesOpen = false; GUIUtility.ExitGUI(); }
            Divider();
            GUILayout.Label("Pieces from other games", accentStyle);
            GUILayout.FlexibleSpace();
            if (otherSide != null) GUILayout.Label(OtherName, miniStyle);
            if (GUILayout.Button(Tip("Choose other game..."))) { AskPieceGame(); GUIUtility.ExitGUI(); }
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();
            float top = TopBarHeight - 24f, side = Mathf.Clamp(UiWidth * 0.26f, 230f, 340f);
            bool ready = otherSide != null && gameFs != null && protos != null;
            GUILayout.BeginArea(new Rect(0, top, ready ? side : UiWidth, UiHeight - top), panelStyle);
            if (ready) DrawPieceChoices();
            else Wrap("Take walls, scenery, containers and floor tiles of another Fallout game or total conversion into your own, for example a sign of Sonora or a machine of Olympus.\n\n"
                + "Click Choose other game... and choose its folder. It is only read.\n\nThe pictures belong to the people who made that game: name them when you share your mod.");
            KeepTip(); GUILayout.EndArea();
            if (ready) DrawPieceGrid(new Rect(side + 4f, top, UiWidth - side - 4f, UiHeight - top));
        }

        private void DrawPieceChoices()
        {
            for (int i = 0; i < PieceKinds.Length; i++)
            {
                if (!GUILayout.Button(Tip(PieceKinds[i], "Pieces:Kind"), i == pieceKind ? accentStyleButton : GUI.skin.button) || i == pieceKind) continue;
                pieceKind = i;
                pieces = null;
                pieceScroll = Vector2.zero;
                GUIUtility.ExitGUI();
            }
            pieceSearch = TextField("Find a piece", pieceSearch);
            bool only = GUILayout.Toggle(piecesOnlyNew, Tip(" Only what my game does not have"));
            if (only != piecesOnlyNew) { piecesOnlyNew = only; pieceScroll = Vector2.zero; }
            GUILayout.Space(8);
            GUI.enabled = piecesChosen.Count > 0;
            if (GUILayout.Button(Tip("Add to my game..."), accentStyleButton, GUILayout.Height(30))) { AskAddPieces(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Choose none"))) piecesChosen.Clear();
            GUI.enabled = true;
            Mini(piecesChosen.Count == 0 ? "Click the pictures you want. You can choose as many as you like, of every kind." : Many(piecesChosen.Count, "piece", "pieces") + " chosen.");
            Mini("A script stays behind, because its number means another one in your game. Critters, weapons and other items cannot come along.");
            Mini("The pictures belong to the people who made " + OtherName + ". Name them when you share your mod.");
        }

        private void DrawPieceGrid(Rect area)
        {
            if (pieces == null)
            {
                GUI.Label(new Rect(area.x + 12f, area.y + 12f, area.width - 24f, 40f), "Comparing the pictures of both games...");
                // The line above is on the screen before the work begins.
                if (Event.current.type == EventType.Repaint && ++pieceWait > 1) { pieceWait = 0; ListPieces(); }
                return;
            }
            List<OtherPiece> shown = PiecesShown();
            const float w = 116f, h = 122f;
            int columns = Mathf.Max(1, (int)((area.width - 20f) / w)), rows = (shown.Count + columns - 1) / columns;
            if (shown.Count == 0) { GUI.Label(new Rect(area.x + 12f, area.y + 12f, area.width - 24f, 60f), "Nothing here. Take away the tick at Only what my game does not have to see everything."); return; }
            MarkArea(GuideTarget.Pictures, area);
            pieceScroll = GUI.BeginScrollView(area, pieceScroll, new Rect(0f, 0f, columns * w, rows * h));
            for (int row = Mathf.Max(0, (int)(pieceScroll.y / h)); row < rows && row * h < pieceScroll.y + area.height; row++)
                for (int i = row * columns; i < Mathf.Min(shown.Count, (row + 1) * columns); i++)
                {
                    OtherPiece p = shown[i];
                    var cell = new Rect((i - row * columns) * w + 3f, row * h + 3f, w - 6f, h - 6f);
                    bool on = piecesChosen.Contains(p.Entry);
                    if (on) DrawRect(new Rect(cell.x - 2f, cell.y - 2f, cell.width + 4f, cell.height + 4f), ThemeAccent);
                    if (GUI.Button(cell, Tip("", "Pieces:Choose")))
                    {
                        if (on) piecesChosen.Remove(p.Entry); else piecesChosen.Add(p.Entry);
                        MarkUsed(GuideTarget.Pictures);
                    }
                    Texture2D picture = PiecePicture(p.Entry);
                    if (picture != null) DrawPicture(picture, new Rect(cell.x + 5f, cell.y + 5f, cell.width - 10f, 84f));
                    GUI.Label(new Rect(cell.x + 4f, cell.yMax - 24f, cell.width - 8f, 20f), p.Name, miniStyle);
                }
            KeepTip();
            GUI.EndScrollView();
        }

        private int pieceWait;

        private Texture2D PiecePicture(PaletteEntry p)
        {
            if (p.Kind != PaletteKind.Object) return otherThumbs.ForTile(otherSide.Art, p.Id);
            return otherSide.Db.TryGet(p.Id, out ProtoInfo info) ? otherThumbs.ForObject(otherSide.Art, info.Fid, 0) : null;
        }

        /// <summary>In the middle, smaller when it does not fit, never larger.</summary>
        private static void DrawPicture(Texture2D t, Rect area)
        {
            float k = Mathf.Min(1f, Mathf.Min(area.width / t.width, area.height / t.height)), w = t.width * k, h = t.height * k;
            GUI.DrawTexture(new Rect(area.center.x - w * 0.5f, area.center.y - h * 0.5f, w, h), t);
        }

        private void AskAddPieces()
        {
            PieceImport import = Importer();
            List<PaletteEntry> chosen = piecesChosen.ToList();
            PieceImport.Plan plan = import.Make(chosen.Where(p => p.Kind == PaletteKind.Object).Select(p => p.Id), chosen
                .Where(p => p.Kind != PaletteKind.Object).Select(p => p.Id), true);
            // Here a tile is chosen for its picture: one that looks similar is no help.
            if (plan.Nearest.Count > 0)
            {
                ShowMessage("There is no room for these tiles", "A map can only use " + MapConstants.ArtLimit + " different floor and roof tiles, and your game has room for " + import.Room("tiles")
                    + " more. Choose " + Many(plan.Nearest.Count, "tile", "tiles") + " less.");
                return;
            }
            if (plan.Refused.Count > 0) { ShowMessage("Some pieces cannot come along", string.Join("\n", plan.Refused.Values.Distinct())); return; }
            if (plan.Empty) { FinishPieces(plan, chosen); return; }
            ShowConfirm("Add " + Many(chosen.Count, "piece", "pieces") + " to your game?", "Close the game first.\n\n" + PlanText(import, plan), () => { if (BringOver(import, plan)) FinishPieces(plan, chosen); });
        }

        /// <summary>The new pieces wait in front under Recent, and the first one is on the mouse.</summary>
        private void FinishPieces(PieceImport.Plan plan, List<PaletteEntry> chosen)
        {
            var mine = new List<PaletteEntry>();
            foreach (PaletteEntry p in chosen)
                if (p.Kind != PaletteKind.Object ? plan.Tiles.TryGetValue(p.Id, out int id)
                    : plan.Pids.TryGetValue(p.Id, out id)) mine.Add(new PaletteEntry(p.Kind, id));
            foreach (PaletteEntry p in Enumerable.Reverse(mine)) RememberUsed(p.Kind, p.Id);
            piecesChosen.Clear();
            piecesOpen = false;
            piecesAdded += mine.Count;
            pieces = null;
            if (mine.Count == 0) return;
            stripCategory = StripCategory.Recent;
            stripPage = 0;
            TakeEntry(mine[0]);
            statusMessage = Many(mine.Count, "piece is", "pieces are") + " in your game now, in front under Recent. The first one is on the mouse: click the map to put it down.";
        }
    }
}
