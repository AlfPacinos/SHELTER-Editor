using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The start screen: name, version, the usual first steps and the game folder in use.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        public const string Version = "0.6.7.16";
        public const string IconResource = "ShelterIcon";
        private const string PrefShowIntro = "OFFalloutEditor.Play.ShowIntro", PrefLastMap = "OFFalloutEditor.Play.LastMap";
        private const float IntroButtonHeight = 32f;

        private bool introOpen, showIntroAtStart = true;
        private bool recoveryOpen;
        private string lastMapPath = "";
        private Texture2D introIcon, introPattern;
        private GUIStyle introTitle, introText, introSmall;

        /// <summary>Shown at start, unless it is turned off.</summary>
        private void OpenIntroAtStart()
        {
            showIntroAtStart = PlayerPrefs.GetInt(PrefShowIntro, 1) != 0;
            if (showIntroAtStart) OpenIntro();
        }

        private void OpenIntro()
        {
            lastMapPath = PlayerPrefs.GetString(PrefLastMap, "");
            if (lastMapPath.Length > 0 && !File.Exists(lastMapPath)) lastMapPath = "";
            LoadRecentMaps();
            helpOpen = false;
            introOpen = true;
        }

        private static void RememberMap(string path)
        {
            if (string.IsNullOrEmpty(path) || !path.EndsWith(".map", StringComparison.OrdinalIgnoreCase)) return;
            PlayerPrefs.SetString(PrefLastMap, path);
            SessionStore.RememberRecent(path);
        }

        private void EnsureIntroStyles()
        {
            if (introTitle != null) return;
            introTitle = new GUIStyle(accentStyle) { fontSize = 34, alignment = TextAnchor.UpperCenter, wordWrap = false };
            introText = new GUIStyle(wrapStyle) { fontSize = 14, alignment = TextAnchor.UpperCenter };
            introSmall = new GUIStyle(miniWrap) { alignment = TextAnchor.UpperCenter };
            introIcon = Resources.Load<Texture2D>(IconResource);
        }

        private void DrawIntro()
        {
            EnsureIntroStyles();
            Event e = Event.current;
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape) { introOpen = false; e.Use(); return; }
            DrawIntroPattern();
            float w = Mathf.Min(900f, UiWidth - 40f), h = Mathf.Min(554f, UiHeight - 40f), left = Mathf.Round(w * 0.46f);
            Rect box = new Rect(Mathf.Round((UiWidth - w) * 0.5f), Mathf.Round((UiHeight - h) * 0.5f), w, h);
            DrawRect(new Rect(box.x - 1f, box.y - 1f, box.width + 2f, box.height + 2f), ThemeAccent);
            DrawRect(box, ThemePanel);
            DrawRect(new Rect(box.x, box.y, left, box.height), ThemeBg);

            float size = Mathf.Min(190f, h - 260f), x = box.x + 16f, inner = left - 32f, y = box.y + 34f;
            if (introIcon != null && size > 40f) GUI.DrawTexture(new Rect(box.x + (left - size) * 0.5f, y, size, size), introIcon, ScaleMode.ScaleToFit, true);
            y += size + 14f;
            GUI.Label(new Rect(x, y, inner, 44f), "S.H.E.L.T.E.R.", introTitle);
            GUI.Label(new Rect(x, y + 48f, inner, 40f), "Scripted Hex Editor for Laying out\nTerrain, Encounters and Rooms", introText);
            GUI.Label(new Rect(x, y + 94f, inner, 20f), "Version " + Version, introText);
            GUI.Label(new Rect(x, box.yMax - 52f, inner, 46f), "Fan-made. Needs your own copy of Fallout 1 or 2. Not affiliated with or endorsed by Bethesda or Interplay.", introSmall);

            GUILayout.BeginArea(new Rect(box.x + left + 24f, box.y + 24f, w - left - 48f, h - 36f));
            introScroll = GUILayout.BeginScrollView(introScroll);
            DrawIntroButtons();
            GUILayout.EndScrollView();
            KeepTip(); GUILayout.EndArea();
        }

        private void DrawIntroButtons()
        {
            GUILayout.Label("Start", accentStyle);
            if (dirty && IntroButton("Back to " + map.Name + " (not saved)", "Back to my map", true)) introOpen = false;
            if (lastMapPath.Length > 0 && IntroButton("Continue " + Path.GetFileName(lastMapPath), "Continue", !dirty)) { introOpen = false; OpenOrShow(lastMapPath); }
            if (!dirty) foreach (string recent in recentMaps.Take(4))
            {
                if (recent == lastMapPath) continue;
                string path = recent;
                if (IntroButton("Recent: " + Path.GetFileName(path), "Recent:Open", false)) { introOpen = false; OpenOrShow(path); }
            }
            if (IntroButton("Tutorial", "Tutorial", false)) OpenTutorial();
            if (IntroButton("New map", "New", !dirty && lastMapPath.Length == 0)) { introOpen = false; CreateMap(newMapGame); OfferGround(); }
            if (IntroButton("Open a map file...", "Open Map...", false)) OpenMapDialog();
            GUI.enabled = gameFs != null;
            if (IntroButton("Open one of the game's maps...", "Open from Game...", false)) { introOpen = false; showGameMapPicker = false; OpenGameMaps(); }
            if (IntroButton("New encounter map...", "Encounter planner...", false)) { introOpen = false; OpenEncounterPlanner(); }
            if (IntroButton("Start a new mod...", "Start new mod...", false)) OpenMods();
            if (IntroButton("World map", "World Map", false)) { introOpen = false; OpenWorldMapEditor(); }
            GUI.enabled = true;
            if (IntroButton("Cache...", "Cache...", false)) { introOpen = false; OpenCache(); }
            if (IntroButton("Options...", "Options...", false)) { introOpen = false; OpenOptions(true); }
            if (IntroButton("Report a problem...", "Report a problem...", false)) AskErrorReport();
            if (IntroButton("How to use the editor", "Help (F1)", false)) { introOpen = false; OpenHelp(null); }
            if (IntroButton("What's new...", "What's new...", false)) { introOpen = false; OpenWhatsNew(); }
            string snapDir = Path.Combine(Application.persistentDataPath, "Autosave");
            var snaps = MapRecovery.ListSnapshots(snapDir);
            if (snaps.Count > 0)
            {
                if (IntroButton("Recover unsaved work (" + snaps.Count + ")", "Recover unsaved work", false)) recoveryOpen = !recoveryOpen;
                if (recoveryOpen)
                {
                    foreach (string snap in snaps)
                    {
                        string full = Path.Combine(snapDir, snap);
                        string src = MapRecovery.ReadSourcePath(full);
                        GUILayout.Label(snap + (src != null ? "  -  " + src : ""));
                        if (GUILayout.Button(Tip("Open this snapshot")))
                        {
                            string target = full;
                            if (dirty)
                                ShowConfirm("Unsaved changes", "The current map has unsaved changes. Open the snapshot anyway? Unsaved changes will be lost.", () =>
                                {
                                    recoveryOpen = false;
                                    introOpen = false;
                                    OpenRecoverySnapshot(target);
                                });
                            else
                            {
                                recoveryOpen = false;
                                introOpen = false;
                                OpenRecoverySnapshot(target);
                            }
                            GUIUtility.ExitGUI();
                        }
                    }
                }
            }

            GUILayout.Space(12);
            GUILayout.Label("Fallout folder", accentStyle);
            GUILayout.Label(gameFs == null ? "None yet. Choose the folder that holds master.dat to see the game's art and maps."
                : gameFolder + "\n" + (protos == null ? 0 : protos.LoadedFileCount) + " prototypes, " + gameFs.ModNames.Count + " mods", miniWrap);
            if (GUILayout.Button(Tip(gameFs == null ? "Choose the folder..." : "Change folder...", "Game Folder..."), gameFs == null ? accentStyleButton : GUI.skin.button)) OpenFolderDialog();

            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            bool show = GUILayout.Toggle(showIntroAtStart, Tip(" Show this screen at start"));
            if (show != showIntroAtStart) { showIntroAtStart = show; PlayerPrefs.SetInt(PrefShowIntro, show ? 1 : 0); }
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(Tip("Quit"))) AskClose();
            if (GUILayout.Button(Tip("Go to the editor"))) introOpen = false;
            GUILayout.EndHorizontal();
        }

        private bool IntroButton(string label, string tipKey, bool main)
        {
            return GUILayout.Button(Tip(label, tipKey), main ? accentStyleButton : GUI.skin.button, GUILayout.Height(IntroButtonHeight));
        }

        /// <summary>A quiet hex grid behind the box, made once and repeated.</summary>
        private void DrawIntroPattern()
        {
            if (Event.current.type != EventType.Repaint) return;
            const int W = 56, H = 96;
            if (introPattern == null)
            {
                introPattern = new Texture2D(W, H, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Repeat };
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        // A hex edge is where the two nearest centres are equally far away.
                        float first = float.MaxValue, second = float.MaxValue;
                        for (int row = -1; row <= 3; row++)
                            for (int col = -1; col <= 2; col++)
                            {
                                float d = Vector2.Distance(new Vector2(x, y), new Vector2(col * W + ((row & 1) != 0 ? W * 0.5f : 0f), row * H * 0.5f));
                                if (d < first) { second = first; first = d; } else if (d < second) second = d;
                            }
                        introPattern.SetPixel(x, y, Color.Lerp(ThemeRaised, ThemeBg, Mathf.Clamp01((second - first) * 0.5f)));
                    }
                introPattern.Apply();
                themeTextures.Add(introPattern);
            }
            GUI.DrawTextureWithTexCoords(new Rect(0, 0, UiWidth, UiHeight), introPattern, new Rect(0, 0, UiWidth / W, UiHeight / H));
        }
    }
}
