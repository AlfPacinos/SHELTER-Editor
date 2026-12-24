using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Tilesets screen: pictures that are not in the game yet. They are added to the game's lists, then used like any sprite.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        /// <summary>A picture waiting to be added. A PNG keeps its pixels, so its FRM can be made again for another sprite to work like.</summary>
        private sealed class WaitingPicture
        {
            public NewPicture New;
            public uint[] Pixels;
            public int Width, Height;
            public string Wrong = "";
            public Texture2D Shown;
        }

        private static readonly string[] PictureKinds = { Tileset.Wall, Tileset.Tile, NewPicture.Door };
        private static readonly string[] PictureKindNames = { "Wall or window", "Floor or roof tile", "Door" };
        private bool picturesOpen;
        private readonly List<WaitingPicture> waiting = new List<WaitingPicture>();

        private bool HasPicture(TilesetPicture p) { return p.Kind == Tileset.Tile ? Names.Tiles.ContainsKey(p.Name) : p.Kind == Tileset.Wall ? Names.Walls.ContainsKey(p.Name) : Names.Scenery.ContainsKey(p.Name); }

        private void DrawPicturesPanel()
        {
            Section("New pictures");
            Wrap("Add your own art to the game: PNG or FRM for walls and tiles, FRM for doors. Each picture works like a sprite of the game you choose: it stands on the same spot, blocks the same and is made of the same stuff. Tiles are " + FrmPicture.TileWidth + " x " + FrmPicture.TileHeight + " pixels.");
            Mini("Room left in the game: " + ArtImport.Room(gameFs, Tileset.Wall) + " walls, " + ArtImport.Room(gameFs, Tileset.Tile) + " tiles, " + ArtImport.Room(gameFs, NewPicture.Door) + " doors.");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("Add a PNG..."))) { PickPicture(".PNG"); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Add an FRM..."))) { PickPicture(".FRM"); GUIUtility.ExitGUI(); }
            GUILayout.EndHorizontal();
            for (int i = 0; i < waiting.Count; i++) DrawWaitingPicture(waiting[i], i);
            if (waiting.Count == 0) return;
            GUILayout.Space(6);
            if (GUILayout.Button(Tip("Add them to the game..."), accentStyleButton)) { AskAddPictures(); GUIUtility.ExitGUI(); }
        }

        private void DrawWaitingPicture(WaitingPicture w, int index)
        {
            NewPicture p = w.New;
            GUILayout.BeginVertical(boxStyle);
            GUILayout.BeginHorizontal();
            Rect shown = GUILayoutUtility.GetRect(96f, 96f, GUILayout.ExpandWidth(false));
            if (w.Shown != null && Event.current.type == EventType.Repaint) DrawSprite(shown, w.Shown);
            GUILayout.BeginVertical();
            GUILayout.BeginHorizontal();
            GUILayout.Label(p.Source, boldStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(Tip("x", "Remove picture"), GUILayout.Width(24f))) { DropWaiting(w); GUIUtility.ExitGUI(); }
            GUILayout.EndHorizontal();
            p.Name = ArtImport.CleanName(TextField("Name in the game", p.Name));
            int kind = Pick("pickind" + index, Array.IndexOf(PictureKinds, p.Kind), PictureKindNames, 0);
            if (PictureKinds[kind] != p.Kind) { p.Kind = PictureKinds[kind]; p.Like = ""; MakePicture(w); GUIUtility.ExitGUI(); }
            GUILayout.EndVertical();
            if (p.Kind != Tileset.Tile)
            {
                GUILayout.BeginVertical(GUILayout.Width(84f));
                Mini("Works like");
                Slot(GUILayoutUtility.GetRect(70f, 84f, GUILayout.ExpandWidth(false)), false, new[] { p.Like }, n => { p.Like = n; MakePicture(w); }, "the sprite of the game this one works like");
                GUILayout.EndVertical();
            }
            GUILayout.EndHorizontal();
            if (w.Wrong.Length > 0) GUILayout.Label(w.Wrong, accentStyle);
            GUILayout.EndVertical();
        }

        private void DropWaiting(WaitingPicture w)
        {
            if (w.Shown != null) DestroyImmediate(w.Shown);
            waiting.Remove(w);
        }

        private void PickPicture(string extension)
        {
            pickerExt = extension;
            StartPicker(PickerMode.OpenFile, "Add a picture (" + extension.ToLowerInvariant() + ")", DefaultMapDir(), "", path =>
            {
                try { AddWaiting(path); }
                catch (Exception ex) { ShowMessage("Could not read the picture", ex.Message); }
            });
        }

        private void AddWaiting(string path)
        {
            byte[] data = File.ReadAllBytes(path);
            var w = new WaitingPicture { New = new NewPicture { Source = Path.GetFileName(path), Name = ArtImport.CleanName(Path.GetFileNameWithoutExtension(path)) } };
            if (path.EndsWith(".frm", StringComparison.OrdinalIgnoreCase))
            {
                string bad = FrmPicture.Problem(data, false, out w.Width, out w.Height);
                if (bad != null) throw new InvalidDataException(bad);
                w.New.Frm = data;
            }
            else
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!tex.LoadImage(data)) { DestroyImmediate(tex); throw new InvalidDataException("It is not a PNG picture."); }
                if (tex.width > 600 || tex.height > 600) { int tw = tex.width, th = tex.height; DestroyImmediate(tex); throw new InvalidDataException("The picture is " + tw + " x " + th + " pixels. The largest a sprite can be here is 600 x 600; walls of the game are about 70 x 160."); }
                w.Width = tex.width; w.Height = tex.height;
                Color32[] px = tex.GetPixels32();
                w.Pixels = new uint[px.Length];
                for (int y = 0; y < w.Height; y++)
                    for (int x = 0; x < w.Width; x++)
                    {
                        Color32 c = px[(w.Height - 1 - y) * w.Width + x];
                        w.Pixels[y * w.Width + x] = (uint)c.a << 24 | (uint)c.r << 16 | (uint)c.g << 8 | c.b;
                    }
                DestroyImmediate(tex);
            }
            if (w.Width == FrmPicture.TileWidth && w.Height == FrmPicture.TileHeight) w.New.Kind = Tileset.Tile;
            waiting.Add(w);
            MakePicture(w);
        }

        /// <summary>Makes the FRM of a PNG for its kind and the sprite it works like, and its picture for the list.</summary>
        private void MakePicture(WaitingPicture w)
        {
            NewPicture p = w.New;
            w.Wrong = "";
            bool tile = p.Kind == Tileset.Tile;
            FrmFrame like = null;
            if (tile) like = canvas.Art.GetTileFrame(Names.Tiles.Values.FirstOrDefault(t => { FrmFrame f = canvas.Art.GetTileFrame(t); return f != null && f.Width == FrmPicture.TileWidth && f.Height == FrmPicture.TileHeight; }));
            else if (Names.Building.TryGetValue(p.Like, out ProtoInfo proto)) like = canvas.Art.GetObjectFrame(proto.Fid, 0, 0);
            if (w.Pixels != null)
            {
                p.Frm = null;
                if (p.Kind == NewPicture.Door) w.Wrong = "A door opens, so it needs an FRM with all its frames, not a PNG.";
                else if (tile && (w.Width != FrmPicture.TileWidth || w.Height != FrmPicture.TileHeight)) w.Wrong = FrmPicture.SizeProblem(w.Width, w.Height);
                else p.Frm = FrmPicture.Make(w.Pixels, w.Width, w.Height, canvas.Art.PaletteArgb, like, tile);
            }
            if (w.Wrong.Length == 0 && !tile && like == null) w.Wrong = "Choose the " + (p.Kind == NewPicture.Door ? "door" : "wall") + " it works like: pick one on the right, then click the slot.";
            if (p.Frm == null) return;
            var frame = new FrmFrame { Width = w.Width, Height = w.Height, Pixels = p.Frm.Skip(0x4A).Take(w.Width * w.Height).ToArray() };
            if (w.Shown != null) DestroyImmediate(w.Shown);
            w.Shown = SpriteThumbnails.FromFrame(frame, canvas.Art.PaletteArgb);
        }

        /// <summary>Puts the pictures a shared tileset brings, and this game lacks, in the waiting list.</summary>
        private void ShowTilesetPictures()
        {
            foreach (WaitingPicture old in waiting.ToList()) DropWaiting(old);
            foreach (TilesetPicture t in tileset.Pictures.Where(t => !HasPicture(t)))
            {
                var w = new WaitingPicture { New = new NewPicture { Name = t.Name, Kind = PictureKinds.Contains(t.Kind) ? t.Kind : Tileset.Wall, Like = t.Like, Source = tileset.Name + ": " + t.Name } };
                try { w.New.Frm = Convert.FromBase64String(t.Frm); } catch (FormatException) { w.New.Frm = new byte[0]; }
                string bad = FrmPicture.Problem(w.New.Frm, false, out w.Width, out w.Height);
                if (bad != null) { w.Wrong = bad; w.New.Frm = null; } else MakePicture(w);
                waiting.Add(w);
            }
            picturesOpen = true;
        }

        private void AskAddPictures()
        {
            List<string> wrong = waiting.Where(w => w.Wrong.Length > 0).Select(w => w.New.Source + ": " + w.Wrong).ToList();
            if (wrong.Count == 0) wrong = ArtImport.Problems(gameFs, Names, waiting.Select(w => w.New).ToList());
            if (wrong.Count > 0) { ShowMessage("Not ready yet", string.Join("\n", wrong)); return; }
            ShowConfirm("Add " + waiting.Count + " picture(s) to the game?",
                "Close the game and the map editor of the game first.\n\nThe pictures are written into " + gameFs.WriteFolder + ", and a line for each goes at the end of the game's lists. No old line moves, so your maps stay right. The old lists are kept as .bak, .bak.2 and so on (up to 5 copies).\n\nThis cannot be undone here. A mod that uses these pictures must bring the new files too.", AddPictures);
        }

        private void AddPictures()
        {
            List<string> files;
            List<NewPicture> added = waiting.Select(w => w.New).ToList();
            try { files = ArtImport.Write(gameFs, Names, added); }
            catch (Exception ex) { ShowMessage("The pictures were not added", ex.Message); return; }
            foreach (WaitingPicture w in waiting.ToList()) DropWaiting(w);
            if (tileset != null)
            {
                foreach (NewPicture p in added)
                {
                    tileset.Pictures.RemoveAll(t => t.Name == p.Name && t.Kind == p.Kind);
                    tileset.Pictures.Add(new TilesetPicture { Name = p.Name, Kind = p.Kind, Like = p.Like, Frm = Convert.ToBase64String(p.Frm) });
                }
                TouchTileset();
            }
            ReloadGameFolder();
            picturesOpen = false;
            spriteTab = added[0].Kind == Tileset.Tile ? 2 : added[0].Kind == Tileset.Wall ? 0 : 1;
            spriteSearch = chosenSprite = added[0].Name;
            ShowMessage("Pictures added", added.Count + " picture(s) are in the game now. Find them by name in the sprite list." + (tileset != null ? " The tileset keeps a copy: save it to share them." : "")
                + "\n\nFiles written in " + gameFs.WriteFolder + ". A mod that uses the pictures must bring all of them:\n" + string.Join("\n", files));
        }
    }
}
