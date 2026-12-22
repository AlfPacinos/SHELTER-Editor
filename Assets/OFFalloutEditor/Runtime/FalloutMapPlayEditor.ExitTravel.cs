using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Exit grids, ladders and stairs in plain words, and following them.</summary>
    public sealed partial class FalloutMapPlayEditor
    {
        private MapIndexLookup mapIndexLookup;
        private MapNumbers mapNumbers;

        /// <summary>The numbers of the game's maps. In Fallout 1 the first call reads every map.</summary>
        private MapNumbers Numbers()
        {
            if (mapNumbers == null) mapNumbers = MapNumbers.Build(gameFs);
            return mapNumbers;
        }

        /// <summary>The number of the open map, or -1 when the game does not know it.</summary>
        private int OwnNumber()
        {
            if (!Numbers().FromList && map.MapIndex > 0) return map.MapIndex; // Fallout 1 goes by the number in the map itself
            int listed = Numbers().NumberOf(map.Name);
            return listed > 0 ? listed : -1;
        }

        private bool LinkStaysHere(MapLink link)
        {
            return link.StaysOn(OwnNumber()) || (link.Map > 0 && link.Map == map.MapIndex && Numbers().FileFor(link.Map) == null);
        }

        private string LinkWords(MapLink link)
        {
            if (link.Nowhere) return "Leads nowhere yet.";
            if (link.ToWorld) return "Leads to the world map.";
            if (link.ToTown) return "Leads to the town map.";
            string file = LinkStaysHere(link) ? "this map" : Numbers().FileFor(link.Map);
            if (file == null) return "Leads to map " + link.Map + (gameFs == null ? "" : ", which is not in the game's list of maps") + ", hex " + link.Hex + ", elevation " + link.Level + ".";
            return "Leads to " + file + (link.Hex < 0 ? ", at its start point." : ", hex " + link.Hex + ", elevation " + link.Level + ".");
        }

        /// <summary>Double click on an exit grid, a ladder or stairs: go to the place it leads to.</summary>
        private bool TryFollowLink(Rect canvasRect, Vector2 mouse)
        {
            if (map == null || !map.HasElevation(activeElevation)) return false;
            if (!canvas.ScreenToHex(canvasRect, mouse, out int tile, out _, out _)) return false;
            return FollowFrom(tile);
        }

        private bool FollowFrom(int tile)
        {
            if (moduleEdit != null) return false; // No other map opens over a cave module.
            MapObject at = map.Objects[activeElevation].Where(o => o.Tile == tile).OrderByDescending(o => PidUtil.IsExitGrid(o.Pid)).FirstOrDefault(o => MapLink.TryRead(o, protos, map.Version, out _));
            // Wide stairs also answer on the hexes they block.
            if (at == null) at = ObjectAt(tile);
            if (!MapLink.TryRead(at, protos, map.Version, out MapLink link)) return false;
            FollowLink(link, LinkNoun(link.Kind), at);
            return true;
        }

        private static string LinkNoun(MapLink.LinkKind kind)
        {
            return kind == MapLink.LinkKind.ExitGrid ? "exit grid" : kind == MapLink.LinkKind.Stairs ? "stairs" : "ladder";
        }

        private void FollowLink(MapLink link, string noun, MapObject from)
        {
            string these = noun == "stairs" ? "These stairs" : "This " + noun, lead = noun == "stairs" ? " lead" : " leads";
            if (link.Nowhere) { statusMessage = these + lead + " nowhere yet. Set the place in the Objects tab."; return; }
            if (link.ToWorld || link.ToTown) { statusMessage = these + lead + " to the " + (link.ToWorld ? "world" : "town") + " map, not to a map."; return; }
            if (LinkStaysHere(link)) { JumpTo(link.Hex, link.Level); statusMessage = these + lead + " to hex " + link.Hex + ", elevation " + link.Level + " on this map."; return; }
            if (gameFs == null) { statusMessage = "Load the game folder first to go to map " + link.Map + "."; return; }
            string file = Numbers().FileFor(link.Map);
            if (file == null)
            {
                if (mapIndexLookup == null) mapIndexLookup = MapIndexLookup.Build(gameFs);
                file = mapIndexLookup.FileFor(link.Map);
            }
            if (file == null) { statusMessage = "No map with number " + link.Map + " in the game data."; return; }
            string back = from == null ? "" : " It comes from " + map.Name + ", hex " + from.Tile + ", elevation " + from.Elevation + ".";
            ConfirmDiscardThen(() =>
            {
                FalloutMap before = map;
                OpenFromGame(file);
                if (map == before) return;
                JumpTo(link.Hex, link.Level);
                statusMessage = "Followed the " + noun + " to " + file + (link.Hex < 0 ? "." : ", hex " + link.Hex + ", elevation " + link.Level + ".") + back;
            });
        }

        /// <summary>Where a ladder or stairs lead: the game keeps hex, level and direction in one number.</summary>
        private int DrawPlace(int value)
        {
            int hex = value == -1 ? -1 : value & 0x03FFFFFF, level = value == -1 ? 0 : (value >> 29) & 7, turn = value == -1 ? 0 : (value >> 26) & 7;
            int h = IntField("Leads to hex", hex), l = IntField("Leads to level", level), t = IntField("Arrives facing", turn);
            // Odd values of an original map stay as they are until somebody changes them.
            if (h == hex && l == level && t == turn) return value;
            return h < 0 ? -1 : PidUtil.PackBuiltTile(Mathf.Min(h, MapConstants.HexCount - 1), Mathf.Clamp(l, 0, MapConstants.ElevationCount - 1), Mathf.Clamp(t, 0, 5));
        }

        private void JumpTo(int tile, int elevation)
        {
            if (map.HasElevation(elevation)) activeElevation = elevation;
            selectedObject = null;
            if (tile >= 0 && tile < MapConstants.HexCount) canvas.CenterOnHex(tile);
            canvasDirty = true;
        }
    }
}
