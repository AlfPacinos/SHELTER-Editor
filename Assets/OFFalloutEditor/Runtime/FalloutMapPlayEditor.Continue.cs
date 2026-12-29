using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Continue project and Continue map on the start screen. Every project keeps the place where its last session ended.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const string GameMapMark = "game|";
        // Only true once somebody worked in the project: closing on the start screen must not wipe the place kept before.
        private bool placeLive;
        private string lastProject = "", lastProjectNote = "", lastGameMap = "", lastGameMapFolder = "";

        private static string PlaceDir(string project)
        {
            string full = Path.GetFullPath(project).TrimEnd('\\', '/').ToLowerInvariant();
            using (var md5 = System.Security.Cryptography.MD5.Create())
                return Path.Combine(Application.persistentDataPath, "Sessions",
                    BitConverter.ToString(md5.ComputeHash(System.Text.Encoding.UTF8.GetBytes(full))).Replace("-", ""));
        }

        /// <summary>The screens a session can end on: name, what the start screen says, whether it is open, and how to open it.</summary>
        private (string Name, string Says, bool Open, Action Show)[] Places()
        {
            return new (string, string, bool, Action)[]
            {
                ("dialogues", "the dialogue editor", designerOpen, OpenDesigner),
                ("quests", "the quest editor", questEditorOpen, OpenQuestEditor),
                ("worldmap", "the world map", worldMapOpen, OpenWorldMapEditor),
                ("characters", "the characters", charactersOpen, OpenCharacters),
                ("heads", "the talking heads", headScreenOpen, OpenHeadScreen),
                ("tilesets", "the tilesets", tilesetsOpen, OpenTilesets),
                ("perks", "the perks", perksOpen, OpenPerks),
            };
        }

        /// <summary>Writes down where the open project stands: its maps, the screen and the dialogue.</summary>
        private void KeepProjectPlace()
        {
            if (!InProject || !placeLive || moduleEdit != null) return;
            try
            {
                SessionStore.Data data = SessionNow();
                data.Screen = Places().Where(p => p.Open).Select(p => p.Name).FirstOrDefault() ?? "map";
                if (graph != null)
                {
                    data.Dialogue = graphPath ?? "";
                    data.GameDialogue = graphPath == "" && graph.IsFromGame ? graph.ScriptIndex : -1;
                }
                if (!SessionStore.Save(PlaceDir(gameFolder), data, out string error)) Debug.LogWarning("S.H.E.L.T.E.R.: could not keep the place: " + error);
            }
            catch (Exception ex) { Debug.LogWarning("S.H.E.L.T.E.R.: could not keep the place: " + ex.Message); }
        }

        /// <summary>What the start screen offers to continue. Read once when it opens.</summary>
        private void FindLastWork()
        {
            lastProject = SessionStore.RecentProjects().FirstOrDefault(p => Directory.Exists(p) && ProjectFile.IsProjectFolder(p)) ?? "";
            SessionStore.Data at = lastProject.Length == 0 ? null : SessionStore.Load(PlaceDir(lastProject));
            lastProjectNote = "";
            if (at != null)
            {
                string screen = Places().Where(p => p.Name == at.Screen).Select(p => p.Says).FirstOrDefault() ?? "the map";
                lastProjectNote = "You were at " + screen + (at.Tabs.Count == 0 ? "." : ", with " + at.Tabs.Count + (at.Tabs.Count == 1 ? " map open." : " maps open."));
            }
            string last = PlayerPrefs.GetString(PrefLastMap, "");
            lastMapPath = lastGameMap = lastGameMapFolder = "";
            string[] parts = last.StartsWith(GameMapMark, StringComparison.Ordinal) ? last.Split('|') : null;
            if (parts != null && parts.Length == 3 && Directory.Exists(parts[1])) { lastGameMapFolder = parts[1]; lastGameMap = parts[2]; }
            else if (parts == null && last.Length > 0 && File.Exists(last)) lastMapPath = last;
        }

        private void DrawContinue()
        {
            if (lastProject.Length > 0)
            {
                if (IntroButton("Continue project: " + Path.GetFileName(lastProject.TrimEnd('\\', '/')), "Continue project", !dirty)) ContinueProject(lastProject);
                if (lastProjectNote.Length > 0) Mini(lastProjectNote);
            }
            string name = lastMapPath.Length > 0 ? Path.GetFileName(lastMapPath) : lastGameMap;
            if (name.Length > 0 && IntroButton("Continue map: " + name, "Continue map", !dirty && lastProject.Length == 0)) ContinueMap();
        }

        private void ContinueProject(string folder)
        {
            if (InProject && GameFileSystem.SameFolder(folder, gameFolder)) { GoToPlace(folder, false); return; }
            LeaveGameData(() =>
            {
                TryLoadProjectFolder(folder, false);
                if (gameDataLoadFailed) ShowMessage("Could not load project", gameStatus);
                else GoToPlace(folder, true);
            });
        }

        private void GoToPlace(string folder, bool ahead)
        {
            introOpen = false;
            SessionStore.Data at = SessionStore.Load(PlaceDir(folder));
            statusMessage = "Continued the project " + Path.GetFileName(gameFolder) + ".";
            if (at == null) return;
            int maps = OpenSession(at, ahead);
            if (at.Screen == "dialogues") OpenKeptDialogue(at);
            Action show = Places().Where(p => p.Name == at.Screen).Select(p => p.Show).FirstOrDefault();
            if (show != null) show();
            statusMessage = "Continued the project " + Path.GetFileName(gameFolder) + (maps == 0 ? "." : ", and opened " + maps + (maps == 1 ? " map." : " maps."));
        }

        private void OpenKeptDialogue(SessionStore.Data at)
        {
            if (graph != null && graphDirty) return;
            EnsureStoryData();
            if (at.Dialogue.Length > 0) { if (File.Exists(at.Dialogue)) LoadGraph(at.Dialogue); }
            else if (at.GameDialogue >= 0 && at.GameDialogue < ScriptsLst().Length) LoadGameDialogue(at.GameDialogue);
        }

        private void ContinueMap()
        {
            introOpen = false;
            if (lastMapPath.Length > 0) { OpenOrShow(lastMapPath); return; }
            string name = lastGameMap;
            if (gameFs != null && GameFileSystem.SameFolder(lastGameMapFolder, gameFolder)) { ShowGameMap(name); return; }
            LeaveGameData(() => { TryLoadGameFolder(lastGameMapFolder, true); if (!gameDataLoadFailed) ShowGameMap(name); });
        }

        private void ShowGameMap(string name)
        {
            int at = mapTabs.FindIndex(t => t.Path == null && string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));
            if (at < 0) OpenFromGame(name); else SwitchToTab(at);
        }

        /// <summary>The map in front is the one to continue. A map from the game data has no file, so its game folder is kept with it.</summary>
        private void RememberFrontMap()
        {
            if (map == null) return;
            if (!string.IsNullOrEmpty(currentPath)) RememberMap(currentPath);
            else if (gameMapNames != null && gameMapNames.Contains(map.Name, StringComparer.OrdinalIgnoreCase))
                PlayerPrefs.SetString(PrefLastMap, GameMapMark + gameFolder + "|" + map.Name);
        }
    }
}
