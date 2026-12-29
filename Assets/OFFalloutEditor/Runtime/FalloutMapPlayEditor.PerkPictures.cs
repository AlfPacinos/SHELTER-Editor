using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The pictures of the perks: the list of the game to choose from, and new ones from a PNG.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        /// <summary>The size of the pictures the game came with.</summary>
        private const int PerkPictureWide = 140, PerkPictureHigh = 117;
        private bool perkPicking;
        private List<string> perkPictureNames;
        private readonly Dictionary<int, Texture2D> perkPictures = new Dictionary<int, Texture2D>();
        private int perkLoads;

        private List<string> PerkPictures
        {
            get
            {
                if (perkPictureNames != null) return perkPictureNames;
                byte[] list = gameFs.ReadFile(PerkBook.PictureList);
                return perkPictureNames = list == null ? new List<string>() : ProtoDatabase.SplitLines(list).Select(l => l.Trim().Split(' ', '\t',
                    ';', ',')[0]).ToList();
            }
        }

        private Texture2D PerkPicture(int number)
        {
            if (number < 0 || number >= PerkPictures.Count || canvas.Art == null) return null;
            if (perkPictures.TryGetValue(number, out Texture2D t)) return t;
            // A few in a frame, so that the list opens at once.
            if (Event.current.type != EventType.Repaint || perkLoads++ > 12) return null;
            FrmAnimation a = FrmAnimation.Read(gameFs.ReadFile("art/skilldex/" + PerkPictures[number].ToLowerInvariant()));
            return perkPictures[number] = a == null ? null : SpriteThumbnails.FromFrame(a.Dirs[0][0], canvas.Art.PaletteArgb);
        }

        private void DropPerkPictures()
        {
            foreach (Texture2D t in perkPictures.Values) if (t != null) DestroyImmediate(t);
            perkPictures.Clear();
            perkPictureNames = null;
        }

        private void DrawPerkPictures(float width)
        {
            if (Event.current.type == EventType.Layout) perkLoads = 0;
            GUILayout.BeginHorizontal();
            GUILayout.Label("Click a picture for " + perkBook.Name(selPerk), accentStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(Tip("Add my own picture..."))) { AddPerkPicture(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Cancel", "Cancel perk picture"))) { perkPicking = false; GUIUtility.ExitGUI(); }
            GUILayout.EndHorizontal();
            const float wide = 118f, high = 98f;
            int across = Mathf.Max(1, (int)(width / (wide + 4f))), now = perkBook.Value(selPerk, "Image", -1);
            for (int i = 0; i < PerkPictures.Count; i++)
            {
                if (i % across == 0) GUILayout.BeginHorizontal();
                Rect r = GUILayoutUtility.GetRect(wide, high, GUILayout.Width(wide), GUILayout.Height(high));
                if (GUI.Button(r, Tip("", "Perk picture"), i == now ? accentStyleButton : GUI.skin.button)) { TakePerkPicture(i); GUIUtility.ExitGUI(); }
                bool seen = r.yMax > perkEditScroll.y && r.y < perkEditScroll.y + UiHeight;
                Texture2D t = seen ? PerkPicture(i) : null;
                if (t != null) DrawPicture(t, new Rect(r.x + 4f, r.y + 4f, wide - 8f, high - 24f));
                GUI.Label(new Rect(r.x + 4f, r.yMax - 20f, wide - 8f, 18f), i + "  "
                    + Path.GetFileNameWithoutExtension(PerkPictures[i]).ToLowerInvariant(), i == now ? wrapStyle : miniStyle);
                if (i % across == across - 1 || i == PerkPictures.Count - 1) { GUILayout.FlexibleSpace(); GUILayout.EndHorizontal(); }
            }
        }

        private void TakePerkPicture(int number)
        {
            int id = selPerk;
            EditPerks(() => perkBook.Set(id, "Image", number));
            perkPicking = false;
        }

        /// <summary>A PNG or JPG goes into the game at once, at the end of the list: the other pictures keep their numbers.</summary>
        private void AddPerkPicture()
        {
            pickerExt = ".PNG|.JPG|.JPEG";
            StartPicker(PickerMode.OpenFile, "Choose a picture (.png or .jpg)", DefaultMapDir(), "", path =>
            {
                try
                {
                    PictureShape p = ReadPicture(path);
                    if (p == null) return;
                    PlayerPrefs.SetString(PrefLastDir, Path.GetDirectoryName(path) ?? "");
                    ShowConfirm("Add this picture to the game?", Path.GetFileName(path) + " becomes a picture of " + PerkPictureWide + " x " + PerkPictureHigh
                        + " in the colours of the game, at the end of skilldex.lst. It is written into " + gameFs.WriteFolder + ".", () => WritePerkPicture(p, path));
                }
                catch (Exception ex) { ShowMessage("Could not read the picture", ex.Message); }
            });
        }

        private void WritePerkPicture(PictureShape p, string path)
        {
            try
            {
                int number = PerkArt.Add(gameFs, p.Pixels, p.Width, p.Height, canvas.Art.PaletteArgb, PerkPictureWide, PerkPictureHigh,
                    Path.GetFileNameWithoutExtension(path));
                DropPerkPictures();
                TakePerkPicture(number);
            }
            catch (Exception ex) { ShowMessage("Could not add the picture", ex.Message); }
        }
    }

    /// <summary>Writes a new perk picture into the game.</summary>
    public static class PerkArt
    {
        public static int Add(GameFileSystem fs, uint[] pixels, int w, int h, uint[] palette, int wide, int high, string name)
        {
            byte[] list = fs.ReadFile(PerkBook.PictureList);
            if (list == null) throw new FileNotFoundException("The game has no " + PerkBook.PictureList + ".");
            // The names of the game have eight letters at most.
            string clean = new string(name.ToLowerInvariant().Where(c => c >= 'a' && c <= 'z' || c >= '0' && c <= '9').Take(6).ToArray()), file;
            if (clean.Length == 0) clean = "perk";
            List<string> lines = ProtoDatabase.SplitLines(list).ToList();
            int n = 0;
            do file = clean + (n++ == 0 ? "" : n.ToString()) + ".frm";
            while (fs.FileExists("art/skilldex/" + file) || lines.Any(l => l.Trim().StartsWith(file, StringComparison.OrdinalIgnoreCase)));
            var cut = new MainMenuArt.Cut { Zoom = 1f, X = 0.5f, Y = 0.5f };
            MainMenuArt.Indexed made = MainMenuArt.Colours(MainMenuArt.Fit(pixels, w, h, wide, high, cut), wide, high, palette, true);
            GameList.Write(fs, "art/skilldex/" + file, MainMenuArt.ToFrm(made), true, false);
            GameList.Append(fs, PerkBook.PictureList, new[] { file });
            return ProtoDatabase.SplitLines(fs.ReadFile(PerkBook.PictureList)).ToList().FindLastIndex(l => l.Trim().Equals(file,
                StringComparison.OrdinalIgnoreCase));
        }
    }
}
