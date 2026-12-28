using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The start screen: name, version, the usual first steps and the game folder in use.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        public const string Version = "0.7.5.3";
        public const string VersionName = "Quality of Life Update";
        public const string IconResource = "ShelterIcon";
        private const string PrefShowIntro = "OFFalloutEditor.Play.ShowIntro", PrefLastMap = "OFFalloutEditor.Play.LastMap";
        private const float IntroButtonHeight = 32f;

        private bool introOpen, showIntroAtStart = true;
        private string lastMapPath = "";
        private Texture2D introIcon, introArt;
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
            introArt = Resources.Load<Texture2D>("ShelterMenu");
        }

        private void DrawIntro()
        {
            EnsureIntroStyles();
            Event e = Event.current;
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape) { introOpen = false; e.Use(); return; }
            DrawIntroArt();
            float w = Mathf.Min(900f, UiWidth - 40f), h = Mathf.Min(554f, UiHeight - 40f), left = Mathf.Round(w * 0.46f);
            // On the right, so the vault on the left of the picture shows.
            float space = UiWidth - w;
            Rect box = new Rect(Mathf.Round(space > 200f ? space - Mathf.Min(60f, space * 0.12f) : space * 0.5f), Mathf.Round((UiHeight - h) * 0.5f), w, h);
            DrawRect(new Rect(box.x - 1f, box.y - 1f, box.width + 2f, box.height + 2f), ThemeAccent);
            DrawRect(box, ThemePanel);
            DrawRect(new Rect(box.x, box.y, left, box.height), ThemeBg);

            float size = Mathf.Min(190f, h - 260f), x = box.x + 16f, inner = left - 32f, y = box.y + 34f;
            if (introIcon != null && size > 40f) GUI.DrawTexture(new Rect(box.x + (left - size) * 0.5f, y, size, size), introIcon, ScaleMode.ScaleToFit, true);
            y += size + 14f;
            GUI.Label(new Rect(x, y, inner, 44f), "S.H.E.L.T.E.R.", introTitle);
            GUI.Label(new Rect(x, y + 48f, inner, 40f), "Scripted Hex Editor for Laying out\nTerrain, Encounters and Rooms", introText);
            GUI.Label(new Rect(x, y + 94f, inner, 20f), "Version " + Version, introText);
            GUI.Label(new Rect(x, y + 112f, inner, 26f), VersionName, introText);
            GUI.Label(new Rect(x, box.yMax - 52f, inner, 46f), "Fan-made. Needs your own copy of Fallout 1 or 2. Not affiliated with or endorsed by Bethesda or Interplay.", introSmall);

            GUILayout.BeginArea(new Rect(box.x + left + 24f, box.y + 24f, w - left - 48f, h - 36f));
            introScroll = GUILayout.BeginScrollView(introScroll);
            DrawIntroButtons();
            GUILayout.EndScrollView();
            KeepTip(); GUILayout.EndArea();
        }

        private const string PrefOnboarded = "OFFalloutEditor.Play.Onboarded";

        private void DrawIntroButtons()
        {
            GUILayout.Label("Start", accentStyle);
            if (PlayerPrefs.GetInt(PrefOnboarded, 0) == 0) Mini("New here? Click Tutorial for a guided tour.");
            // Without the game there is little to do, so the first start asks for it here.
            if (gameFs == null && IntroButton("Choose the Fallout folder...", "Game Folder...", true)) OpenFolderDialog();
            if (dirty && IntroButton("Back to " + map.Name + " (not saved)", "Back to my map", true)) introOpen = false;
            if (lastMapPath.Length > 0 && IntroButton("Continue " + Path.GetFileName(lastMapPath), "Continue", !dirty)) { introOpen = false; OpenOrShow(lastMapPath); }
            if (!dirty && recentMaps.Count == 0) Mini("No recent maps yet.");
            if (!dirty) foreach (string recent in recentMaps.Take(4))
            {
                if (recent == lastMapPath || !File.Exists(recent)) continue;
                string path = recent;
                DrawMapPreview("recent:" + path, () => File.ReadAllBytes(path), 120f, 75f);
                if (IntroButton("Recent: " + Path.GetFileName(path), "Recent:Open", false)) { introOpen = false; OpenOrShow(path); }
            }
            GUILayout.BeginHorizontal();
            bool fresh = !dirty && lastMapPath.Length == 0 && gameFs != null;
            if (IntroButton("New map", "New", fresh)) { introOpen = false; ConfirmDiscardThen(() => { CreateMap(newMapGame); OfferGround(); }); }
            if (IntroButton("Open Map...", "Open Map...", false)) OpenMapDialog();
            if (IntroButton("Open from Game...", "Open from Game...", false)) { introOpen = showGameMapPicker = false; OpenGameMaps(); }
            GUILayout.EndHorizontal();
            if (IntroButton("Tutorial", "Tutorial", false)) { PlayerPrefs.SetInt(PrefOnboarded, 1); OpenTutorial(); }
            GUILayout.BeginHorizontal();
            if (IntroButton("Start a new project...", "Start new project...", false)) OpenProjects();
            if (IntroButton("Open project...", "Open project...", false)) OpenProjects();
            GUILayout.EndHorizontal();
            if (IntroButton("Options...", "Options...", false)) { introOpen = false; OpenOptions(true); }
            if (IntroButton("Report a problem...", "Report a problem...", false)) AskErrorReport();
            if (IntroButton("How to use the editor", "Help (F1)", false)) { introOpen = false; OpenHelp(null); }
            if (IntroButton("What's new...", "What's new...", false)) { introOpen = false; OpenWhatsNew(); }
            DrawKeptWork();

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

        /// <summary>The dead city and the open vault behind the box. It fills the window and keeps its lower left corner, where the vault is.</summary>
        private void DrawIntroArt()
        {
            if (Event.current.type != EventType.Repaint) return;
            Rect all = new Rect(0, 0, UiWidth, UiHeight);
            if (introArt == null) { DrawRect(all, ThemeBg); return; }
            float scale = Mathf.Max(all.width / introArt.width, all.height / introArt.height);
            Rect part = new Rect(0f, 0f, all.width / (introArt.width * scale), all.height / (introArt.height * scale));
            GUI.DrawTextureWithTexCoords(all, introArt, part, false);
        }
    }
}
