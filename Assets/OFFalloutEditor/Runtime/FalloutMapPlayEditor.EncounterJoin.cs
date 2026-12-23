using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Map tab: puts the open map in the game's list of random encounters.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private List<(string terrain, string map)> encounterMaps;
        private GameFileSystem encounterMapsFor;
        private string encounterLookFor;
        private string joinTerrain = "Desert", encounterLook = "";

        private void DrawEncounterJoin()
        {
            Section("Random encounters");
            if (gameFs == null || gameFs.IsFallout1 || map.Game != FalloutGame.Fallout2) { Mini("Only for Fallout 2, with its folder loaded."); return; }
            if (encounterMaps == null || encounterMapsFor != gameFs) { encounterMaps = EncounterMaps.Find(gameFs); encounterMapsFor = gameFs; encounterLookFor = null; }
            if (encounterLookFor != map.Name) { encounterLookFor = map.Name; encounterLook = MapMusic.Load(gameFs)?.LookupOf(map.Name) ?? ""; }
            if (encounterMaps.Count == 0) { Mini("This game has no list of random encounter maps."); return; }
            Mini("With its own enemies:");
            DrawMapMeets();
            GUILayout.Space(6);
            Mini("Or for anybody the game sends:");
            string name = Path.GetFileNameWithoutExtension(map.Name).ToUpperInvariant();
            List<string> now = encounterMaps.Where(m => m.map == name).Select(m => m.terrain).ToList();
            if (now.Count > 0)
            {
                Mini("The game picks " + map.Name + " for encounters in: " + string.Join(", ", now) + ", as one of " + encounterMaps.Count(m => m.terrain == now[0]) + " maps.");
                if (GUILayout.Button(Tip("Take out of random encounters"))) ShowConfirm("Take " + map.Name + " out?", "The game will not pick " + map.Name + " for random encounters any more. The map itself stays.", () => ChangeEncounterList(() => EncounterMaps.Leave(gameFs, map.Name), map.Name + " is no random encounter any more."));
                return;
            }
            string[] terrains = encounterMaps.Select(m => m.terrain).Distinct().ToArray();
            joinTerrain = terrains[Choice("jointerrain", "Terrain", Mathf.Max(0, Array.IndexOf(terrains, joinTerrain)), terrains)];
            if (GUILayout.Button(Tip("Add to random encounters")))
            {
                if (!MapNaming.IsValidMapName(map.Name, out string wrong)) { ShowMessage("Name the map first", wrong); return; }
                if (!gameFs.FileExists("maps/" + MapNaming.Normalize(map.Name).ToLowerInvariant())) { ShowMessage("Save the map first", "The game does not have " + map.Name + " yet. Click Save, then add it."); return; }
                ShowConfirm("Add " + map.Name + " to the random encounters?", "The game will pick it now and then when the player meets somebody in: " + joinTerrain + ".\n\nThis changes data\\maps.txt and data\\worldmap.txt; copies of both are kept. The map is not kept between visits, as with all encounters.", () => ChangeEncounterList(() =>
                {
                    int number = EncounterMaps.Join(gameFs, map, protos, joinTerrain);
                    if (map.MapIndex != number) { StartMapStep(); map.MapIndex = number; EndMapStep(); }
                }, map.Name + " is a random encounter in: " + joinTerrain + ". Save the map once more, then start a new game or travel to meet it."));
            }
            Mini("Then the player can meet any group of that land here.");
        }

        private void ChangeEncounterList(Action change, string done)
        {
            if (encounterDirty || encounterChanged) { ShowMessage("Save the encounters first", "The World Map has changes under Encounters that are not saved. They go in the same file."); return; }
            try
            {
                change();
                ForgetEncounterLists();
                statusMessage = done;
            }
            catch (Exception ex) { ShowMessage("Could not change the random encounters", ex.Message); }
        }
    }
}
