using System;
using System.IO;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The part of the project screen that takes over dialogues and quests of the sources.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private void DrawProjectImport()
        {
            GUILayout.Label("A project begins without quests and dialogues. Take over all of them from a source. What the project has already stays as it is.", wrapStyle);
            foreach (string source in ProjectFile.ReadSources(editProjectFolder))
            {
                if (!Directory.Exists(source)) continue;
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(Tip("Import all dialogues and quests"), GUILayout.Width(250))) { AskImportAll(source); GUIUtility.ExitGUI(); }
                GUILayout.Label(source, wrapStyle);
                GUILayout.EndHorizontal();
            }
        }

        /// <summary>The empty lists of dialogues and quests say why they are empty in a project, and import from here.</summary>
        private void DrawStoryImport(string what)
        {
            if (gameFs == null || !ProjectFile.IsProjectFolder(gameFs.GameRoot)) return;
            GUILayout.Label("This project has no " + what + " of its own yet. Take them over from a source:", wrapStyle);
            var wrapped = new GUIStyle(GUI.skin.button) { wordWrap = true, fixedHeight = 0f };
            foreach (string source in ProjectFile.ReadSources(gameFs.GameRoot))
            {
                if (!Directory.Exists(source)) continue;
                GUILayout.Space(8f);
                Mini(source);
                if (GUILayout.Button(Tip("Import all dialogues and quests"), wrapped, GUILayout.MinWidth(60f))) { AskImportAll(source); GUIUtility.ExitGUI(); }
            }
        }

        private void AskImportAll(string source)
        {
            ProjectImport import;
            try { import = new ProjectImport(source, gameFs.WriteFolder); }
            catch (Exception ex) { ShowMessage("Import all", ex.Message); return; }
            string kept = (import.KeptDialogues > 0 ? "\n\n" + import.KeptDialogues + " dialogues are in the project already. They stay as they are." : "")
                + (import.KeptQuests ? "\n\nThe project has quests of its own. They stay as they are." : "");
            if (import.Count == 0) { ShowMessage("Import all", "There is nothing new to take over from\n" + source + kept); return; }
            string what = import.Dialogues.Count + " dialogues" + (import.Quests.Count > 0 ? " and the quests" : "");
            ShowConfirm("Import all?", "Copy " + what + " into the project, from\n" + source + kept, () => LeaveGameData(() =>
            {
                try { import.Copy(); }
                catch (Exception ex) { ShowMessage("Nothing was imported", ex.Message); return; }
                ForgetGameEdits();
                dialogueNames = gameFs.ListDialogueNames();
                if (designerOpen || questEditorOpen) EnsureStoryData();
                if (gameDialogues != null) ReadGameDialogues();
                ShowMessage("Imported", "The project has " + what + " more. You find them in Create, Dialogues and quests.");
            }));
        }
    }
}
