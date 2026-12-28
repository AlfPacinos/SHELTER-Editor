using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// Map tools: fill, erase, road brush, fill selection (squares), and wall blockers and exit grids (hexes).
    /// Each drag is one Undo step.
    /// </summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private int brushSize = 1;
        private bool toolOnRoof;
        private TileBlend tileBlend;
        private bool tileBlendRequested;
        private List<string> roadKinds = new List<string>();
        private string roadKind = "";
        private readonly System.Random toolRandom = new System.Random();
        private bool mapToolDragging;
        private int toolStartSquare = -1, toolEndSquare = -1, toolStartHex = -1, toolEndHex = -1;
        private int exitMap = -2, exitTile = -1, exitElevation, exitRotation;

        private bool IsSquareTool { get { return tool == ToolMode.Fill || tool == ToolMode.Erase || tool == ToolMode.Road || tool == ToolMode.FillRect || tool == ToolMode.Street || tool == ToolMode.Cave; } }
        private bool IsHexTool { get { return tool == ToolMode.Blocker || tool == ToolMode.ExitGrid || tool == ToolMode.Spray; } }

        private void EnsureTileBlend()
        {
            if (tileBlend != null || gameFs == null || protos == null) return;
            if (!LearnCache.TryLoad("tileblend", gameFs, out tileBlend))
            {
                tileBlend = TileBlend.Learn(gameFs, protos);
                LearnCache.Save("tileblend", gameFs, tileBlend);
            }
            ApplyRoadTilesets();
            roadKinds = tileBlend.BrushKinds();
            if (!roadKinds.Contains(roadKind)) roadKind = roadKinds.FirstOrDefault() ?? "";
        }

        /// <summary>Starts a map tool on mouse down. Returns false when the current tool is not a map tool.</summary>
        private bool HandleMapToolDown(Rect canvasRect, Vector2 mouse)
        {
            if (!IsSquareTool && !IsHexTool) return false;
            if (!map.HasElevation(activeElevation)) { map.EnsureElevation(activeElevation); MapEdgeFile.EnsureBlocks(edges, map); }
            if (IsSquareTool)
            {
                if (!canvas.ScreenToSquare(canvasRect, mouse, out int sx, out int sy)) return true;
                toolStartSquare = toolEndSquare = sy * 100 + sx;
                if (tool == ToolMode.Fill) { FloodFill(sx, sy); return true; }
                if (tool == ToolMode.Road || tool == ToolMode.Street) EnsureTileBlend();
                if (tool == ToolMode.Cave) { EnsureCaveBrush(); caveStroke.Clear(); }
                if (tool != ToolMode.FillRect && tool != ToolMode.Street) SquareStroke(toolStartSquare, toolStartSquare);
            }
            else
            {
                if (!canvas.ScreenToHex(canvasRect, mouse, out int tile, out _, out _)) return true;
                toolStartHex = toolEndHex = tile;
                if (tool == ToolMode.Blocker) BlockerStroke(-1, tile);
                if (tool == ToolMode.Spray) SprayStroke(-1, tile);
            }
            mapToolDragging = true;
            return true;
        }

        private void MapToolDrag(Rect canvasRect, Vector2 mouse)
        {
            if (IsSquareTool && canvas.ScreenToSquare(canvasRect, mouse, out int sx, out int sy))
            {
                int s = sy * 100 + sx;
                if (s == toolEndSquare) return;
                if (tool != ToolMode.FillRect && tool != ToolMode.Street) SquareStroke(toolEndSquare, s);
                toolEndSquare = s;
            }
            else if (IsHexTool && canvas.ScreenToHex(canvasRect, mouse, out int tile, out _, out _))
            {
                if (tool == ToolMode.Blocker) BlockerStroke(toolEndHex, tile);
                if (tool == ToolMode.Spray) SprayStroke(toolEndHex, tile);
                toolEndHex = tile;
            }
        }

        private void MapToolUp()
        {
            mapToolDragging = false;
            if (tool == ToolMode.FillRect) FillRect(toolStartSquare, toolEndSquare);
            if (tool == ToolMode.ExitGrid) PlaceExitGrids(LineHexes(toolStartHex, toolEndHex));
            if (tool == ToolMode.Street) DrawStreet(toolStartSquare, toolEndSquare);
            if (tool == ToolMode.Cave) DrawCaveStroke();
        }

        /// <summary>Squares under a brush stroke from one square to another, brush size wide.</summary>
        private List<int> StrokeSquares(int from, int to)
        {
            var list = new HashSet<int>();
            int x0 = from % 100, y0 = from / 100, x1 = to % 100, y1 = to / 100;
            int steps = Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0));
            // A cave passage narrower than 5 squares has no room for its cliffs.
            int r = tool == ToolMode.Cave ? Math.Max(2, brushSize - 1) : brushSize - 1;
            for (int i = 0; i <= steps; i++)
            {
                int x = steps == 0 ? x0 : Mathf.RoundToInt(Mathf.Lerp(x0, x1, i / (float)steps)), y = steps == 0 ? y0 : Mathf.RoundToInt(Mathf.Lerp(y0, y1, i / (float)steps));
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                        if (x + dx >= 0 && y + dy >= 0 && x + dx < 100 && y + dy < 100) list.Add((y + dy) * 100 + x + dx);
            }
            return list.ToList();
        }

        private void SquareStroke(int from, int to)
        {
            List<int> squares = StrokeSquares(from, to);
            if (tool == ToolMode.Cave) { caveStroke.UnionWith(squares); return; }
            if (tool == ToolMode.Erase)
            {
                foreach (int s in squares) map.SetTileArtId(activeElevation, s, toolOnRoof, 1, 0, false);
                statusMessage = "Erased " + (toolOnRoof ? "roof" : "floor") + " on " + squares.Count + " square(s).";
            }
            else if (tool == ToolMode.Road)
            {
                if (tileBlend == null || roadKind.Length == 0) { statusMessage = tileBlend == null ? "Load the game folder to use the road brush." : "This game folder has no road tiles."; return; }
                int changed = tileBlend.Paint(map, activeElevation, squares, roadKind, toolRandom);
                statusMessage = "Painted " + roadKind.ToLowerInvariant() + " with its edges (" + changed + " square(s)).";
            }
            MarkDirtyAs("Fill");
        }

        /// <summary>Fills the area of same tiles around the square with the brush tile (floor or roof), like a paint bucket.</summary>
        private void FloodFill(int sx, int sy)
        {
            bool roof = toolOnRoof;
            uint[] tiles = map.Tiles[activeElevation];
            Func<int, int> idAt = s => (int)(roof ? (tiles[s] >> 16) & 0x0FFF : tiles[s] & 0x0FFF);
            int start = sy * 100 + sx, old = idAt(start);
            bool lined = LinesUpSand(roof);
            if (old == brushArtId && !lined && ActivePattern == null) { statusMessage = "That area already has tile " + brushArtId + "."; return; }
            // Sand is many tiles that make one ground: filling it covers all of them. A pattern covers any such ground.
            bool Same(int id) { return id == old || (lined && tileBlend.Sand.IsSand(old) && tileBlend.Sand.IsSand(id)) || (ActivePattern != null && OneGround(old, id)); }
            var queue = new Queue<int>();
            var seen = new HashSet<int> { start };
            queue.Enqueue(start);
            int filled = 0;
            while (queue.Count > 0)
            {
                int s = queue.Dequeue();
                map.SetTileArtId(activeElevation, s, roof, BrushTileAt(s, roof), brushFlags, keepTileFlags);
                filled++;
                int x = s % 100, y = s / 100;
                foreach (int n in new[] { x > 0 ? s - 1 : -1, x < 99 ? s + 1 : -1, y > 0 ? s - 100 : -1, y < 99 ? s + 100 : -1 })
                    if (n >= 0 && !seen.Contains(n) && Same(idAt(n))) { seen.Add(n); queue.Enqueue(n); }
            }
            MarkDirtyAs("Fill");
            statusMessage = "Filled " + filled + " " + (roof ? "roof" : "floor") + " square(s) with " + BrushName + ".";
        }

        private void FillRect(int a, int b)
        {
            if (a < 0 || b < 0) return;
            LinesUpSand(toolOnRoof);
            int x0 = Math.Min(a % 100, b % 100), x1 = Math.Max(a % 100, b % 100), y0 = Math.Min(a / 100, b / 100), y1 = Math.Max(a / 100, b / 100);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++) map.SetTileArtId(activeElevation, y * 100 + x, toolOnRoof, BrushTileAt(y * 100 + x, toolOnRoof), brushFlags, keepTileFlags);
            MarkDirtyAs("Fill");
            statusMessage = "Filled " + (x1 - x0 + 1) * (y1 - y0 + 1) + " " + (toolOnRoof ? "roof" : "floor") + " square(s) with " + BrushName + ".";
        }

        /// <summary>A straight line of hexes along a row or a column, one hex wide.</summary>
        private static List<int> LineHexes(int a, int b)
        {
            var list = new List<int>();
            if (a < 0 || b < 0) return list;
            int ax = BuildingGeometry.Hx(a), ay = BuildingGeometry.Hy(a), bx = BuildingGeometry.Hx(b), by = BuildingGeometry.Hy(b);
            bool row = Math.Abs(bx - ax) >= Math.Abs(by - ay);
            for (int v = row ? Math.Min(ax, bx) : Math.Min(ay, by); v <= (row ? Math.Max(ax, bx) : Math.Max(ay, by)); v++)
                list.Add(row ? BuildingGeometry.Tile(v, ay) : BuildingGeometry.Tile(ax, v));
            return list;
        }

        /// <summary>Places exit grids on the hexes, all leading to the destination set in the Build tab.</summary>
        private void PlaceExitGrids(List<int> hexes)
        {
            if (protos == null || !protos.TryGet(MapConstants.ExitGridFirstPid, out ProtoInfo grid)) { statusMessage = "No exit grid prototype in the game data."; return; }
            int placed = 0;
            foreach (int tile in hexes)
            {
                if (map.Objects[activeElevation].Any(o => o.Tile == tile && PidUtil.IsExitGrid(o.Pid))) continue;
                MapObject o = MapObjectFactory.CreateFromProto(map, grid, tile, activeElevation, 0, false);
                if (o.Data.Length >= 5) { o.Data[1] = exitMap; o.Data[2] = exitTile; o.Data[3] = exitElevation; o.Data[4] = exitRotation; }
                map.Objects[activeElevation].Add(o);
                placed++;
            }
            MarkDirtyAs("Exit grid");
            statusMessage = "Placed " + placed + " exit grid(s) leading to " + (exitMap == -2 ? "the world map" : "map " + exitMap + ", hex " + exitTile + ", elevation " + exitElevation) + ".";
        }

        /// <summary>The Build tab section with the map tools and their settings.</summary>
        private void DrawMapToolsSection()
        {
            if (!IsSquareTool && !IsHexTool && tool != ToolMode.Ruin) return;
            GUILayout.Space(6);
            if (tool == ToolMode.Fill || tool == ToolMode.FillRect || tool == ToolMode.Erase)
                toolOnRoof = Pick("toolroof", toolOnRoof ? 1 : 0, new[] { "Floor", "Roof" }, 0) == 1;
            if (tool == ToolMode.Fill || tool == ToolMode.FillRect) DrawSandSwitch();
            if (tool == ToolMode.Erase || tool == ToolMode.Road || tool == ToolMode.Cave) brushSize = IntSlider("Brush size (squares)", brushSize, 1, 5);
            if (tool == ToolMode.Road)
            {
                if (tileBlend == null) { if (GUILayout.Button(Tip("Learn road edges from the game maps (a few seconds)"))) EnsureTileBlend(); }
                else
                {
                    int at = Pick("roadfamily", Math.Max(0, roadKinds.IndexOf(roadKind)), roadKinds.ToArray(), 0);
                    if (roadKinds.Count > 0) roadKind = roadKinds[at];
                    Mini("Every square gets the tile whose corners fit, and desert or rough ground beside your stroke gets the broken edges of the game. Other floors, such as grass, get no edge. Paint Rough ground over a road to take it away.");
                }
            }
            DrawTerrainSettings();
            if (tool == ToolMode.Blocker) DrawBlockerSettings();
            if (tool == ToolMode.Spray) DrawSpraySettings();
            if (tool == ToolMode.ExitGrid)
            {
                Mini("Drag along a row or column of hexes. Each exit grid leads to:");
                exitMap = IntField("Map (-2 = world map)", exitMap);
                exitTile = IntField("Hex", exitTile);
                exitElevation = IntField("Elevation", exitElevation);
                exitRotation = IntField("Rotation (0-5)", exitRotation);
                DrawExitToolLink();
            }
        }

        private string ToolHelp()
        {
            switch (tool)
            {
                case ToolMode.Fill: return "Click a square: the area of the same tile around it gets the brush tile.";
                case ToolMode.FillRect: return "Drag a rectangle of squares: it gets the brush tile.";
                case ToolMode.Erase: return "Drag over squares to clear their floor or roof.";
                case ToolMode.Road: return "Drag to paint, in any direction. The edges blend into the ground around it.";
                case ToolMode.Blocker: return blockerRemove ? "Click or drag over orange hexes to remove their blockers." : "Click or drag over hexes to add invisible blockers.";
                case ToolMode.ExitGrid: return "Drag a line of hexes to place exit grids.";
                case ToolMode.Spray: return "Hold the mouse and drag to scatter plants, stones or trash by chance.";
                case ToolMode.Street: return "Drag along a row or column of squares to draw a street with curbs. It joins the streets it meets.";
                case ToolMode.Ruin: return "Click the map to place the picked ruin from the city maps.";
                case ToolMode.Cave: return "Paint the walkable cave floor; rock, cliffs and boulders form around it as in the game.";
            }
            return "Pick the brush tile in the Tile palette or in the sprite strip (Floors, Roofs).";
        }
    }
}
