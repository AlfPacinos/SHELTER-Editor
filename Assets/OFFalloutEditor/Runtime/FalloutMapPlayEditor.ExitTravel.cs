using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    public sealed partial class FalloutMapPlayEditor
    {
        private MapIndexLookup mapIndexLookup;

        /// <summary>Double click on an exit grid: open the map it leads to, at its hex.</summary>
        private bool TryFollowExitGrid(Rect canvasRect, Vector2 mouse)
        {
            if (map == null || !map.HasElevation(activeElevation)) return false;
            if (!canvas.ScreenToHex(canvasRect, mouse, out int tile, out _, out _)) return false;
            MapObject grid = map.Objects[activeElevation].FirstOrDefault(o => o.Tile == tile && PidUtil.IsExitGrid(o.Pid) && o.Data.Length >= 5);
            if (grid == null) return false;
            int toMap = grid.Data[1], toTile = grid.Data[2], toElevation = grid.Data[3];
            if (toMap < 0) { statusMessage = "This exit grid leads to the world map, not to a map."; return true; }
            if (toMap == map.MapIndex) { JumpTo(toTile, toElevation); statusMessage = "This exit grid leads to hex " + toTile + " on this map."; return true; }
            if (gameFs == null) { statusMessage = "Load the game folder first to follow exit grids to map " + toMap + "."; return true; }
            if (mapIndexLookup == null) mapIndexLookup = MapIndexLookup.Build(gameFs);
            string file = mapIndexLookup.FileFor(toMap);
            if (file == null) { statusMessage = "No map with number " + toMap + " in the game data."; return true; }
            ConfirmDiscardThen(() =>
            {
                OpenFromGame(file);
                if (map != null && map.MapIndex == toMap)
                {
                    JumpTo(toTile, toElevation);
                    statusMessage = "Followed the exit grid to " + file + ", hex " + toTile + ", elevation " + toElevation + ".";
                }
            });
            return true;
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
