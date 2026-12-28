using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Opens the project in a chosen folder. For a game or a mod it offers what one can do with it.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const string MakeProjectOfIt = "Start a new project with this folder", OpenWithoutProject = "Open this folder without a project";

        private void OpenProject(string folder)
        {
            string project = ProjectAbove(folder);
            if (project != null) { LeaveGameData(() => { TryLoadProjectFolder(project, true); projectsOpen = gameDataLoadFailed; }); return; }
            string[] below = new string[0];
            string root = null;
            try
            {
                below = Directory.GetDirectories(folder).Where(ProjectFile.IsProjectFolder).ToArray();
                root = GameFolder.Meant(folder, true, out _);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { ShowMessage("Could not read the folder", ex.Message); return; }
            if (below.Length > 0) ShowChoices("Which project?", "These projects are in the folder you chose. Click one to open it.", below, OpenProject);
            else if (root != null) OfferProjectOf(root);
            else ShowMessage("Not a project", "There is no project in this folder:\n" + folder + "\n\nTo make one, click Back, then Start a new project... on the start screen.");
        }

        /// <summary>The project that a folder is, or lies in; null without one.</summary>
        private static string ProjectAbove(string folder)
        {
            for (string at = folder; !string.IsNullOrEmpty(at); at = Path.GetDirectoryName(at))
                if (ProjectFile.IsProjectFolder(at)) return at;
            return null;
        }

        /// <summary>Asks to put a mod above its game when the project has them the other way round.</summary>
        private void OfferSourceOrder(string folder)
        {
            List<string> now = ProjectFile.ReadSources(folder), better = ProjectOrder.Repaired(now);
            if (now.SequenceEqual(better)) return;
            ShowConfirm("Put the mod above its game?", "In this project a game stands above a mod that is made for it. The upper one wins, so the objects of the mod are missing, "
                + "and many of its maps do not open.\n\nClick OK to use this order:\n\n" + string.Join("\n", better.Select((s, i) => i + 1 + ". " + s)), () => LeaveGameData(() =>
            {
                try
                {
                    List<string> off = ProjectFile.ReadDisabledSources(folder);
                    ProjectFile.Write(folder, ProjectFile.ReadName(folder), better, off, ProjectFile.ReadFilters(folder));
                }
                catch (Exception ex) { ShowMessage("Could not save project", ex.Message); return; }
                TryLoadProjectFolder(folder, true);
                if (projectsOpen) OpenProjects(false);
            }));
        }

        private void OfferProjectOf(string root)
        {
            string text = Path.GetFileName(root) + " is a game or a mod, and not a project yet.\n\nA project is a folder of its own that reads the maps, art and scripts of this one, and never changes it. "
                + "Its dialogues and quests come with one click on Import all dialogues and quests.\n\nWithout a project you see all of it at once, and what you save goes into the folder of the mod or game itself.\n";
            ShowChoices("What do you want to do with it?", text, new[] { MakeProjectOfIt, OpenWithoutProject }, pick =>
            {
                if (pick == OpenWithoutProject) { LeaveGameData(() => OpenGameFolder(root, () => projectsOpen = gameDataLoadFailed)); return; }
                OpenProjects(true);
                newProjectName = Path.GetFileName(root) + " project";
                AddSource(newProjectSources, root);
            });
        }
    }
}
