using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The screen for total conversion projects: make one, open one, and change where the open one takes its files from.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private void DrawProjects()
        {
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, TopBarHeight - 26f), panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Back"))) { projectsOpen = false; OpenIntro(); GUIUtility.ExitGUI(); }
            GUILayout.FlexibleSpace();
            OneLine(projectNew ? "Start a new project" : "Open project", accentStyle);
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();

            float top = TopBarHeight - 24f;
            GUILayout.BeginArea(new Rect(0, top, UiWidth, UiHeight - top));
            projectScroll = GUILayout.BeginScrollView(projectScroll, false, true, GUIStyle.none, theme.verticalScrollbar, panelStyle, GUILayout.ExpandHeight(true));
            GUILayout.BeginVertical(GUILayout.Width(UiWidth - 34f));
            if (projectNew)
            {
                GUILayout.Label("A project is a folder of its own for a big mod. Its quests and dialogues are its own; art, maps, scripts and the rest come from the source folders you list, and the first source that has a file wins.", wrapStyle);
                DrawNewProjectSection();
            }
            else
            {
                DrawOpenProjectSection();
                DrawCurrentProjectSection();
            }
            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            KeepTip(); GUILayout.EndArea();
        }

        /// <summary>Shows a message and ends this pass of the screen, so that no layout group stays half open.</summary>
        private void StopWith(string title, string message)
        {
            ShowMessage(title, message);
            GUIUtility.ExitGUI();
        }

        private void DrawNewProjectSection()
        {
            GUILayout.BeginVertical(boxStyle);
            Bold("New project");
            newProjectName = TextField("Project name", newProjectName);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("Choose where..."), GUILayout.Width(150)))
                StartPicker(PickerMode.GameFolder, "Choose where to create the project", newProjectParent, "", folder => { newProjectParent = folder; });
            GUILayout.Label(string.IsNullOrEmpty(newProjectParent) ? "No folder chosen yet." : newProjectParent, wrapStyle);
            GUILayout.EndHorizontal();
            DrawAddSource(newProjectSources);
            DrawSourceList(newProjectSources, newProjectDisabled, newProjectFilters, ref newProjectSourceSearch, newProjectRemoved);
            DrawTemplatesSection();
            if (GUILayout.Button(Tip("Create project"), accentStyleButton, GUILayout.Width(150))) { CreateProject(); GUIUtility.ExitGUI(); }
            GUILayout.EndVertical();
        }

        private void CreateProject()
        {
            string clean = ModPackage.CleanName(newProjectName);
            List<string> enabled = EnabledSources(newProjectSources, newProjectDisabled);
            if (string.IsNullOrEmpty(clean)) { ShowMessage("Project name", "Type a name for the project."); return; }
            if (string.IsNullOrEmpty(newProjectParent)) { ShowMessage("Project folder", "Choose the folder where the project is created."); return; }
            if (enabled.Count == 0) { ShowMessage("Source folders", "Add at least one source game folder, and leave it ticked."); return; }
            string projectFolder = Path.Combine(newProjectParent, clean);
            if (Directory.Exists(projectFolder)) { ShowMessage("Project folder", "That folder already exists. Choose another name or folder."); return; }
            LeaveGameData(() =>
            {
                try { ProjectFile.Write(projectFolder, newProjectName, newProjectSources, newProjectDisabled, newProjectFilters); }
                catch (Exception ex) { ShowMessage("Could not create project", ex.Message); return; }
                TryLoadProjectFolder(projectFolder, true);
                projectsOpen = gameDataLoadFailed;
            });
        }

        private void DrawOpenProjectSection()
        {
            GUILayout.BeginVertical(boxStyle);
            Bold("Your projects");
            if (GUILayout.Button(Tip("Choose project folder..."), GUILayout.Width(190)))
                StartPicker(PickerMode.GameFolder, "Choose a project folder", PlayerPrefs.GetString(PrefLastProjectFolder, ""), "", OpenProject);
            bool any = false;
            foreach (string recent in recentProjects)
            {
                any = true;
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(Tip("Open", "Open recent project"), GUILayout.Width(60))) { OpenProject(recent); GUIUtility.ExitGUI(); }
                GUILayout.Label(Path.GetFileName(recent) + "   " + recent, wrapStyle);
                GUILayout.EndHorizontal();
            }
            if (!any) Mini("No projects yet. To make one, click Back, then Start a new project...");
            GUILayout.EndVertical();
        }

        private void OpenProject(string folder)
        {
            if (!ProjectFile.IsProjectFolder(folder)) { ShowMessage("Not a project", "This folder is not a project folder: it has no " + ProjectFile.FileName + " file."); return; }
            LeaveGameData(() => { TryLoadProjectFolder(folder, true); projectsOpen = gameDataLoadFailed; });
        }

        private void DrawCurrentProjectSection()
        {
            if (string.IsNullOrEmpty(editProjectFolder)) return;
            GUILayout.BeginVertical(boxStyle);
            Bold("Current project: " + editProjectName);
            DrawAddSource(editProjectSources);
            DrawSourceList(editProjectSources, editProjectDisabled, editProjectFilters, ref editProjectSourceSearch, editProjectRemoved);
            if (GUILayout.Button(Tip("Save sources and reload"), accentStyleButton, GUILayout.Width(200))) { SaveProjectSources(); GUIUtility.ExitGUI(); }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("Show source conflicts"))) { projectReport = gameFs.GetSourceConflictReport(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Show map sources"))) { projectReport = MapSourceReport(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Health check"))) { projectReport = HealthReport(); GUIUtility.ExitGUI(); }
            GUI.enabled = projectReport.Length > 0;
            if (GUILayout.Button(Tip("Export report"))) { ExportProjectReport(); GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            if (projectReport.Length > 0) GUILayout.Label(projectReport, wrapStyle);

            DrawProjectImport();
            GUILayout.Label("Or take one file, for example text/english/dialog/acmynoc.msg or data/quests.txt.", wrapStyle);
            projectImportPath = TextField("Relative path", projectImportPath);
            if (GUILayout.Button(Tip("Import into project"), GUILayout.Width(200))) { ImportIntoProject(); GUIUtility.ExitGUI(); }
            GUILayout.EndVertical();
        }

        private void SaveProjectSources()
        {
            List<string> enabled = EnabledSources(editProjectSources, editProjectDisabled);
            if (enabled.Count == 0) { ShowMessage("Source folders", "Leave at least one source ticked: the project takes its art and maps from there."); return; }
            LeaveGameData(() =>
            {
                try { ProjectFile.Write(editProjectFolder, editProjectName, editProjectSources, editProjectDisabled, editProjectFilters); }
                catch (Exception ex) { ShowMessage("Could not save project", ex.Message); return; }
                TryLoadProjectFolder(editProjectFolder, true);
                projectsOpen = gameDataLoadFailed;
            });
        }

        private string MapSourceReport()
        {
            var lines = new List<string>();
            foreach (string name in gameFs.ListMapNames())
            {
                List<string> from = gameFs.GetSourcesForFile("maps/" + name.ToLowerInvariant());
                lines.Add(name + "  <-  " + (from.Count == 0 ? "?" : string.Join(", ", from.ToArray())));
            }
            return lines.Count == 0 ? "No maps." : string.Join("\n", lines.ToArray());
        }

        private string HealthReport()
        {
            var lines = new List<string>();
            if (gameFs.MissingSources.Count > 0) lines.Add("Missing sources: " + string.Join(", ", gameFs.MissingSources.ToArray()));
            if (editProjectSources.Count == 0) lines.Add("No sources are listed.");
            if (editProjectDisabled.Count > 0) lines.Add(editProjectDisabled.Count + " source(s) are switched off.");
            string conflicts = gameFs.GetSourceConflictReport();
            if (!conflicts.StartsWith("No files")) lines.Add(conflicts.Split('\n')[0]);
            return lines.Count == 0 ? "The project looks healthy." : string.Join("\n", lines.ToArray());
        }

        private void ExportProjectReport()
        {
            string path = Path.Combine(editProjectFolder, "report.txt");
            try { SafeFile.WriteText(path, projectReport, false); ShowMessage("Report", "Written to:\n" + path); }
            catch (Exception ex) { ShowMessage("Report", ex.Message); }
        }

        private void ImportIntoProject()
        {
            string rel = (projectImportPath ?? "").Trim().Replace('\\', '/').TrimStart('/');
            if (rel.Length == 0) { ShowMessage("Import file", "Type the path of a file."); return; }
            if (!GameFileSystem.IsQuestOrDialogue(rel) || rel.Contains("..")) { ShowMessage("Import file", "Only quest and dialogue files can be imported. All others are read from the sources anyway."); return; }
            byte[] data = gameFs.ReadFromSources(rel);
            if (data == null) { ShowMessage("Import file", "No source has that file."); return; }
            string target = Path.Combine(gameFs.WriteFolder, rel.Replace('/', Path.DirectorySeparatorChar));
            void Copy()
            {
                try { SafeFile.Write(target, data, true); ForgetGameEdits(); dialogueNames = gameFs.ListDialogueNames(); ShowMessage("Imported", rel + " was copied into the project."); }
                catch (Exception ex) { ShowMessage("Import file", ex.Message); }
            }
            if (File.Exists(target)) ShowConfirm("Replace file?", "The project already has " + rel + ". Replace it? The old file is kept as .bak.", () => LeaveGameData(Copy));
            else LeaveGameData(Copy);
        }

        private void DrawTemplatesSection()
        {
            GUILayout.BeginVertical(boxStyle);
            Bold("Source lists to use again");
            newTemplateName = TextField("Name of the list", newTemplateName);
            if (GUILayout.Button(Tip("Save source list as template"), GUILayout.Width(220)))
            {
                string name = newTemplateName.Trim();
                if (name.Length == 0) StopWith("Template", "Type a name for the list.");
                SaveProjectTemplate(name, newProjectSources, newProjectDisabled, newProjectFilters);
                StopWith("Template", "Saved the list " + name + ".");
            }
            foreach (string templateName in SavedProjectTemplates())
                if (GUILayout.Button(Tip("Load template: " + templateName, "Load source template"), GUILayout.Width(220)))
                {
                    LoadProjectTemplate(templateName, newProjectSources, newProjectDisabled, newProjectFilters);
                    GUIUtility.ExitGUI();
                }
            GUILayout.EndVertical();
        }
    }
}
