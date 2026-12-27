using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Map tab: the music of the open map, saved in the game's data\maps.txt.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const string NoMusic = "(no music)";
        private MapMusic mapMusic;
        private GameFileSystem mapMusicFor;
        private HashSet<string> musicFiles = new HashSet<string>();
        private List<string> musicNames = new List<string>();

        private void LoadMapMusic()
        {
            StopMusicPreview();
            mapMusicFor = gameFs;
            mapMusic = MapMusic.Load(gameFs);
            if (mapMusic == null) return;
            musicFiles = MapMusic.Files(gameFs.MusicFolders());
            musicNames = new[] { "" }.Concat(musicFiles.Concat(mapMusic.Used()).Distinct().OrderBy(n => n, StringComparer.Ordinal)).ToList();
        }

        private string MusicLabel(string name) { return name.Length == 0 ? NoMusic : musicFiles.Contains(name) ? name : name + " (no file)"; }

        private void DrawMapMusic()
        {
            GUILayout.Space(6);
            Section("Music");
            if (gameFs == null) { Mini("Load the game folder to choose the music of this map."); return; }
            if (map.Game != FalloutGame.Fallout2 || gameFs.IsFallout1) { Mini("Only for Fallout 2. Fallout 1 has its music fixed inside the program."); return; }
            if (mapMusicFor != gameFs) LoadMapMusic();
            if (!string.IsNullOrEmpty(musicPreviewMap) && (map == null || musicPreviewMap != map.Name)) StopMusicPreview();
            if (mapMusic == null) { Mini("This game has no data\\maps.txt, where the game keeps the music of its maps."); return; }
            string now = mapMusic.Of(map.Name).ToLowerInvariant();
            var names = musicNames.Contains(now) ? musicNames : musicNames.Concat(new[] { now }).ToList();
            int at = names.IndexOf(now), picked = Choice("mapmusic", "Map music", at, names.Select(MusicLabel).ToArray());
            if (picked != at) { PickMapMusic(names[picked]); GUIUtility.ExitGUI(); }
            Mini(mapMusic.IndexOf(map.Name) < 0
                ? map.Name + " is not in the game's list of maps yet, so it plays no music. Pick one and the editor adds it to the list."
                : "Saved in the game's data\\maps.txt as soon as you pick it, not in the map file. For your own music, put an .acm file in the game's sound\\music folder.");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("Preview"))) { PreviewMusic(names.Count > 0 ? names[Mathf.Clamp(picked, 0, names.Count - 1)] : ""); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Stop"))) { StopMusicPreview(); GUIUtility.ExitGUI(); }
            GUILayout.EndHorizontal();
            if (!string.IsNullOrEmpty(musicPreviewStatus)) Mini(musicPreviewStatus);
            if (GUILayout.Button(Tip("Add music file...")))
            {
                pickerExt = ".ACM";
                StartPicker(PickerMode.OpenFile, "Add a music file (.acm)", DefaultMapDir(), "", AddMusicFile);
                GUIUtility.ExitGUI();
            }
        }

        private void AddMusicFile(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
            if (!path.EndsWith(".acm", StringComparison.OrdinalIgnoreCase)) { ShowMessage("Not a music file", "Only .acm files can be added."); return; }
            // Pick the first existing music folder, or create data\sound\music.
            string target = null;
            foreach (string full in MapMusic.Folders(gameFs.GameRoot))
            {
                if (Directory.Exists(full)) { target = full; break; }
            }
            if (target == null)
            {
                target = Path.Combine(gameFs.WriteFolder, "sound", "music");
                try { Directory.CreateDirectory(target); } catch (Exception ex) { ShowMessage("Could not create folder", ex.Message); return; }
            }
            try
            {
                string dest = Path.Combine(target, Path.GetFileName(path));
                if (File.Exists(dest)) { ShowMessage("Already there", "The game's music folder already has a track with this name:\n" + dest + "\n\nRename your file and add it again."); return; }
                File.Copy(path, dest);
                LoadMapMusic();
                statusMessage = "Added music: " + Path.GetFileNameWithoutExtension(path);
            }
            catch (Exception ex) { ShowMessage("Could not add music", ex.Message); }
        }

        private void PickMapMusic(string music)
        {
            if (!MapNaming.IsValidMapName(map.Name, out string wrong)) { ShowMessage("Name the map first", wrong); return; }
            if (mapMusic.IndexOf(map.Name) >= 0) { SaveMapMusic(music); return; }
            if (music.Length == 0) return;
            ShowConfirm("Add " + map.Name + " to the game?", "The game finds the music of a map by its name in data\\maps.txt, and " + map.Name + " is not there.\n\nAdd it at the end of the list, with this music? The map also gets its number there as its map index.", () => SaveMapMusic(music));
        }

        private void SaveMapMusic(string music)
        {
            try
            {
                // Read again: another program, or the world map screen of a mod, may have changed the list.
                MapMusic list = MapMusic.Load(gameFs) ?? mapMusic;
                int index = list.IndexOf(map.Name);
                bool added = index < 0;
                if (added) index = list.Add(map.Name);
                list.Set(map.Name, music);
                gameFs.NeedVisible("data/maps.txt");
                SafeFile.WriteText(Path.Combine(gameFs.WriteFolder, "data", "maps.txt"), list.Text, true);
                LoadMapMusic();
                if (added) { mapIndexLookup = null; mapNumbers = null; }
                if (added && !worldDirty) worldLocations = null; // The world map screen lists the maps too.
                if (added && map.MapIndex != index) { StartMapStep(); map.MapIndex = index; EndMapStep(); }
                bool taken = mapMusic != null && mapMusic.Of(map.Name).Equals(music, StringComparison.OrdinalIgnoreCase);
                statusMessage = !taken ? "Wrote data\\data\\maps.txt, but a mod has its own list that comes first, so the game will not use it."
                    : music.Length == 0 ? map.Name + " plays no music now." : map.Name + " plays " + music + " now." + (added ? " It is map " + index + " of the game: save the map too." : "");
            }
            catch (Exception ex) { ShowMessage("Could not save the music", ex.Message); }
        }
    }
}
