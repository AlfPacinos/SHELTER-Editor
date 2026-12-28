using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Main menu art: writing the two pictures into the game or mod, and taking them out again.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private static readonly string[] MenuFiles = { MainMenuArt.Normal, MainMenuArt.HiRes };

        private string MenuPath(string file) { return Path.Combine(gameFs.WriteFolder, file.Replace('/', Path.DirectorySeparatorChar)); }

        private static string MarkOf(byte[] data)
        {
            using (var md5 = System.Security.Cryptography.MD5.Create()) return Convert.ToBase64String(md5.ComputeHash(data));
        }

        /// <summary>The menu pictures in the folder of the user that this editor wrote. Others are never taken away.</summary>
        private List<string> WrittenMenuFiles()
        {
            return MenuFiles.Where(f => PlayerPrefs.HasKey(PrefMenuArt + MenuPath(f)) && File.Exists(MenuPath(f))).ToList();
        }

        private bool IsOwnMenuFile(string file)
        {
            string path = MenuPath(file);
            return File.Exists(path) && PlayerPrefs.GetString(PrefMenuArt + path, "") == MarkOf(File.ReadAllBytes(path));
        }

        private void AskWriteMenuArt()
        {
            string text = "Close the game first.\n\nThis writes two pictures into " + gameFs.WriteFolder + ":\n"
                + "- art\\intrface\\mainmenu.frm, for the game itself\n"
                + "- art\\intrface\\hr_mainmenu.frm, for the Hi-Res Patch\n\n"
                + "A picture that is already there is kept as .bak. Take it out again... brings the old menu back.";
            ShowConfirm("Change the main menu?", text, WriteMenuArt);
        }

        private void WriteMenuArt()
        {
            try
            {
                WriteMenuFile(MainMenuArt.Normal, MakeMenuArt(false, MainMenuArt.Width, MainMenuArt.Height));
                WriteMenuFile(MainMenuArt.HiRes, MakeMenuArt(true, MainMenuArt.BigWidth, MenuBigHeight));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                ShowMessage("The main menu was not changed", ex.Message + "\n\nClose the game if it is running, then try again.");
                return;
            }
            menuArtWritten++;
            // A mod can stand above the folder that is written to.
            var hidden = new List<string>();
            foreach (string f in MenuFiles)
            {
                if (gameFs.ReadFile(f).AsSpan().SequenceEqual(File.ReadAllBytes(MenuPath(f)))) continue;
                gameFs.OwnerOf(f, out string name);
                hidden.Add(name);
            }
            if (hidden.Count > 0) ShowMessage("Written, but hidden", "The mod " + string.Join(" and ", hidden.Distinct()) + " has its own main menu, and the game uses that one. Turn the mod off, or move yours above it, to see your picture.");
            else ShowMessage("The main menu has your picture", "Start the game to see it. Without the Hi-Res Patch the game uses the normal picture, with it the large one.");
        }

        private void WriteMenuFile(string file, MainMenuArt.Indexed picture)
        {
            string path = MenuPath(file);
            byte[] data = MainMenuArt.ToFrm(picture);
            // A picture of an earlier try is no old menu worth keeping.
            SafeFile.Write(path, data, !IsOwnMenuFile(file));
            PlayerPrefs.SetString(PrefMenuArt + path, MarkOf(data));
        }

        private void AskRemoveMenuArt()
        {
            ShowConfirm("Bring the old main menu back?", "Close the game first.\n\nYour picture is taken out of " + gameFs.WriteFolder
                + ". Your PNG or JPG file is not touched. A menu that was there before comes back from its .bak copy.", RemoveMenuArt);
        }

        private void RemoveMenuArt()
        {
            var kept = new List<string>();
            try
            {
                foreach (string f in WrittenMenuFiles())
                {
                    string path = MenuPath(f);
                    if (!IsOwnMenuFile(f)) kept.Add(Path.GetFileName(path));
                    else if (File.Exists(path + ".bak")) SafeFile.Write(path, File.ReadAllBytes(path + ".bak"), false);
                    else File.Delete(path);
                    PlayerPrefs.DeleteKey(PrefMenuArt + path);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { ShowMessage("Could not bring the old menu back", ex.Message); return; }
            menuArtWritten++;
            if (kept.Count > 0) ShowMessage("Not touched", string.Join(" and ", kept) + " was changed by another program since, so it stays as it is.");
            else statusMessage = "The old main menu is back.";
        }
    }
}
