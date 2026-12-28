using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The Main menu art screen: another picture behind the main menu of the game or mod.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const string PrefMenuArt = "OFFalloutEditor.Play.MenuArt|";
        private static readonly string[] MenuViews = { "Normal", "Hi-Res Patch" };
        private static readonly string[] MenuRows = { "INTRO", "NEW GAME", "LOAD GAME", "OPTIONS", "CREDITS", "EXIT" };

        private bool menuArtOpen, menuPlates = true, menuMix = true, menuWide;
        private int menuView, menuZoom = 100, menuAcross = 50, menuDown = 50, menuArtWritten;
        private uint[] menuPixels;
        private int menuW, menuH;
        private string menuSource = "", menuShownFor = "";
        private Texture2D menuShown;
        private Vector2 menuScroll;

        private void OpenMenuArt()
        {
            if (gameFs == null || canvas.Art == null) { ShowMessage("Load the game folder first", "The picture gets the colours of the game, so the game folder must be loaded."); return; }
            if (moduleEdit != null) { ShowMessage("Close the cave module first", "Save or close the cave module you are editing first."); return; }
            menuShownFor = "";
            menuArtOpen = true;
        }

        private void PickMenuArt()
        {
            pickerExt = ".PNG|.JPG|.JPEG";
            StartPicker(PickerMode.OpenFile, "Choose a picture for the main menu (.png or .jpg)", DefaultMapDir(), "", path =>
            {
                try { ReadMenuArt(path); }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { ShowMessage("Could not read the picture", ex.Message); }
            });
        }

        private void ReadMenuArt(string path)
        {
            PictureShape p = ReadPicture(path);
            if (p == null) return;
            menuPixels = p.Pixels;
            menuW = p.Width; menuH = p.Height;
            menuSource = Path.GetFileName(path);
            menuZoom = 100;
            menuAcross = menuDown = 50;
            menuShownFor = "";
        }

        /// <summary>A PNG or JPG file. Null after a message when it is something else.</summary>
        private PictureShape ReadPicture(string path)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!tex.LoadImage(File.ReadAllBytes(path))) { ShowMessage("Could not read the picture", "It is not a PNG or JPG picture."); return null; }
                Color32[] px = tex.GetPixels32();
                int w = tex.width, h = tex.height;
                var rows = new uint[px.Length];
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        Color32 c = px[(h - 1 - y) * w + x];
                        rows[y * w + x] = (uint)c.a << 24 | (uint)c.r << 16 | (uint)c.g << 8 | c.b;
                    }
                return new PictureShape(rows, w, h);
            }
            finally { DestroyImmediate(tex); }
        }

        private FalloutGame MenuGame { get { return gameFs.IsFallout1 ? FalloutGame.Fallout1 : FalloutGame.Fallout2; } }

        /// <summary>The picture of the user as the game will show it.</summary>
        private MainMenuArt.Indexed MakeMenuArt(bool hiRes, int w, int h)
        {
            var cut = new MainMenuArt.Cut { Zoom = menuZoom / 100f, X = menuAcross / 100f, Y = menuDown / 100f };
            MainMenuArt.Indexed made = MainMenuArt.Colours(MainMenuArt.Fit(menuPixels, menuW, menuH, w, h, cut), w, h, canvas.Art.PaletteArgb, menuMix);
            MainMenuArt.Indexed plates = hiRes || !menuPlates ? null : MainMenuArt.Plates(gameFs, MenuGame);
            if (plates != null) MainMenuArt.Put(made, plates);
            return made;
        }

        private int MenuBigHeight { get { return menuWide ? MainMenuArt.WideHeight : MainMenuArt.BigHeight; } }

        private void DrawMenuArt()
        {
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, TopBarHeight - 26f), panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Back"))) { menuArtOpen = false; GUIUtility.ExitGUI(); }
            Divider();
            GUILayout.Label("Main menu art", accentStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(Tip("Choose picture..."), menuPixels == null ? accentStyleButton : GUI.skin.button)) { PickMenuArt(); GUIUtility.ExitGUI(); }
            GUI.enabled = menuPixels != null;
            if (GUILayout.Button(Tip("Put it in the game..."), menuPixels != null ? accentStyleButton : GUI.skin.button)) { AskWriteMenuArt(); GUIUtility.ExitGUI(); }
            GUI.enabled = WrittenMenuFiles().Count > 0;
            if (GUILayout.Button(Tip("Take it out again..."))) { AskRemoveMenuArt(); GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();

            float top = TopBarHeight - 24f, side = Mathf.Clamp(UiWidth * 0.28f, 250f, 360f);
            GUILayout.BeginArea(new Rect(0, top, side, UiHeight - top), panelStyle);
            menuScroll = GUILayout.BeginScrollView(menuScroll);
            DrawMenuArtSide();
            GUILayout.EndScrollView();
            KeepTip(); GUILayout.EndArea();
            DrawMenuArtPicture(new Rect(side + 8f, top + 4f, UiWidth - side - 16f, UiHeight - top - 12f));
        }

        private void DrawMenuArtSide()
        {
            GUILayout.Label("Show", accentStyle);
            menuView = GUILayout.SelectionGrid(menuView, UiTips.Tips(MenuViews, "MenuArt:"), 2, tabStyle);
            Mini(menuView == 0 ? "What the game shows without the Hi-Res Patch, 640 x 480." : "What the Hi-Res Patch shows. The place of the buttons is about right, not exact.");
            if (menuPixels == null)
            {
                GUILayout.Label("Now", accentStyle);
                Mini(MenuNowText(menuView == 1));
                Wrap("Click Choose picture... and pick a PNG or JPG. A size of 1280 x 960 or more looks best. You see it here before anything is written.");
                return;
            }
            GUILayout.Label("Your picture", accentStyle);
            Mini(menuSource + ", " + menuW + " x " + menuH + (menuW < MainMenuArt.BigWidth ? ". It is small, so it will look soft with the Hi-Res Patch." : ""));
            menuZoom = IntSlider("Zoom %", menuZoom, 100, 300);
            menuAcross = IntSlider("Left to right", menuAcross, 0, 100);
            menuDown = IntSlider("Top to bottom", menuDown, 0, 100);
            Mini("The picture fills the screen. What does not fit is cut off, and these choose what stays.");
            menuPlates = GUILayout.Toggle(menuPlates, Tip(" Plates behind the buttons"));
            menuMix = GUILayout.Toggle(menuMix, Tip(" Mix the colours"));
            menuWide = GUILayout.Toggle(menuWide, Tip(" Wide picture for the Hi-Res Patch"));
            Mini("The game has only 228 steady colours, so the picture looks a little rougher than your file.");
        }

        private string MenuNowText(bool hiRes)
        {
            FileOwner owner = gameFs.OwnerOf(hiRes ? MainMenuArt.HiRes : MainMenuArt.Normal, out string name);
            if (owner == FileOwner.None) return hiRes ? "This game has no picture for the Hi-Res Patch. The patch then uses the normal one." : "This game has no menu picture.";
            return "The picture of today comes from " + (owner == FileOwner.Data ? "the folder " + name : name) + ".";
        }

        private void DrawMenuArtPicture(Rect area)
        {
            bool hiRes = menuView == 1;
            string key = string.Join("|", gameFs.GetHashCode(), menuView, menuSource, menuW, menuZoom, menuAcross, menuDown,
                menuPlates, menuMix, menuWide, menuArtWritten);
            if (Event.current.type != EventType.Repaint) return;
            if (key != menuShownFor)
            {
                menuShownFor = key;
                // The preview of the large picture is made at half its size, so the sliders move freely.
                MainMenuArt.Indexed p = menuPixels == null ? MainMenuArt.Read(gameFs.ReadFile(hiRes ? MainMenuArt.HiRes : MainMenuArt.Normal))
                    : hiRes ? MakeMenuArt(true, MainMenuArt.BigWidth / 2, MenuBigHeight / 2)
                    : MakeMenuArt(false, MainMenuArt.Width, MainMenuArt.Height);
                if (menuShown != null) DestroyImmediate(menuShown);
                menuShown = p == null ? null : MenuTexture(p);
            }
            if (menuShown == null) { GUI.Label(area, "No picture.", miniStyle); return; }
            float scale = Mathf.Min(area.width / menuShown.width, area.height / menuShown.height);
            Rect at = new Rect(area.x, area.y, menuShown.width * scale, menuShown.height * scale);
            GUI.DrawTexture(at, menuShown, ScaleMode.StretchToFill, false);
            DrawMenuButtons(at, hiRes);
        }

        private Texture2D MenuTexture(MainMenuArt.Indexed p)
        {
            var px = new Color32[p.Pixels.Length];
            for (int y = 0; y < p.Height; y++)
                for (int x = 0; x < p.Width; x++)
                {
                    uint c = canvas.Art.PaletteArgb[p.Pixels[y * p.Width + x]];
                    px[(p.Height - 1 - y) * p.Width + x] = new Color32((byte)(c >> 16), (byte)(c >> 8), (byte)c, 255);
                }
            var tex = new Texture2D(p.Width, p.Height, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        private MainMenuArt.Indexed menuPlatePicture;
        private Texture2D menuPlateShown;
        private GameFileSystem menuPlatesFor;
        private GUIStyle menuRowStyle;

        /// <summary>The words of the six buttons, so nothing important ends up under them. The Hi-Res Patch lays its plates below them.</summary>
        private void DrawMenuButtons(Rect at, bool hiRes)
        {
            if (menuPlatesFor != gameFs)
            {
                menuPlatesFor = gameFs;
                if (menuPlateShown != null) DestroyImmediate(menuPlateShown);
                menuPlatePicture = MainMenuArt.Plates(gameFs, MenuGame);
                menuPlateShown = menuPlatePicture == null ? null : MenuTexture(menuPlatePicture);
            }
            if (menuPlatePicture == null) return;
            float s = at.height / MainMenuArt.Height;
            // Buttons at the right, as in Fallout 1, keep their distance to the right edge.
            float left = menuPlatePicture.X < MainMenuArt.Width / 2 ? at.x + menuPlatePicture.X * s : at.xMax - (MainMenuArt.Width - menuPlatePicture.X) * s;
            Rect plates = new Rect(left, at.y + menuPlatePicture.Y * s, menuPlatePicture.Width * s, menuPlatePicture.Height * s);
            if (hiRes) GUI.DrawTexture(plates, menuPlateShown, ScaleMode.StretchToFill, false);
            if (menuRowStyle == null)
                menuRowStyle = new GUIStyle(accentStyle) { alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow };
            menuRowStyle.fontSize = Mathf.Max(8, Mathf.RoundToInt(17f * s));
            float first = MenuGame == FalloutGame.Fallout1 ? 23f : 4f;
            for (int i = 0; i < MenuRows.Length; i++)
                GUI.Label(new Rect(plates.x, plates.y + (first + i * MainMenuArt.RowStep) * s, plates.width, 26f * s), MenuRows[i], menuRowStyle);
        }
    }
}
