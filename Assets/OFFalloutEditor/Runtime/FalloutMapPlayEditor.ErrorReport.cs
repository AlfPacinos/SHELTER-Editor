using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Report a problem: writes a small text file with the version, what is open, and the last errors, to a place the user chooses.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private void AskErrorReport()
        {
            pickerExt = ".TXT";
            string start = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            string name = "shelter_report_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".txt";
            StartPicker(PickerMode.SaveFile, "Save error report", start, name, path =>
            {
                if (!path.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)) path += ".txt";
                try
                {
                    List<string> tabs = mapTabs.Select(t => t.Name + (t.Dirty || t.PendingCommit ? " *" : "")).ToList();
                    File.WriteAllText(path, ErrorLog.Build(Version, gameFolder, gameFs != null && gameFs.IsFallout1,
                        gameFs == null ? null : gameFs.ModNames, tabs, ScreenName(), statusMessage));
                    statusMessage = "Error report saved: " + path;
                    ShowMessage("Report saved", "The report is in:\n" + path + "\n\nIt has the version, the open maps, the mods and the last errors. It does not hold the full paths of your folders. Read it before you share it.");
                }
                catch (Exception ex) { ShowMessage("Could not save the report", ex.Message); }
            });
        }

        private string ScreenName()
        {
            if (chrCheckOpen) return "Critter check";
            if (headScreenOpen) return "Talking heads";
            if (charactersOpen) return modelOpen ? "3D model" : "Characters";
            if (optionsOpen) return "Options";
            if (whatsNewOpen) return "What's new";
            if (cacheOpen) return "Cache";
            if (stampFilesOpen) return "Stamp files";
            if (piecesOpen) return "Pieces from other games";
            if (sceneryOpen) return "New scenery";
            if (menuArtOpen) return "Main menu art";
            if (f1WorldOpen) return "Fallout 1 world map";
            if (helpOpen) return "Help";
            if (introOpen) return "Start screen";
            if (tutorialOpen) return "Tutorial";
            if (projectsOpen) return projectNew ? "Start a new project" : "Open project";
            if (modsOpen) return "Mods";
            if (modExportOpen) return "Export as a mod";
            if (modCheckOpen) return "Check my mod";
            if (findOpen) return "Find text";
            if (designerOpen) return "Dialogue designer";
            if (questEditorOpen) return "Quest editor";
            if (worldMapOpen) return "World map";
            if (tilesetsOpen) return "Tilesets";
            if (protoEditorOpen) return "Items and scenery";
            if (fixboyOpen) return "Fix-Boy recipes";
            if (perksOpen) return "Perks";
            if (encounterOpen) return "Encounter planner";
            if (UsesMapToolsScreen()) return "Map tools";
            return "Map editor";
        }

        private bool UsesMapToolsScreen() { return usesOpen || cavePlannerOpen || linkPickOpen || dayOpen || moduleEdit != null; }
    }
}
