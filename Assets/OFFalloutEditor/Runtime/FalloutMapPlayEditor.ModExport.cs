using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Export as a mod: gathers what the user changed and writes it as a folder or .zip to share.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const string PrefModDir = "OFFalloutEditor.Play.ModFolder";
        private static readonly string[] ModLayoutNames = { "sfall mods folder", "Loose files (data folder)" };

        private bool modExportOpen, modPreview;
        private ModScan modScan;
        private IEnumerator<string> modScanRun;
        private string modScanStep = "", modName = "", modAuthor = "", modAbout = "", modWritten = "", modUnsaved = "", modGame = "";
        private ModLayout modLayout = ModLayout.Sfall;
        private bool modAsFolder = true, modAsZip = true;
        /// <summary>Ticks the user set, kept when looking again.</summary>
        private readonly Dictionary<string, bool> modTicks = new Dictionary<string, bool>();
        private List<string> modAdvice;
        private string modReadme = "", modReadmeKey;
        private Vector2 modFormScroll, modListScroll;


        private void OpenModExport()
        {
            if (gameFs == null) { ShowMessage("Export as a mod", "Load the game folder first: the editor compares your files with those of the game."); return; }
            if (moduleEdit != null) { ShowMessage("Export as a mod", "Close the cave module first."); return; }
            if (!GameFileSystem.SameFolder(modGame, gameFs.WriteFolder))
            {
                // Another game or mod: the ticks were for other files.
                modTicks.Clear();
                if (modGame.Length > 0) modName = modAbout = "";
                modGame = gameFs.WriteFolder;
                modLayout = gameFs.IsFallout1 ? ModLayout.Loose : ModLayout.Sfall;
                if (OpenMod != null) { ModWork mod = ModWork.Load(gameFs.GameRoot, OpenMod); modName = mod.Name; modAuthor = mod.Author; modAbout = mod.About; }
            }
            if (modName.Length == 0) modName = map == null ? "mymod" : ModPackage.CleanName(MapNaming.BaseName(map.Name));
            modExportOpen = true;
            modMoveTo = null;
            modWritten = "";
            StartModScan();
        }

        private void StartModScan()
        {
            openChoiceKey = null;
            modAdvice = null;
            modReadmeKey = null;
            modScan = new ModScan(gameFs, currentPath);
            modScanRun = modScan.Run();
            modScanStep = "Starting";
        }

        /// <summary>Works a moment in each picture, so the window stays alive with thousands of files.</summary>
        private void StepModScan(float seconds)
        {
            if (modScanRun == null) return;
            float until = Time.realtimeSinceStartup + seconds;
            try
            {
                do
                {
                    if (modScanRun.MoveNext()) { modScanStep = modScanRun.Current; continue; }
                    modScanRun = null;
                    foreach (ModFile f in modScan.Files) if (modTicks.TryGetValue(f.Rel, out bool on)) f.On = on;
                    foreach (ModFile f in modScan.Files.Where(f => f.On)) MeasureModFile(f);
                } while (modScanRun != null && Time.realtimeSinceStartup < until);
            }
            catch (Exception ex)
            {
                modScanRun = null;
                modScan = null;
                ShowMessage("Could not look through the game folder", ex.Message);
            }
        }

        private void MeasureModFile(ModFile f)
        {
            if (f.Size >= 0) return;
            try { f.Size = f.Read(gameFs).Length; } catch (Exception) { f.Size = 0; }
        }

        private void TickModFile(ModFile f, bool on)
        {
            if (f.On == on) return;
            f.On = on;
            modTicks[f.Rel] = on;
            if (on) MeasureModFile(f);
            modAdvice = null;
            modReadmeKey = null;
            modWritten = "";
        }

        private ModPackage MakeModPackage()
        {
            return new ModPackage(gameFs, modScan.Files) { Name = ModPackage.CleanName(modName), Author = modAuthor, About = modAbout, Layout = modLayout, AsFolder = modAsFolder, AsZip = modAsZip };
        }

        /// <summary>Work that is only on screen is not on disk, so it cannot go into the mod.</summary>
        private string ModUnsaved()
        {
            List<string> lost = UnsavedWork();
            if (dirty || pendingCommit) lost.Insert(0, "the map " + map.Name);
            return lost.Count == 0 ? "" : "Not saved, so your last changes are not in the mod: " + string.Join(", ", lost) + ". Save first, then click Look again.";
        }

        private void AskWriteMod()
        {
            ModPackage p = MakeModPackage();
            if (p.Name.Length == 0) { ShowMessage("Give the mod a name", "Use small letters, digits, _ or -."); return; }
            if (p.Files.Count == 0) { ShowMessage("Nothing to export", "Tick at least one file."); return; }
            if (!modAsFolder && !modAsZip) { ShowMessage("Choose what to write", "Tick Folder, .zip file, or both."); return; }
            string start = PlayerPrefs.GetString(PrefModDir, "");
            if (!Directory.Exists(start)) start = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            StartPicker(PickerMode.GameFolder, "Choose where to put the mod " + p.Name, start, "", target => PickModFolder(p, target));
        }

        private void PickModFolder(ModPackage p, string target)
        {
            string wrong = p.WrongPlace(target);
            if (wrong != null) { ShowMessage("Choose another folder", wrong); return; }
            PlayerPrefs.SetString(PrefModDir, target);
            List<string> ask = p.InTheWay(target);
            string unsaved = ModUnsaved();
            if (unsaved.Length > 0) ask.Add(unsaved);
            int foreign = p.Files.Count(f => f.Foreign);
            if (foreign > 0) ask.Add(foreign + " of the files are other people's work (" + string.Join(", ", p.Files.Where(f => f.Foreign).Select(f => f.Mod).Distinct().Take(6)) + "). Did their authors allow you to share them?");
            if (ask.Count == 0) WriteMod(p, target);
            else ShowConfirm("Write the mod?", string.Join("\n\n", ask), () => WriteMod(p, target));
        }

        private void WriteMod(ModPackage p, string target)
        {
            try
            {
                List<string> problems = p.Write(target, SubtypeResolver);
                string where = string.Join("\n", new[] { p.AsFolder ? p.FolderIn(target) : null, p.AsZip ? p.ZipIn(target) : null }.Where(w => w != null));
                if (problems.Count > 0)
                {
                    ShowMessage("The mod was written, but it is not right", "Do not share it yet. Click Look again and write it once more.\n\n" + string.Join("\n", problems.Take(20)) + "\n\n" + where);
                    return;
                }
                modWritten = target;
                int maps = p.Files.Count(f => f.IsMap);
                statusMessage = "Wrote the mod " + p.Name + ".";
                ShowMessage("The mod is ready", p.Files.Count + " file(s) and a readme:\n" + where + "\n\nRead back and compared: all the same." + (maps > 0 ? " " + maps + " map(s) opened again." : "") + " Not tried in the game: install it in a clean copy of the game before you share it."
                    + (p.Layout == ModLayout.Sfall ? "\n\nThe line for mods\\mods_order.txt is: " + p.Name : ""));
            }
            catch (Exception ex) { ShowMessage("Could not write the mod", ex.Message); }
        }
    }
}
