using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>A second game that is open only to take pieces from it. It is never changed.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const string PrefOtherGames = "OFFalloutEditor.Play.OtherGames", AnotherFolder = "Another folder...";
        private PieceImport.Side otherSide;
        private readonly SpriteThumbnails otherThumbs = new SpriteThumbnails();

        private string OtherName { get { return otherSide == null ? "" : Path.GetFileName(otherSide.Fs.GameRoot.TrimEnd('\\', '/')); } }

        /// <summary>The folders used before, and the games that lie beside a chosen M.U.C.K. stamps folder.</summary>
        private List<string> OtherGameFolders()
        {
            var list = PlayerPrefs.GetString(PrefOtherGames, "").Split('\n').Where(d => d.Length > 0).ToList();
            string stamps = PlayerPrefs.GetString(PrefStampDir, "");
            foreach (string at in stamps.Length == 0 ? new string[0] : new[] { stamps, Path.GetDirectoryName(stamps.TrimEnd('\\', '/')) ?? "" })
            {
                string games = Path.Combine(at, "games");
                if (at.Length > 0 && Directory.Exists(games)) list.AddRange(Directory.GetDirectories(games).OrderBy(d => d, StringComparer.OrdinalIgnoreCase));
            }
            return list.Where(d => Directory.Exists(d) && !GameFileSystem.SameFolder(d, gameFolder)).Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(12).ToList();
        }

        /// <summary>Asks for the folder of another game, and calls done when it is open.</summary>
        private void AskOtherGame(string title, string text, Action done)
        {
            List<string> known = OtherGameFolders();
            void Pick() { StartPicker(PickerMode.GameFolder, "Choose the folder of the other game", known.FirstOrDefault() ?? gameFolder, "", dir => { if (OpenOtherGame(dir)) done(); }); }
            if (known.Count == 0) { Pick(); return; }
            // Two folders can have the same last name.
            string[] names = known.Select(d => known.Count(o => Path.GetFileName(o) == Path.GetFileName(d)) > 1 ? d : Path.GetFileName(d)).ToArray();
            ShowChoices(title, text, names.Concat(new[] { AnotherFolder }).ToArray(), name =>
            {
                int at = Array.IndexOf(names, name);
                if (at < 0) Pick();
                else if (OpenOtherGame(known[at])) done();
            });
        }

        private bool OpenOtherGame(string dir)
        {
            if (otherSide != null && GameFileSystem.SameFolder(otherSide.Fs.GameRoot, dir)) return true;
            GameFileSystem fs = null;
            try
            {
                fs = GameFileSystem.Open(dir);
                if (gameFs != null && GameFileSystem.SameFolder(fs.GameRoot, gameFs.GameRoot)) throw new InvalidDataException("This is the game you have open. Choose another one.");
                ProtoDatabase db = ProtoDatabase.Load(fs);
                if (db.LoadedFileCount == 0) throw new InvalidDataException("There are no prototypes in this folder. Choose the folder that holds the master.dat of the game.");
                CloseOtherGame();
                otherSide = new PieceImport.Side(fs, db, new GameArt(fs));
                string folder = fs.GameRoot;
                PlayerPrefs.SetString(PrefOtherGames, string.Join("\n", new[] { folder }.Concat(PlayerPrefs.GetString(PrefOtherGames, "").Split('\n')
                    .Where(d => d.Length > 0 && !GameFileSystem.SameFolder(d, folder))).Take(8).ToArray()));
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
            {
                if (fs != null) fs.Dispose();
                ShowMessage("Could not open the other game", ex.Message);
                return false;
            }
        }

        private void CloseOtherGame()
        {
            otherThumbs.Clear();
            stampPictures.Clear();
            pieces = null;
            if (stampSet != null && stampSet == stampOtherSet) ShowStampSet(null);
            stampOtherSet = null;
            if (otherSide == null) return;
            otherSide.Art.Dispose();
            otherSide.Fs.Dispose();
            otherSide = null;
        }

        /// <summary>The open game was changed to the other one: there is nothing to take from it any more.</summary>
        private void CheckOtherGame()
        {
            if (otherSide != null && gameFs != null && GameFileSystem.SameFolder(otherSide.Fs.GameRoot, gameFs.GameRoot)) CloseOtherGame();
        }

        private PieceImport Importer() { return new PieceImport(otherSide, new PieceImport.Side(gameFs, protos, canvas.Art)); }

        /// <summary>Writes a plan into the open game and loads it again. False when that did not work.</summary>
        private bool BringOver(PieceImport import, PieceImport.Plan plan)
        {
            if (plan.Empty) return true;
            bool kept = stampLibraryFor == gameFs;
            try { import.Write(plan); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException)
            {
                ShowMessage("The pieces were not added", ex.Message);
                return false;
            }
            ReloadGameFolder();
            // The stamps were compared with this game already: it only has more pieces now.
            if (kept) stampLibraryFor = gameFs;
            return !gameDataLoadFailed;
        }

        private static string Many(int n, string one, string more) { return n + " " + (n == 1 ? one : more); }

        /// <summary>What will be written, in words.</summary>
        private string PlanText(PieceImport import, PieceImport.Plan plan)
        {
            var parts = new List<string>();
            if (plan.Protos.Count > 0) parts.Add(Many(plan.Protos.Count, "new piece", "new pieces"));
            int pictures = plan.Art.Count - plan.NewTiles;
            if (pictures > 0) parts.Add(Many(pictures, "new picture", "new pictures"));
            if (plan.NewTiles > 0) parts.Add(Many(plan.NewTiles, "new floor or roof tile", "new floor or roof tiles") + " (your game has room for " + import.Room("tiles") + " more)");
            return string.Join(", ", parts) + ". They go into " + gameFs.WriteFolder + ", at the end of the lists, so no number of your game changes.";
        }
    }
}
