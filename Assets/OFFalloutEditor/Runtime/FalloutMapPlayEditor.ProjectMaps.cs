using System.IO;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Maps in a project: those of its source games are read, and saved into the project, never back into the game.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private bool InProject { get { return gameFs != null && gameFs.IsProject; } }

        /// <summary>A map of a source game comes in without its place, so Save asks for one in the project.</summary>
        private void LoadSourceMap(string path)
        {
            LoadMapFile(path);
            currentPath = null;
            StoreActiveTab();
            RememberFrontMap();
            statusMessage = "Loaded " + map.Name + " from a source of the project. Save puts your copy into the project.";
        }

        /// <summary>Maps that were open before the project was may lie in one of its sources.</summary>
        private void DetachSourceMaps()
        {
            if (gameFs.SourceOf(currentPath) != null) currentPath = null;
            foreach (MapTab t in mapTabs) if (gameFs.SourceOf(t.Path) != null) t.Path = null;
        }

        private bool StopsSourceSave(string path)
        {
            string source = InProject ? gameFs.SourceOf(path) : null;
            if (source == null) return false;
            ShowMessage("Not saved", "This folder belongs to a source of the project, and sources are only read:\n" + source
                + "\n\nSave the map in the project instead:\n" + Path.Combine(WriteFolder, "maps"));
            return true;
        }
    }
}
