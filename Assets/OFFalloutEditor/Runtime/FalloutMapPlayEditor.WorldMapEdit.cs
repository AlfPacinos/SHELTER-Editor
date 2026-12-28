using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The side panel of the world map editor: the location list and the picked location's fields and entrances.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private string locationSearch = "";
        private Vector2 locationListScroll, locationEditScroll;
        private string[] worldMapNames;

        /// <summary>Opens the map of a location: double click in the world map view or in the list. Uses the first entrance that is on.</summary>
        private void OpenLocationMap(int index)
        {
            if (worldLocations == null || index < 0 || index >= worldLocations.Locations.Count) return;
            selLocation = index;
            worldDragging = worldPanning = false;
            WorldLocation l = worldLocations.Locations[index];
            WorldMapPick pick = WorldMapOpen.Target(worldLocations, l);
            if (pick == null)
            {
                statusMessage = "No map for " + (string.IsNullOrEmpty(l.Name) ? "this location" : l.Name) + " in data\\maps.txt.";
                return;
            }
            WorldEntrance entrance = pick.Entrance;
            worldMapOpen = false;
            ConfirmDiscardThen(() =>
            {
                FalloutMap before = map;
                OpenFromGame(pick.File);
                worldOpened++;
                if (map != before && entrance.Tile >= 0) JumpTo(entrance.Tile, Mathf.Max(0, entrance.Elevation));
            });
        }

        private void NewLocation()
        {
            float sideW = Mathf.Clamp(UiWidth * 0.34f, 320f, 480f), top = TopBarHeight - 24f;
            Vector2 c = new Vector2(((UiWidth - sideW) * 0.5f - worldPan.x) / worldZoom, ((UiHeight - top) * 0.5f - worldPan.y) / worldZoom);
            var l = new WorldLocation { Name = "New Location " + worldLocations.Locations.Count, X = Mathf.RoundToInt(c.x), Y = Mathf.RoundToInt(c.y), StartOn = true, Size = "Small" };
            string firstMap = map != null ? worldLocations.Maps.FirstOrDefault(m => m.File == (map.Name ?? "").ToUpperInvariant())?.LookupName : null;
            l.Entrances.Add(new WorldEntrance { Map = firstMap ?? (worldLocations.Maps.Count > 0 ? worldLocations.Maps[0].LookupName : "") });
            worldLocations.Locations.Add(l);
            selLocation = worldLocations.Locations.Count - 1;
            worldDirty = true;
        }

        private void DrawLocationPanel()
        {
            GUILayout.BeginVertical(panelStyle, GUILayout.Height(Mathf.Min(230f, UiHeight * 0.3f)));
            GUILayout.BeginHorizontal();
            GUILayout.Label("Find", GUILayout.Width(40));
            locationSearch = GUILayout.TextField(locationSearch);
            GUILayout.EndHorizontal();
            locationListScroll = GUILayout.BeginScrollView(locationListScroll);
            string find = locationSearch.Trim().ToLowerInvariant();
            for (int i = 0; i < worldLocations.Locations.Count; i++)
            {
                WorldLocation l = worldLocations.Locations[i];
                if (find.Length > 0 && !l.Name.ToLowerInvariant().Contains(find)) continue;
                string label = i.ToString("00") + "  " + l.Name + (l.StartOn ? "" : "  (hidden)");
                if (GUILayout.Button(label, i == selLocation ? accentStyleButton : GUI.skin.button))
                {
                    bool picked = i != selLocation;
                    if (picked) { selLocation = i; CenterWorldOn(l); }
                    if (Event.current.clickCount == 2) { OpenLocationMap(i); GUIUtility.ExitGUI(); }
                    else if (picked) GUIUtility.ExitGUI();
                }
            }
            GUILayout.EndScrollView();
            GUILayout.EndVertical();

            locationEditScroll = GUILayout.BeginScrollView(locationEditScroll);
            if (selLocation < 0 || selLocation >= worldLocations.Locations.Count) Box("Pick a location on the map or in the list, or add one with New location.");
            else DrawLocationFields(worldLocations.Locations[selLocation]);
            GUILayout.EndScrollView();
        }

        private void DrawLocationFields(WorldLocation l)
        {
            float oldLabel = fieldLabelWidth;
            fieldLabelWidth = 130f;
            Bold("Location " + selLocation.ToString("00"));
            string name = TextField("Name", l.Name);
            int x = IntField("World X", l.X), y = IntField("World Y", l.Y);
            bool on = GUILayout.Toggle(l.StartOn, Tip(" Known at the start of the game"));
            GUILayout.BeginHorizontal();
            GUILayout.Label("Circle size", GUILayout.Width(fieldLabelWidth));
            int size = GUILayout.Toolbar(System.Array.IndexOf(WorldLocations.Sizes, l.Size), UiTips.Tips(WorldLocations.Sizes, "Size:"));
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Locked", GUILayout.Width(fieldLabelWidth));
            string[] locks = { "Not set", "Off", "On" };
            int lockIndex = GUILayout.Toolbar(l.LockState == "On" ? 2 : l.LockState == "Off" ? 1 : 0, locks);
            GUILayout.EndHorizontal();
            int town = IntField("Town map art", l.TownmapArt), label = IntField("Town map label art", l.TownmapLabelArt);
            if (name != l.Name || x != l.X || y != l.Y || on != l.StartOn || WorldLocations.Sizes[Mathf.Max(0, size)] != l.Size || town != l.TownmapArt || label != l.TownmapLabelArt
                || (lockIndex == 0 ? "" : locks[lockIndex]) != l.LockState)
            {
                l.Name = name; l.X = x; l.Y = y; l.StartOn = on; l.Size = WorldLocations.Sizes[Mathf.Max(0, size)];
                l.TownmapArt = town; l.TownmapLabelArt = label; l.LockState = lockIndex == 0 ? "" : locks[lockIndex];
                worldDirty = true;
            }
            Mini("Town map art -1: the location has no town map; travel goes straight to entrance 0.");
            DrawTownLabel(l);
            if (selLocation < worldLocations.OriginalCount) Mini("Scripts find locations by number, so game locations cannot be removed. Untick \"Known\" to hide one.");
            else if (GUILayout.Button(Tip("Remove this location"))) { worldLocations.Locations.RemoveAt(selLocation); selLocation = -1; worldDirty = true; fieldLabelWidth = oldLabel; GUIUtility.ExitGUI(); }

            GUILayout.Space(8);
            Bold("Entrances");
            if (worldMapNames == null || worldMapNames.Length != worldLocations.Maps.Count) worldMapNames = worldLocations.Maps.Select(m => m.LookupName + "  (" + m.File + ")").ToArray();
            for (int n = 0; n < l.Entrances.Count; n++)
            {
                WorldEntrance e = l.Entrances[n];
                GUILayout.BeginVertical(boxStyle);
                GUILayout.BeginHorizontal();
                GUILayout.Label("Entrance " + n, boldStyle, GUILayout.Width(88));
                bool eOn = GUILayout.Toggle(e.On, Tip(" On"));
                GUILayout.FlexibleSpace();
                WorldMapEntry target = worldLocations.MapByName(e.Map);
                GUI.enabled = target != null && target.File != null;
                if (GUILayout.Button(Tip("Open map"), GUILayout.Width(88))) { string file = target.File; worldMapOpen = false; ConfirmDiscardThen(() => { OpenFromGame(file); if (map != null && e.Tile >= 0) JumpTo(e.Tile, Mathf.Max(0, e.Elevation)); }); }
                GUI.enabled = true;
                if (GUILayout.Button(Tip("x"), GUILayout.Width(24)) && l.Entrances.Count > 1) { l.Entrances.RemoveAt(n); worldDirty = true; GUILayout.EndHorizontal(); GUILayout.EndVertical(); GUIUtility.ExitGUI(); break; }
                GUILayout.EndHorizontal();
                int mapIndex = Mathf.Max(0, worldLocations.Maps.FindIndex(m => m == target));
                int picked = Pick("wm" + selLocation + "e" + n, mapIndex, worldMapNames, 0);
                if (target == null) GUILayout.Label("Map \"" + e.Map + "\" is not in data\\maps.txt.", accentStyle);
                int tx = IntField("Town map X", e.TownX), ty = IntField("Town map Y", e.TownY);
                int el = IntField("Elevation (-1 = map start)", e.Elevation), tile = IntField("Hex (-1 = map start)", e.Tile), rot = IntField("Facing (0-5)", e.Rotation);
                string newMap = picked != mapIndex && picked < worldLocations.Maps.Count ? worldLocations.Maps[picked].LookupName : e.Map;
                if (eOn != e.On || tx != e.TownX || ty != e.TownY || el != e.Elevation || tile != e.Tile || rot != e.Rotation || newMap != e.Map)
                {
                    e.On = eOn; e.TownX = tx; e.TownY = ty; e.Elevation = Mathf.Clamp(el, -1, 2); e.Tile = Mathf.Clamp(tile, -1, MapConstants.HexCount - 1);
                    e.Rotation = Mathf.Clamp(rot, 0, 5); e.Map = newMap;
                    worldDirty = true;
                }
                GUILayout.EndVertical();
            }
            GUI.enabled = l.Entrances.Count < 10;
            if (GUILayout.Button(Tip("Add entrance"))) { l.Entrances.Add(new WorldEntrance { Map = l.Entrances.Count > 0 ? l.Entrances[0].Map : "" }); worldDirty = true; }
            GUI.enabled = true;
            fieldLabelWidth = oldLabel;
        }
    }
}
