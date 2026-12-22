using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// Invisible blockers in the map editor: added under walls, wide scenery and containers when they are placed, taken along
    /// when they are moved, removed when they are deleted; and the Wall blocker tool with "Block all scenery here".
    /// </summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private static readonly Color BlockerMark = new Color(1f, 0.55f, 0.15f, 0.9f);
        private const string TileControl = "objecttile";
        private const int TypedTile = 0, TypedFlags = 1, TypedArt = 2;
        private bool blockerRemove;
        // The Tile, Flags or Art FID field while somebody types in it: the object changes when the number is complete.
        private string tileText = "";
        private int tileTextKind;
        private MapObject tileTextFor;
        private List<int> ghostHexes = new List<int>(), blockerHexes = new List<int>();
        private (FalloutMap, int, int, int, int, int) ghostFor, blockersFor;

        /// <summary>Adds the blockers a new object needs. Returns how many, or -1 when the game has no blocker prototype.</summary>
        private int AddBlockersFor(MapObject o)
        {
            if (o == null || o.ObjectType == ObjectType.Wall) return AddWallBlockers(o);
            if (!autoWallBlockers || protos == null) return 0;
            List<int> hexes = SceneryBlockers.Plan(map, o, protos, canvas.Art);
            if (hexes.Count == 0) return 0;
            ProtoInfo blocker = SceneryBlockers.SeeThroughProto(protos);
            return blocker == null ? -1 : SceneryBlockers.Put(map, o, hexes, blocker).Count;
        }

        /// <summary>A ruin is a box cut out of a map with its blockers. Scenery at the edge of the box gets the ones that were cut off.</summary>
        private void BlockRuinEdge(RuinFragments.Fragment f, int tile, HashSet<MapObject> before)
        {
            if (!autoWallBlockers) return;
            int dx = BuildingGeometry.Hx(tile) - (f.Hx1 - f.Hx0) / 2 - f.Hx0, dy = BuildingGeometry.Hy(tile) - (f.Hy1 - f.Hy0) / 2 - f.Hy0;
            dx -= dx & 1; dy -= dy & 1;
            bool Outside(int t) { int x = BuildingGeometry.Hx(t) - dx, y = BuildingGeometry.Hy(t) - dy; return x < f.Hx0 || x > f.Hx1 || y < f.Hy0 || y > f.Hy1; }
            foreach (MapObject o in map.Objects[activeElevation].Where(o => !before.Contains(o) && o.ObjectType != ObjectType.Wall).ToList()) SceneryBlockers.AddFor(map, o, protos, canvas.Art, Outside);
        }

        private static string AddedBlockers(int count)
        {
            return count > 0 ? " Added " + count + " blocking hex(es)." : count < 0 ? " No blocking hex prototype in this game." : "";
        }

        /// <summary>Takes away the blockers only this object needs, before it is deleted. Returns a sentence for the status line.</summary>
        private string RemoveBlockersOf(MapObject o)
        {
            if (!autoWallBlockers || protos == null) return "";
            int removed = SceneryBlockers.RemoveOf(map, o, protos, canvas.Art, out int left);
            return (removed > 0 ? " Removed its " + Blockers(removed) + "." : "") + LeftNote(left);
        }

        private static string LeftNote(int left) { return left > 0 ? " Left " + Blockers(left) + " under it that may close a gap: Wall blocker, Remove takes them away." : ""; }
        private static string Blockers(int n) { return n + (n == 1 ? " blocker" : " blockers"); }

        private MapObject ObjectAt(int tile) { return SceneryBlockers.ObjectAt(map, activeElevation, tile, protos, canvas.Art); }

        /// <summary>Changes where an object stands, how it is turned or what it looks like, and its blockers with it, as one Undo step.</summary>
        private void ChangeWithBlockers(MapObject o, Action change)
        {
            StartMapStep();
            int left = 0, now = 0;
            if (autoWallBlockers && protos != null)
            {
                List<MapObject> mine = SceneryBlockers.Of(map, o, protos, canvas.Art, out left);
                foreach (MapObject b in mine) map.RemoveObject(b);
                change();
                now = SceneryBlockers.PutAgain(map, o, protos, canvas.Art, mine);
            }
            else change();
            blockersFor = default;
            EndMapStep();
            statusMessage = ObjectName(o) + " is at hex " + o.Tile + ", rotation " + o.Rotation + (now > 0 ? ", with " + Blockers(now) : "") + "." + LeftNote(left);
        }

        /// <summary>
        /// The Tile, Flags or Art FID field of the selected object. The object changes on Enter or when the field is left, not at
        /// every key: a half-typed number would drop its blockers somewhere else.
        /// </summary>
        private void DrawTypedField(int kind, string label, string tip, string value)
        {
            Event e = Event.current;
            bool typing = tileTextFor != null && tileTextKind == kind;
            string control = TileControl + kind;
            if (typing && (tileTextFor != selectedObject || (e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)))) { CommitTileText(); typing = false; GUIUtility.ExitGUI(); }
            string shown = typing ? tileText : value;
            GUILayout.BeginHorizontal();
            GUILayout.Label(Tip(label, tip), GUILayout.Width(fieldLabelWidth));
            GUI.SetNextControlName(control);
            string typed = GUILayout.TextField(shown, GUILayout.MinWidth(50), GUILayout.ExpandWidth(true));
            GUILayout.EndHorizontal();
            if (typed != shown)
            {
                if (tileTextFor != null && !typing) CommitTileText();
                tileText = typed; tileTextFor = selectedObject; tileTextKind = kind;
            }
            if (typing && e.type == EventType.Repaint && GUI.GetNameOfFocusedControl() != control) CommitTileText();
        }

        /// <summary>Gives the object the typed hex, flags or picture. Every mouse click calls this first, so Save and Undo see the change.</summary>
        private void CommitTileText()
        {
            MapObject o = tileTextFor;
            int kind = tileTextKind;
            tileTextFor = null;
            tileTextKind = TypedTile;
            if (o == null || map == null || !map.Objects[o.Elevation].Contains(o)) return;
            if (kind != TypedTile)
            {
                if (!TryParseHex(tileText, out uint hex)) return;
                int now = unchecked((int)hex), was = kind == TypedFlags ? o.Flags : o.Fid;
                if (now == was) return;
                void Set(int v) { if (kind == TypedFlags) o.Flags = v; else o.Fid = v; }
                // The blockers are only laid again when the object needs other ones.
                List<int> before = SceneryBlockers.Hexes(o, protos, canvas.Art, out _);
                Set(now);
                bool same = before.OrderBy(h => h).SequenceEqual(SceneryBlockers.Hexes(o, protos, canvas.Art, out _).OrderBy(h => h));
                Set(was);
                if (!same) { ChangeWithBlockers(o, () => Set(now)); return; }
                StartMapStep(); Set(now); EndMapStep();
                return;
            }
            if (!int.TryParse(tileText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int tile)) return;
            tile = Mathf.Clamp(tile, 0, MapConstants.HexCount - 1);
            if (tile != o.Tile) ChangeWithBlockers(o, () => o.Tile = tile);
        }

        /// <summary>Orange marks under the see-through scenery or container that follows the mouse. False for all other objects.</summary>
        private bool DrawSceneryGhost(Rect canvasRect)
        {
            int type = PidUtil.TypeOf(selectedProto.Pid);
            if (type != (int)ObjectType.Scenery && type != (int)ObjectType.Item) return false;
            if (!autoWallBlockers || !map.HasElevation(activeElevation)) return true;
            var key = (map, map.Objects[activeElevation].Count, activeElevation, hoverTile, selectedProto.Pid, placeRotation);
            if (!key.Equals(ghostFor))
            {
                ghostFor = key;
                var o = new MapObject { Pid = selectedProto.Pid, Fid = selectedProto.Fid, Tile = hoverTile, Elevation = activeElevation, Rotation = placeRotation, Flags = ObjectLayouts.FlagsFromProto(selectedProto.Flags, false) };
                ghostHexes = SceneryBlockers.Plan(map, o, protos, canvas.Art);
            }
            canvas.DrawHexMarks(canvasRect, ghostHexes, BlockerMark);
            return true;
        }

        /// <summary>The Wall blocker tool always shows the blockers it works on.</summary>
        private void DrawBlockerMarks(Rect canvasRect)
        {
            if (Event.current.type != EventType.Repaint || tool != ToolMode.Blocker || canvas.ShowWallBlockers || protos == null || !map.HasElevation(activeElevation)) return;
            var key = (map, map.Objects[activeElevation].Count, activeElevation, 0, 0, 0);
            if (!key.Equals(blockersFor))
            {
                blockersFor = key;
                blockerHexes = map.Objects[activeElevation].Where(o => BuildingTemplate.IsBlocker(protos, o.Pid)).Select(o => o.Tile).Distinct().ToList();
            }
            canvas.DrawWallHexes(canvasRect, map, activeElevation);
            canvas.DrawHexMarks(canvasRect, blockerHexes, BlockerMark);
        }

        private int strokeChanged, strokeSame;

        /// <summary>A drag: every hex on the way from the last one, also when the mouse moves fast and skips some.</summary>
        private void BlockerStroke(int from, int to)
        {
            if (from < 0) { strokeChanged = strokeSame = 0; from = to; }
            if (from == to && strokeChanged + strokeSame > 0) return;
            foreach (int tile in HexLattice.Line(from, to)) if (from == to || tile != from) BlockerHex(tile);
            bool one = strokeChanged + strokeSame == 1;
            if (strokeChanged == 0 && strokeSame == 0) return;
            if (blockerRemove) statusMessage = strokeChanged == 0 ? "No blocker here. Walls block their own hex: delete the wall to open it." : "Removed " + Blockers(strokeChanged) + ".";
            else statusMessage = strokeChanged == 0 ? (one ? "Hex " + to + " is" : "These hexes are") + " blocked already." : "Added " + Blockers(strokeChanged) + "." + (strokeSame > 0 ? " " + strokeSame + " hex(es) were blocked already." : "");
        }

        private void BlockerHex(int tile)
        {
            List<MapObject> here = map.Objects[activeElevation].Where(o => o.Tile == tile && BuildingTemplate.IsBlocker(protos, o.Pid)).ToList();
            if (blockerRemove)
            {
                if (here.Count == 0) { strokeSame++; return; }
                foreach (MapObject b in here) { map.RemoveObject(b); if (selectedObject == b) selectedObject = null; }

            }
            else
            {
                ProtoInfo blocker = SceneryBlockers.SeeThroughProto(protos);
                if (blocker == null) { statusMessage = "No Blocking Hex prototype in the game data."; return; }
                if (here.Count > 0) { strokeSame++; return; }
                MapObject added = MapObjectFactory.CreateFromProto(map, blocker, tile, activeElevation, 0, false);
                map.Objects[activeElevation].Insert(0, added);
            }
            strokeChanged++;
            blockersFor = default;
            MarkDirty();
        }

        private void DrawBlockerSettings()
        {
            blockerRemove = Pick("blockermode", blockerRemove ? 1 : 0, new[] { "Add", "Remove" }, 0) == 1;
            Mini("Orange: blockers. Pale: hexes that walls block themselves. The game shows neither. Light, sight and shots pass a blocker.");
            if (GUILayout.Button(Tip("Block all scenery here"))) { AskBlockAll(); GUIUtility.ExitGUI(); }
        }

        /// <summary>Works out the blockers all scenery and containers of the open elevation still need, and asks before it adds them.</summary>
        private void AskBlockAll()
        {
            if (protos == null || canvas.Art == null) { statusMessage = "Load the game folder first."; return; }
            CommitPendingEdit();
            int elevation = activeElevation;
            FalloutMap asked = map;
            SceneryFill fill = SceneryFill.Plan(map, elevation, protos, canvas.Art);
            string open = fill.LeftOpen.Count == 0 ? "" : fill.LeftOpen.Count + (fill.LeftOpen.Count == 1 ? " object stays" : " objects stay") + " open, because blocking would cut off a part of the map.";
            if (fill.Count == 0) { ShowMessage("Nothing to add", "The scenery on elevation " + elevation + " has the blockers it needs." + (open.Length > 0 ? "\n\n" + open : "")); return; }
            int room = SceneryFill.FreeIds(map);
            if (fill.Count > room) { ShowMessage("Too many objects", "This needs " + Blockers(fill.Count) + ", but the map has room for only " + room + " more objects. Nothing was changed."); return; }
            ShowConfirm("Block all scenery here?", "Add " + Blockers(fill.Count) + " under " + fill.Hexes.Count + (fill.Hexes.Count == 1 ? " object" : " objects") + " on elevation " + elevation + "?" + (open.Length > 0 ? "\n\n" + open : "") + "\n\nUndo takes it back.", () =>
            {
                if (map != asked) return;
                StartMapStep();
                int added = fill.Apply(map, protos);
                EndMapStep();
                statusMessage = "Added " + Blockers(added) + " under " + fill.Hexes.Count + (fill.Hexes.Count == 1 ? " object. " : " objects. ") + open;
            });
        }
    }
}
