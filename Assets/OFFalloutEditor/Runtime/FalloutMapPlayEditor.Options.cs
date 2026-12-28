using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The Options screen: UI size and whether the start screen shows at start.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private bool optionsOpen;
        private bool optionsReturnToIntro;
        private Vector2 optionsScroll;

        private void OpenOptions(bool fromIntro = false)
        {
            showIntroAtStart = PlayerPrefs.GetInt(PrefShowIntro, 1) != 0;
            optionsReturnToIntro = fromIntro;
            optionsOpen = true;
        }

        private void DrawOptions()
        {
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, TopBarHeight - 26f), panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Back")))
            {
                optionsOpen = false;
                if (optionsReturnToIntro) { optionsReturnToIntro = false; OpenIntro(); }
                GUIUtility.ExitGUI();
            }
            Divider();
            GUILayout.Label("Options", accentStyle);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();
            float top = TopBarHeight - 24f;
            GUILayout.BeginArea(new Rect(0, top, UiWidth, UiHeight - top), panelStyle);
            optionsScroll = GUILayout.BeginScrollView(optionsScroll);
            Wrap("Settings for the editor itself. They are saved at once.");
            GUILayout.Space(8);
            Section("UI size");
            GUILayout.BeginHorizontal();
            DrawUiSize();
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            Wrap("Make all text, buttons and panels bigger or smaller. The map stays sharp.");
            GUILayout.Space(8);
            Section("Start screen");
            bool show = GUILayout.Toggle(showIntroAtStart, Tip("Show the start screen at start"));
            if (show != showIntroAtStart)
            {
                showIntroAtStart = show;
                PlayerPrefs.SetInt(PrefShowIntro, show ? 1 : 0);
            }
            Wrap("Turn this off to go straight to the editor. Open the start screen again with the Start screen button.");
            GUILayout.Space(8);
            Section("Game folder");
            GUILayout.Label(gameFs == null ? "None yet. Choose the folder that holds master.dat, or the folder of a mod, to see its art and maps."
                : gameFolder + (gameFs.GameUnder == null ? "" : "\nover " + gameFs.GameUnder) + "\n" + (protos == null ? 0 : protos.LoadedFileCount) + " prototypes, " + gameFs.ModNames.Count + " mods", miniWrap);
            if (GUILayout.Button(Tip(gameFs == null ? "Choose the folder..." : "Change folder...", "Game Folder..."), gameFs == null ? accentStyleButton : GUI.skin.button)) OpenFolderDialog();
            Wrap("The Fallout folder the editor reads maps, art and prototypes from.");
            GUILayout.Space(8);
            Section("Cache");
            Wrap("Prototype and learned-data cache files kept by the editor. Safe to clear.");
            if (GUILayout.Button(Tip("Open cache...", "Cache..."))) OpenCache();
            GUILayout.Space(8);
            Section("Keybindings");
            Wrap("These keys work in the editor. They are fixed for now.");
            GUILayout.Label(
                "Ctrl+Z — Undo\n" +
                "Ctrl+Y or Ctrl+Shift+Z — Redo\n" +
                "Ctrl+C — Copy the area selection (Area tool)\n" +
                "Ctrl+V — Paste (when a copy exists; also Area tool)\n" +
                "Ctrl+D — Duplicate what is selected (Select and Area tool)\n" +
                "Delete — Delete what is selected (Select and Area tool)\n" +
                "Arrow keys — Move what is selected one hex, or one square with walls or floor in it (Select and Area tool)\n" +
                "R — Turn what is selected (Select and Area tool), or the object to place\n" +
                "Q — Pick what is under the mouse, to place or paint another one\n" +
                ToolKeyList() +
                "Ctrl+Shift+R — Ruler\n" +
                "Ctrl+Shift+P — Copy properties\n" +
                "Home — See the whole map\n" +
                "Ctrl+Shift+T — Reopen the last closed tab\n" +
                "Ctrl+Shift+S — Save all\n" +
                "T — Test the map from the mouse hex\n" +
                "F1 — Help\n" +
                "Ctrl+Q — Quit", miniWrap);
            GUILayout.EndScrollView();
            KeepTip(); GUILayout.EndArea();
        }
    }
}