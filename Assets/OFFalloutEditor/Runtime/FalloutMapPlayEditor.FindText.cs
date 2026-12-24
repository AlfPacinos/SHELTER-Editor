using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Find text in every dialogue and script of the open game folder, including mods.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private bool findOpen;
        private string findText = "", findStatus = "";
        private int findKind;
        private bool findCut;
        private int findsDone;
        private List<(string where, string line, int tile, int elevation, int pid)> findHits = new List<(string, string, int, int, int)>();
        private Vector2 findScroll;
        private const int FindMost = 200;

        private void OpenFindText()
        {
            if (gameFs == null) { ShowMessage("Find text", "Load the game folder first: the editor looks in its dialogues and scripts."); return; }
            findOpen = true;
        }

        private void RunFind()
        {
            string term = (findText ?? "").Trim();
            findHits.Clear(); findCut = false; ResetReplacePreview();
            if (term.Length < 2) { findStatus = "Type at least 2 characters."; return; }
            if (gameFs == null) { findStatus = "Load the game folder first."; return; }
            int hits = 0;
            findsDone++;
            bool doDialogue = findKind == 0 || findKind == 2 || findKind == 4;
            bool doScripts = findKind == 1 || findKind == 2 || findKind == 4;
            bool doMaps = findKind == 3 || findKind == 4;
            if (doDialogue)
                foreach (string name in dialogueNames)
                {
                    byte[] data = gameFs.ReadFile(DialogueDocument.Folder + "/" + name.ToLowerInvariant());
                    if (data == null) continue;
                    DialogueDocument doc = DialogueDocument.Read(name, data);
                    foreach (DialogueEntry e in doc.Entries)
                    {
                        string text = e.Text ?? "";
                        int at = text.IndexOf(term, StringComparison.OrdinalIgnoreCase);
                        if (at < 0) continue;
                        if (++hits > FindMost) { findCut = true; break; }
                        findHits.Add((doc.Name, "{" + e.Id + "} " + Around(text, at, term.Length), -1, 0, 0));
                    }
                    if (findCut) break;
                }
            if (doScripts && !findCut && protos != null)
                foreach (string script in protos.ScriptNames)
                {
                    byte[] data = gameFs.ReadFile("scripts/" + script.ToLowerInvariant() + ".int");
                    if (data == null) continue;
                    foreach (string run in Words(data))
                    {
                        int at = run.IndexOf(term, StringComparison.OrdinalIgnoreCase);
                        if (at < 0) continue;
                        if (++hits > FindMost) { findCut = true; break; }
                        findHits.Add((script + ".int", Around(run, at, term.Length), -1, 0, 0));
                    }
                    if (findCut) break;
                }
            if (doMaps && !findCut) FindInMaps(term, ref hits);
            findStatus = hits == 0 ? "No line has: " + term : (findCut ? "The first " + FindMost + " lines that have: " : hits + (hits == 1 ? " line has: " : " lines have: ")) + term;
        }

        /// <summary>Looks in every map of the game for the map script, and for the names of the objects on it.</summary>
        private void FindInMaps(string term, ref int hits)
        {
            foreach (string name in gameFs.ListMapNames())
            {
                string mapName = name.ToUpperInvariant();
                if (mapName.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
                    AddFindHit(mapName, "map name", -1, 0, 0, ref hits);
                byte[] data;
                FalloutMap m;
                try { data = gameFs.ReadMapForEdit(name); m = data == null ? null : FalloutMapIO.ReadBytes(data, protos.SubtypeOf); }
                catch (Exception) { continue; }
                if (m == null) continue;
                if (protos != null && m.ScriptIndex >= 0 && m.ScriptIndex < protos.ScriptNames.Length)
                {
                    string script = protos.ScriptNames[m.ScriptIndex] ?? "";
                    if (script.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
                        AddFindHit(mapName, "map script: " + script, -1, 0, 0, ref hits);
                }
                for (int e = 0; e < m.Objects.Length && !findCut; e++)
                    foreach (MapObject o in m.Objects[e])
                    {
                        if (o == null || protos == null) continue;
                        FindObjectInMap(mapName, o, term, o.Tile, e, 0, ref hits);
                        if (findCut) break;
                    }
                if (findCut) break;
            }
            if (!findCut && protos != null && !gameFs.IsFallout1)
            {
                WorldLocations w = WorldLocations.Load(gameFs);
                foreach (WorldLocation loc in w.Locations)
                {
                    if ((loc.Name ?? "").IndexOf(term, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    AddFindHit("World map", FoundPlace + loc.Name, -1, 0, 0, ref hits);
                    if (findCut) break;
                }
            }
        }

        /// <summary>Searches an object and what it carries. What is carried has no hex of its own: tile is the hex of the carrier.</summary>
        private void FindObjectInMap(string mapName, MapObject o, string term, int tile, int elevation, int depth, ref int hits)
        {
            if (o == null || findCut || depth > 4) return;
            if (protos.TryGet(o.Pid, out ProtoInfo p))
            {
                bool nameMatch = !string.IsNullOrEmpty(p.Name) && p.Name.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
                bool pidMatch = ProtoUsage.TryParsePid(term, out int wanted) && wanted == o.Pid;
                if (nameMatch || pidMatch)
                    AddFindHit(mapName,
                        (depth == 0 ? "" : "inside a container: ")
                        + (string.IsNullOrEmpty(p.Name) ? "PID 0x" + ((uint)o.Pid).ToString("X8") : p.Name)
                        + " (elevation " + elevation + ")",
                        tile, elevation, o.Pid, ref hits);
            }
            if (findCut) return;
            foreach (InventoryEntry inv in o.Inventory)
                if (inv.Item != null) FindObjectInMap(mapName, inv.Item, term, tile, elevation, depth + 1, ref hits);
        }

        private const string FoundPlace = "location: ";

        private void AddFindHit(string where, string line, int tile, int elevation, int pid, ref int hits)
        {
            if (++hits > FindMost) { findCut = true; hits = FindMost + 1; return; }
            findHits.Add((where, line, tile, elevation, pid));
        }

        /// <summary>Opens the map of a hit and selects the object that was found, not another one on the same hex.</summary>
        private void ShowFound(string name, int tile, int elevation, int pid)
        {
            FalloutMap before = map;
            OpenFromGame(name);
            if (map == before || tile < 0 || !map.HasElevation(elevation)) return;
            activeElevation = elevation;
            selectedObject = map.Objects[elevation].FirstOrDefault(o => o.Tile == tile && o.Pid == pid)
                ?? map.Objects[elevation].FirstOrDefault(o => o.Tile == tile && Holds(o, pid));
            pendingTab = SideTab.Objects;
            hasPendingTab = true;
            canvas.CenterOnHex(tile);
            RefreshCanvas();
        }

        private static bool Holds(MapObject o, int pid) { return o.Inventory.Any(i => i.Item != null && (i.Item.Pid == pid || Holds(i.Item, pid))); }

        private void ShowFoundPlace(string line)
        {
            OpenWorldMapEditor();
            if (!worldMapOpen) return;
            encountersOpen = false;
            selLocation = worldLocations.Locations.FindIndex(l => FoundPlace + l.Name == line);
            if (selLocation >= 0) CenterWorldOn(worldLocations.Locations[selLocation]);
        }

        /// <summary>The match with a few words on each side.</summary>
        private static string Around(string text, int at, int length)
        {
            int from = Math.Max(0, at - 40), to = Math.Min(text.Length, at + length + 60);
            return (from > 0 ? "..." : "") + text.Substring(from, to - from).Replace("\r", " ").Replace("\n", " ").Trim() + (to < text.Length ? "..." : "");
        }

        /// <summary>The runs of plain words inside a compiled script.</summary>
        private static IEnumerable<string> Words(byte[] data)
        {
            var sb = new StringBuilder();
            foreach (byte b in data)
            {
                if (b >= 32 && b < 127) { sb.Append((char)b); continue; }
                if (sb.Length >= 4) { string run = sb.ToString(); yield return run.Length > 200 ? run.Substring(0, 200) : run; }
                sb.Length = 0;
            }
            if (sb.Length >= 4) yield return sb.ToString();
        }

        private void DrawFindText()
        {
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, TopBarHeight - 26f), panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Back"))) { findOpen = false; GUIUtility.ExitGUI(); }
            Divider();
            GUILayout.Label("Find text in dialogues and scripts", accentStyle);
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();

            float sideW = Mathf.Clamp(UiWidth * 0.3f, 300f, 460f), top = TopBarHeight - 24f;
            GUILayout.BeginArea(new Rect(0, top, sideW, UiHeight - top), panelStyle);
            findText = TextField("Text to find", findText);
            if (findKind < 0 || findKind > 4) findKind = 2;
            findKind = Choice("findkind", "Look in", findKind, new[] { "Dialogues", "Scripts", "Dialogues and scripts", "Maps", "Dialogues, scripts and maps" });
            if (GUILayout.Button(Tip("Find now"))) RunFind();
            Mini(findStatus);
            DrawFindReplaceBlock();
            Wrap("Searches every dialogue .MSG and every script .INT of the open game folder and its mods, and the maps: the map script and the names of objects placed on them or inside containers. Fallout 2 also searches world map location names. A dialogue line shows its number; click the file name to open its text. A script shows the words around the match. A map hit opens the map and goes to the object. Replace with preview changes only dialogue and text .MSG files.");
            KeepTip(); GUILayout.EndArea();

            GUILayout.BeginArea(new Rect(sideW + 4f, top, UiWidth - sideW - 4f, UiHeight - top), panelStyle);
            findScroll = GUILayout.BeginScrollView(findScroll);
            string picked = null, pickedLine = "";
            int pickedTile = -1, pickedElevation = 0, pickedPid = 0;
            foreach (var hit in findHits)
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(hit.where, GUILayout.Width(150)))
                {
                    picked = hit.where; pickedLine = hit.line;
                    pickedTile = hit.tile; pickedElevation = hit.elevation; pickedPid = hit.pid;
                }
                GUILayout.Label(hit.line, wrapStyle);
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
            if (picked != null)
            {
                if (picked.EndsWith(".MSG", StringComparison.OrdinalIgnoreCase))
                {
                    findOpen = false;
                    pendingTab = SideTab.Dialogue; hasPendingTab = true; sideScroll = Vector2.zero;
                    // Text lines edited in the dialogue tab are not thrown away without a question.
                    ConfirmLose(TextLinesUnsaved(), "text lines have", () => { OpenDialogue(picked); statusMessage = dialogueStatus; });
                }
                else if (picked.EndsWith(".MAP", StringComparison.OrdinalIgnoreCase))
                {
                    findOpen = false;
                    ShowFound(picked, pickedTile, pickedElevation, pickedPid);
                }
                else if (pickedLine.StartsWith(FoundPlace, StringComparison.Ordinal)) { findOpen = false; ShowFoundPlace(pickedLine); }
                GUIUtility.ExitGUI();
            }
        }
    }
}
