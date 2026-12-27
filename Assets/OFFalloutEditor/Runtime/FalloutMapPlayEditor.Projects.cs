using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private bool projectsOpen;
        private string newProjectName = "";
        private string newProjectParent = "";
        private List<string> newProjectSources = new List<string>();
        private HashSet<string> newProjectDisabled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, string> newProjectFilters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private string newProjectSourceSearch = "";
        private List<string> newProjectRemoved = new List<string>();
        private string newTemplateName = "";
        private string openProjectFolder = "";

        private string editProjectFolder = "";
        private string editProjectName = "";
        private List<string> editProjectSources = new List<string>();
        private HashSet<string> editProjectDisabled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, string> editProjectFilters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private string editProjectSourceSearch = "";
        private List<string> editProjectRemoved = new List<string>();
        private string projectImportPath = "";
        private string projectConflictReport = "";
        private string projectMapSourceReport = "";
        private string projectHealthReport = "";

        private Vector2 projectScroll;
        private int draggedSourceIndex = -1;
        private int dragTargetSourceIndex = -1;
        private List<string> pendingMoveSourceList;
        private int pendingMoveFrom = -1;
        private int pendingMoveTo = -1;
        private readonly Dictionary<string, int> sourceFileCountCache = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        private static readonly string[] ProjectFilterCategories = new[] { "maps", "art", "scripts", "sounds", "other" };
        private const string PrefLastProjectFolder = "OFFalloutEditor.Play.LastProjectFolder";

        private void OpenProjects()
        {
            if (moduleEdit != null) { ShowMessage("Close the cave module first", "Close the cave module first."); return; }
            introOpen = false;
            projectsOpen = true;
            newProjectName = "";
            newProjectParent = "";
            newProjectSources = new List<string>();
            newProjectDisabled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            newProjectFilters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            newProjectSourceSearch = "";
            newProjectRemoved = new List<string>();
            newTemplateName = "";
            openProjectFolder = PlayerPrefs.GetString(PrefLastProjectFolder, "");
            projectConflictReport = "";
            projectMapSourceReport = "";
            projectHealthReport = "";
            projectImportPath = "";
            editProjectFolder = "";
            editProjectSources = new List<string>();
            editProjectDisabled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            editProjectFilters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            editProjectSourceSearch = "";
            editProjectRemoved = new List<string>();
            if (gameFs != null && ProjectFile.IsProjectFolder(gameFs.GameRoot))
            {
                editProjectFolder = gameFs.GameRoot;
                editProjectName = ProjectFile.ReadName(editProjectFolder);
                LoadProjectSourceState(editProjectFolder, editProjectSources, editProjectDisabled, editProjectFilters);
            }
        }

        private void LoadProjectSourceState(string folder, List<string> sources, HashSet<string> disabled, Dictionary<string, string> filters)
        {
            sources.Clear();
            disabled.Clear();
            filters.Clear();
            foreach (var entry in ProjectFile.ReadEntries(folder))
            {
                sources.Add(entry.Path);
                if (!entry.Enabled) disabled.Add(entry.Path);
            }
            foreach (var pair in ProjectFile.ReadFilters(folder))
                filters[pair.Key] = pair.Value;
        }

        private List<string> EnabledSources(List<string> sources, HashSet<string> disabled)
        {
            var result = new List<string>();
            foreach (string src in sources)
                if (!disabled.Contains(src)) result.Add(src);
            return result;
        }

        private void TryLoadProjectFolder(string folder, bool showResult)
        {
            GameFileSystem vfs = null;
            try
            {
                gameStatus = "Loading project: " + folder;
                if (!ProjectFile.IsProjectFolder(folder)) throw new DirectoryNotFoundException("This is not a project folder: " + folder);
                List<string> sources = ProjectFile.ReadSources(folder);
                List<string> disabled = ProjectFile.ReadDisabledSources(folder);
                Dictionary<string, string> filters = ProjectFile.ReadFilters(folder);
                vfs = GameFileSystem.OpenProject(folder, sources, disabled, filters);
                vfs.UseMod(PlayerPrefs.GetString(OpenModKey(vfs.GameRoot), ""));
                var db = ProtoDatabase.Load(vfs);
                if (gameFs != null) gameFs.Dispose();
                if (canvas.Art != null) { canvas.Art.Dispose(); canvas.Art = null; }
                gameFs = vfs;
                DialogueFit.UseFont(gameFs.FileExists("font1.aaf") ? gameFs.ReadFile("font1.aaf") : null);
                mapIndexLookup = null;
                mapNumbers = null;
                ForgetGameEdits();
                vfs = null;
                protos = db;
                thumbs.Clear();
                ClearMapPreview();
                ResetBuildingStyles();
                protoPickKey = null;
                blockerProtoSearched = false;
                stripCacheKey = null;
                canvas.Art = new GameArt(gameFs);
                if (map != null) canvas.Art.Preload(map);
                selectedProto = null;
                if (tool == ToolMode.Object) tool = ToolMode.Select;
                gameFolder = gameFs.GameRoot;
                PlayerPrefs.SetString(PrefGameFolder, gameFolder);
                PlayerPrefs.SetString(PrefLastProjectFolder, folder);
                PlayerPrefs.Save();
                gameDataLoadFailed = false;
                SessionStore.RememberRecentProject(folder);
                gameMapNames = gameFs.ListMapNames();
                dialogueNames = gameFs.ListDialogueNames();
                storageProtoIndex = -1;
                transferTarget = null;
                string missingNote = gameFs.MissingSources.Count == 0 ? "" : " Missing sources: " + string.Join(", ", gameFs.MissingSources.ToArray()) + ".";
                gameStatus = "Project: " + Path.GetFileName(gameFolder) + ". Sources: " + sources.Count + ". " + protos.LoadedFileCount + " prototypes, " + protos.ScriptNames.Length + " scripts, " + protos.TileNames.Length + " tile names." + missingNote;
                canvasDirty = true;
                if (showResult) ShowMessage("Project loaded", protos.LoadedFileCount + " prototypes were loaded from " + sources.Count + " source(s)." + (gameFs.MissingSources.Count == 0 ? "" : "\n\nMissing sources:\n" + string.Join("\n", gameFs.MissingSources.ToArray())) + "\n\nWrites go into:\n" + gameFolder);
            }
            catch (Exception ex)
            {
                if (vfs != null) vfs.Dispose();
                gameDataLoadFailed = true;
                gameStatus = "Project failed: " + ex.Message;
                if (showResult) ShowMessage("Could not load project", ex.Message);
            }
        }

        private void MoveProjectSource(List<string> sources, int from, int to)
        {
            if (from < 0 || from >= sources.Count || to < 0 || to >= sources.Count || from == to) return;
            string item = sources[from];
            sources.RemoveAt(from);
            sources.Insert(to, item);
        }

        private int CountSourceFiles(string folder)
        {
            int count;
            if (sourceFileCountCache.TryGetValue(folder, out count)) return count;
            count = 0;
            try
            {
                if (Directory.Exists(folder)) count += Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Length;
                if (Directory.Exists(folder))
                    foreach (string dat in Directory.GetFiles(folder, "*.dat", SearchOption.TopDirectoryOnly))
                    {
                        try { count += new DatArchive(dat).Keys.Count(); }
                        catch (Exception ex) { Debug.LogException(ex); }
                    }
            }
            catch (Exception ex) { Debug.LogException(ex); }
            sourceFileCountCache[folder] = count;
            return count;
        }

        private bool IsQuestOrDialoguePath(string relativePath)
        {
            string rel = (relativePath ?? "").Replace('\\', '/').ToLowerInvariant().TrimStart('/');
            if (rel.StartsWith("text/english/dialog/")) return true;
            if (rel == "data/quests.txt") return true;
            if (rel == "text/english/game/quests.msg") return true;
            if (rel == "data/quests.stages") return true;
            return false;
        }

        private void SaveProjectTemplate(string name, List<string> sources)
        {
            const string key = "OFFalloutEditor.Play.ProjectTemplates";
            var lines = new List<string>();
            string raw = PlayerPrefs.GetString(key, "");
            if (!string.IsNullOrEmpty(raw)) lines.AddRange(raw.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries));
            lines.RemoveAll(l => l.StartsWith(name + "\t", StringComparison.Ordinal));
            lines.Add(name + "\t" + string.Join("\t", sources.ToArray()));
            PlayerPrefs.SetString(key, string.Join("\n", lines.ToArray()));
            PlayerPrefs.Save();
        }

        private List<string> SavedProjectTemplates()
        {
            const string key = "OFFalloutEditor.Play.ProjectTemplates";
            string raw = PlayerPrefs.GetString(key, "");
            var names = new List<string>();
            if (string.IsNullOrEmpty(raw)) return names;
            foreach (string line in raw.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int tab = line.IndexOf('\t');
                string name = tab < 0 ? line : line.Substring(0, tab);
                if (!string.IsNullOrWhiteSpace(name)) names.Add(name);
            }
            return names;
        }

        private void LoadProjectTemplate(string name, List<string> sources, HashSet<string> disabled, Dictionary<string, string> filters)
        {
            const string key = "OFFalloutEditor.Play.ProjectTemplates";
            string raw = PlayerPrefs.GetString(key, "");
            if (string.IsNullOrEmpty(raw)) return;
            foreach (string line in raw.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!line.StartsWith(name + "\t", StringComparison.Ordinal)) continue;
                string rest = line.Substring(name.Length + 1);
                sources.Clear();
                disabled.Clear();
                filters.Clear();
                foreach (string part in rest.Split(new[] { '\t' }, StringSplitOptions.RemoveEmptyEntries))
                    if (!sources.Contains(part)) sources.Add(part);
                return;
            }
        }
    }
}