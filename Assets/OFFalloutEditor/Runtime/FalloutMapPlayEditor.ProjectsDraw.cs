using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private void DrawProjects()
        {
            projectScroll = GUILayout.BeginScrollView(projectScroll);
            GUILayout.BeginVertical(boxStyle);
            Bold("Total-conversion project");
            GUILayout.Label("Quest and dialogue files are read from the project folder only. All other files come from the sources below, in priority order.", wrapStyle);
            if (GUILayout.Button(Tip("Close"), GUILayout.Width(57))) { projectsOpen = false; GUIUtility.ExitGUI(); }
            GUILayout.EndVertical();

            DrawNewProjectSection();
            DrawOpenProjectSection();
            DrawCurrentProjectSection();
            DrawRecentProjectsSection();
            GUILayout.EndScrollView();
        }

        private void DrawNewProjectSection()
        {
            GUILayout.BeginVertical(boxStyle);
            Bold("New project");
            newProjectName = TextField("Project name", newProjectName);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("Choose where..."), GUILayout.Width(120))) StartPicker(PickerMode.GameFolder, "Choose where to create the project", newProjectParent, "", folder => { newProjectParent = folder; });
            GUILayout.Label(string.IsNullOrEmpty(newProjectParent) ? "No folder chosen yet." : newProjectParent, wrapStyle);
            GUILayout.EndHorizontal();
            if (gameFs != null && GUILayout.Button(Tip("Add current game folder"), GUILayout.Width(180)))
            {
                if (!newProjectSources.Contains(gameFs.GameRoot)) newProjectSources.Add(gameFs.GameRoot);
            }
            if (GUILayout.Button(Tip("Add source folder..."), GUILayout.Width(140)))
            {
                StartPicker(PickerMode.GameFolder, "Choose a source game folder (contains master.dat)", "", "", folder =>
                {
                    if (FolderArchive.HasMaster(folder) && !newProjectSources.Exists(s => string.Equals(s, folder, StringComparison.OrdinalIgnoreCase))) newProjectSources.Add(folder);
                    else if (!FolderArchive.HasMaster(folder)) ShowMessage("Not a game folder", "This folder does not contain master.dat.");
                });
            }
            newProjectSourceSearch = TextField("Search sources", newProjectSourceSearch);
            DrawBulkActions(newProjectSources, newProjectDisabled, newProjectRemoved);
            DrawSourceList(newProjectSources, newProjectDisabled, newProjectFilters, newProjectSourceSearch, newProjectRemoved, true);
            DrawTemplatesSection();

            if (GUILayout.Button(Tip("Create project"), accentStyleButton, GUILayout.Width(120)))
            {
                string clean = ModPackage.CleanName(newProjectName);
                if (string.IsNullOrEmpty(clean)) { ShowMessage("Project name", "Type a name for the project."); return; }
                if (string.IsNullOrEmpty(newProjectParent)) { ShowMessage("Project folder", "Choose the folder where the project is created."); return; }
                if (newProjectSources.Count == 0) { ShowMessage("Source folders", "Add at least one source game folder."); return; }
                string projectFolder = Path.Combine(newProjectParent, clean);
                if (Directory.Exists(projectFolder)) { ShowMessage("Project folder", "That folder already exists. Choose another name or folder."); return; }
                try
                {
                    ProjectFile.Write(projectFolder, newProjectName, EnabledSources(newProjectSources, newProjectDisabled), newProjectDisabled, newProjectFilters);
                    projectsOpen = false;
                    TryLoadProjectFolder(projectFolder, true);
                    if (gameDataLoadFailed)
                    {
                        try { if (Directory.Exists(projectFolder)) Directory.Delete(projectFolder, true); } catch (Exception ex) { Debug.LogException(ex); }
                        projectsOpen = true;
                        ShowMessage("Could not create project", "The project folder was removed. Fix the error and try again.");
                    }
                }
                catch (Exception ex) { ShowMessage("Could not create project", ex.Message); }
            }
            GUILayout.EndVertical();
        }

        private void DrawOpenProjectSection()
        {
            GUILayout.BeginVertical(boxStyle);
            Bold("Open project");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("Choose project folder..."), GUILayout.Width(150))) StartPicker(PickerMode.GameFolder, "Choose a project folder", openProjectFolder, "", folder => { openProjectFolder = folder; PlayerPrefs.SetString(PrefLastProjectFolder, folder); PlayerPrefs.Save(); });
            GUILayout.Label(string.IsNullOrEmpty(openProjectFolder) ? "No folder chosen yet." : openProjectFolder, wrapStyle);
            GUILayout.EndHorizontal();
            if (GUILayout.Button(Tip("Open project"), accentStyleButton, GUILayout.Width(120)))
            {
                if (string.IsNullOrEmpty(openProjectFolder)) { ShowMessage("Project folder", "Choose the project folder."); return; }
                if (!ProjectFile.IsProjectFolder(openProjectFolder)) { ShowMessage("Not a project", "This folder is not a project folder (no project.sources file)."); return; }
                projectsOpen = false;
                TryLoadProjectFolder(openProjectFolder, true);
            }
            GUILayout.EndVertical();
        }

        private void DrawCurrentProjectSection()
        {
            if (string.IsNullOrEmpty(editProjectFolder)) return;
            GUILayout.BeginVertical(boxStyle);
            Bold("Current project: " + Path.GetFileName(editProjectFolder));
            if (gameFs != null && GUILayout.Button(Tip("Add current game folder"), GUILayout.Width(180)))
            {
                if (!editProjectSources.Contains(gameFs.GameRoot)) editProjectSources.Add(gameFs.GameRoot);
            }
            if (GUILayout.Button(Tip("Add source folder..."), GUILayout.Width(140)))
            {
                StartPicker(PickerMode.GameFolder, "Choose a source game folder (contains master.dat)", "", "", folder =>
                {
                    if (FolderArchive.HasMaster(folder) && !editProjectSources.Exists(s => string.Equals(s, folder, StringComparison.OrdinalIgnoreCase))) editProjectSources.Add(folder);
                    else if (!FolderArchive.HasMaster(folder)) ShowMessage("Not a game folder", "This folder does not contain master.dat.");
                });
            }
            editProjectSourceSearch = TextField("Search sources", editProjectSourceSearch);
            DrawBulkActions(editProjectSources, editProjectDisabled, editProjectRemoved);
            DrawSourceList(editProjectSources, editProjectDisabled, editProjectFilters, editProjectSourceSearch, editProjectRemoved, true);
            if (GUILayout.Button(Tip("Save sources and reload"), accentStyleButton, GUILayout.Width(180)))
            {
                try
                {
                    ProjectFile.Write(editProjectFolder, editProjectName, EnabledSources(editProjectSources, editProjectDisabled), editProjectDisabled, editProjectFilters);
                    projectsOpen = false;
                    TryLoadProjectFolder(editProjectFolder, true);
                    if (!gameDataLoadFailed) projectsOpen = false;
                    else projectsOpen = true;
                }
                catch (Exception ex) { ShowMessage("Could not save project", ex.Message); }
            }
            if (GUILayout.Button(Tip("Show source conflicts"), GUILayout.Width(160)))
            {
                if (gameFs == null) projectConflictReport = "Load the project first.";
                else projectConflictReport = gameFs.GetSourceConflictReport();
            }
            if (!string.IsNullOrEmpty(projectConflictReport)) GUILayout.Label(projectConflictReport, wrapStyle);
            if (GUILayout.Button(Tip("Show map sources"), GUILayout.Width(160)))
            {
                if (gameFs == null) projectMapSourceReport = "Load the project first.";
                else
                {
                    var lines = new List<string>();
                    foreach (string map in gameFs.ListMapNames())
                    {
                        var sources = gameFs.GetSourcesForFile("maps/" + map.ToLowerInvariant());
                        lines.Add(map + "  <-  " + (sources.Count == 0 ? "project" : string.Join(", ", sources.ToArray())));
                    }
                    projectMapSourceReport = string.Join("\n", lines.ToArray());
                }
            }
            if (!string.IsNullOrEmpty(projectMapSourceReport)) GUILayout.Label(projectMapSourceReport, wrapStyle);
            if (GUILayout.Button(Tip("Health check"), GUILayout.Width(160)))
            {
                if (gameFs == null) projectHealthReport = "Load the project first.";
                else
                {
                    var lines = new List<string>();
                    if (gameFs.MissingSources.Count > 0) lines.Add("Missing sources: " + string.Join(", ", gameFs.MissingSources.ToArray()));
                    if (editProjectSources.Count == 0) lines.Add("No sources are listed.");
                    if (editProjectDisabled.Count > 0) lines.Add(editProjectDisabled.Count + " source(s) are disabled.");
                    string conflicts = gameFs.GetSourceConflictReport();
                    if (!conflicts.StartsWith("No files")) lines.Add(conflicts.Split('\n')[0]);
                    if (lines.Count == 0) lines.Add("Project looks healthy.");
                    projectHealthReport = string.Join("\n", lines.ToArray());
                }
            }
            if (!string.IsNullOrEmpty(projectHealthReport)) GUILayout.Label(projectHealthReport, wrapStyle);
            if (GUILayout.Button(Tip("Export reports"), GUILayout.Width(160)))
            {
                try
                {
                    if (!string.IsNullOrEmpty(projectConflictReport)) File.WriteAllText(Path.Combine(editProjectFolder, "source-conflicts.txt"), projectConflictReport);
                    if (!string.IsNullOrEmpty(projectMapSourceReport)) File.WriteAllText(Path.Combine(editProjectFolder, "map-sources.txt"), projectMapSourceReport);
                    ShowMessage("Reports", "Reports were written to the project folder.");
                }
                catch (Exception ex) { ShowMessage("Reports", ex.Message); }
            }

            GUILayout.Label("Import a quest or dialogue file from a source into the project folder.", wrapStyle);
            projectImportPath = TextField("Relative path", projectImportPath);
            if (GUILayout.Button(Tip("Import into project"), GUILayout.Width(160)))
            {
                string rel = (projectImportPath ?? "").Trim().Replace('\\', '/').TrimStart('/');
                if (string.IsNullOrEmpty(rel)) { ShowMessage("Import file", "Type a relative file path."); return; }
                if (!IsQuestOrDialoguePath(rel)) { ShowMessage("Import file", "Only quest or dialogue files can be imported."); return; }
                if (gameFs == null) { ShowMessage("Import file", "Load the project first."); return; }
                try
                {
                    byte[] data = gameFs.ReadFileFromAnySource(rel);
                    if (data == null) { ShowMessage("Import file", "That file was not found in any source."); return; }
                    string target = Path.Combine(editProjectFolder, rel.Replace('/', Path.DirectorySeparatorChar));
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    File.WriteAllBytes(target, data);
                    ShowMessage("Imported", rel + " was copied into the project folder.");
                }
                catch (Exception ex) { ShowMessage("Import file", ex.Message); }
            }
            GUILayout.EndVertical();
        }

        private void DrawRecentProjectsSection()
        {
            GUILayout.BeginVertical(boxStyle);
            Bold("Recent projects");
            bool anyRecent = false;
            foreach (string recent in SessionStore.RecentProjects())
            {
                if (!ProjectFile.IsProjectFolder(recent)) continue;
                anyRecent = true;
                GUILayout.BeginHorizontal();
                GUILayout.Label(Path.GetFileName(recent) + "  " + recent, wrapStyle);
                if (GUILayout.Button(Tip("Open"), GUILayout.Width(60)))
                {
                    projectsOpen = false;
                    TryLoadProjectFolder(recent, true);
                }
                GUILayout.EndHorizontal();
            }
            if (!anyRecent) GUILayout.Label("No recent projects. Start a new one or open a project folder.", wrapStyle);
            GUILayout.EndVertical();
        }

        private void DrawTemplatesSection()
        {
            GUILayout.BeginVertical(boxStyle);
            Bold("Templates");
            newTemplateName = TextField("Template name", newTemplateName);
            if (GUILayout.Button(Tip("Save source list as template"), GUILayout.Width(180)))
            {
                if (string.IsNullOrWhiteSpace(newTemplateName)) { ShowMessage("Template", "Type a template name."); return; }
                SaveProjectTemplate(newTemplateName.Trim(), newProjectSources);
                ShowMessage("Template", "Saved template " + newTemplateName.Trim() + ".");
            }
            foreach (string templateName in SavedProjectTemplates())
            {
                if (GUILayout.Button(Tip("Load template: " + templateName), GUILayout.Width(220)))
                {
                    LoadProjectTemplate(templateName, newProjectSources, newProjectDisabled, newProjectFilters);
                    ShowMessage("Template", "Loaded template " + templateName + ".");
                }
            }
            GUILayout.EndVertical();
        }

        private void DrawBulkActions(List<string> sources, HashSet<string> disabled, List<string> removed)
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("Enable all"), GUILayout.Width(90))) disabled.Clear();
            if (GUILayout.Button(Tip("Disable all"), GUILayout.Width(90))) foreach (string src in sources) disabled.Add(src);
            if (GUILayout.Button(Tip("Remove disabled"), GUILayout.Width(120))) { foreach (string src in new List<string>(sources)) if (disabled.Contains(src)) { removed.Add(src); sources.Remove(src); disabled.Remove(src); } }
            if (removed.Count > 0 && GUILayout.Button(Tip("Undo remove"), GUILayout.Width(110)))
            {
                string src = removed[removed.Count - 1];
                removed.RemoveAt(removed.Count - 1);
                if (!sources.Contains(src)) sources.Add(src);
            }
            GUILayout.EndHorizontal();
        }

        private void DrawSourceList(List<string> sources, HashSet<string> disabled, Dictionary<string, string> filters, string search, List<string> removed, bool showFilters)
        {
            string query = (search ?? "").Trim().ToUpperInvariant();
            var rowRects = new List<Rect>();
            for (int i = 0; i < sources.Count; i++)
            {
                string src = sources[i];
                if (query.Length > 0 && src.ToUpperInvariant().IndexOf(query, StringComparison.Ordinal) < 0) continue;

                bool isMissing = !Directory.Exists(src);
                bool isDisabled = disabled.Contains(src);
                if (isDisabled) GUI.color = new Color(0.65f, 0.65f, 0.65f);
                else if (isMissing) GUI.color = new Color(1f, 0.45f, 0.45f);
                else GUI.color = Color.white;

                GUILayout.BeginVertical(boxStyle);
                GUILayout.BeginHorizontal();
                GUILayout.Label(draggedSourceIndex == i ? ">>" : "::", GUILayout.Width(24));
                bool enabled = !isDisabled;
                bool newEnabled = GUILayout.Toggle(enabled, "", GUILayout.Width(24));
                if (newEnabled != enabled)
                {
                    if (newEnabled) disabled.Remove(src); else disabled.Add(src);
                }
                int fileCount = CountSourceFiles(src);
                string gameType = GameFileSystem.IsFallout1Source(src) ? "F1" : "F2";
                GUILayout.Label((i + 1) + ". " + src + "  (" + gameType + ", " + fileCount + " files)", wrapStyle);
                if (i > 0 && GUILayout.Button(Tip("Up", "Up:source"), GUILayout.Width(42))) MoveProjectSource(sources, i, i - 1);
                if (i >= 0 && i < sources.Count - 1 && GUILayout.Button(Tip("Down"), GUILayout.Width(50))) MoveProjectSource(sources, i, i + 1);
                if (GUILayout.Button(Tip("Top"), GUILayout.Width(42))) MoveProjectSource(sources, i, 0);
                if (GUILayout.Button(Tip("Bottom"), GUILayout.Width(62))) MoveProjectSource(sources, i, sources.Count - 1);
                if (GUILayout.Button(Tip("Remove", "Remove source"), GUILayout.Width(60))) { removed.Add(src); sources.RemoveAt(i); disabled.Remove(src); i--; continue; }
                GUILayout.EndHorizontal();

                if (showFilters)
                {
                    string filter = "";
                    filters.TryGetValue(src, out filter);
                    var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    if (string.IsNullOrEmpty(filter)) allowed.UnionWith(ProjectFilterCategories);
                    else foreach (string part in filter.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)) allowed.Add(part.Trim());

                    GUILayout.BeginHorizontal();
                    foreach (string category in ProjectFilterCategories)
                    {
                        bool on = allowed.Contains(category);
                        bool next = GUILayout.Toggle(on, category);
                        if (next != on)
                        {
                            if (next) allowed.Add(category); else allowed.Remove(category);
                            if (allowed.Count == ProjectFilterCategories.Length) filters.Remove(src);
                            else filters[src] = string.Join(",", allowed);
                        }
                    }
                    GUILayout.EndHorizontal();
                }
                GUILayout.EndVertical();
                GUI.color = Color.white;
                rowRects.Add(GUILayoutUtility.GetLastRect());

                // Drag-and-drop reorder.
                Event e = Event.current;
                if (e.type == EventType.MouseDown && e.button == 0 && rowRects[rowRects.Count - 1].Contains(e.mousePosition))
                {
                    draggedSourceIndex = i;
                    e.Use();
                }
                else if (e.type == EventType.MouseDrag && draggedSourceIndex >= 0)
                {
                    for (int r = 0; r < rowRects.Count; r++)
                        if (rowRects[r].Contains(e.mousePosition)) { dragTargetSourceIndex = r; e.Use(); break; }
                }
                else if (e.type == EventType.MouseUp && draggedSourceIndex >= 0)
                {
                    if (dragTargetSourceIndex >= 0 && dragTargetSourceIndex != draggedSourceIndex)
                    {
                        pendingMoveSourceList = sources;
                        pendingMoveFrom = draggedSourceIndex;
                        pendingMoveTo = dragTargetSourceIndex;
                    }
                    draggedSourceIndex = -1;
                    dragTargetSourceIndex = -1;
                    e.Use();
                }
            }

            if (pendingMoveSourceList == sources && pendingMoveFrom >= 0 && pendingMoveTo >= 0)
            {
                MoveProjectSource(pendingMoveSourceList, pendingMoveFrom, pendingMoveTo);
                pendingMoveSourceList = null;
                pendingMoveFrom = -1;
                pendingMoveTo = -1;
            }
        }
    }
}
