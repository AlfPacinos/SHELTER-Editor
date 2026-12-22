using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Puts the saved tilesets into the drawing tools, beside what was learned from the game.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const string OwnFamily = "own:";
        /// <summary>Why a saved tileset cannot be drawn with in this game folder, by name.</summary>
        private readonly Dictionary<string, List<string>> tilesetProblems = new Dictionary<string, List<string>>();
        private FloorPattern floorPattern;

        private IEnumerable<BuildingTemplate> GameStyles() { return (buildingStyles ?? new List<BuildingTemplate>()).Where(s => !s.IsTent && !s.Family.StartsWith(OwnFamily)); }

        private void ResetTilesets()
        {
            artNames = null;
            floorPattern = null;
            tilesetProblems.Clear();
            spriteLists.Clear();
            tilesetViewAt = 0f;
        }

        private List<string> ProblemsOf(Tileset t) { return tilesetProblems[t.Name] = new List<string>(); }

        private void ApplyTilesets(TilesetKind kind)
        {
            if (kind == TilesetKind.Building) ApplyBuildingTilesets();
            else if (kind == TilesetKind.Road) ApplyRoadTilesets();
            else if (kind == TilesetKind.Cave) ApplyCaveTilesets();
            else if (floorPattern != null && !floorPattern.Game) PickPattern(Tilesets.Items.FirstOrDefault(t => t.Kind == TilesetKind.Floor && t.Name == floorPattern.Name));
        }

        private void ApplyBuildingTilesets()
        {
            if (buildingStyles == null || Names == null) return;
            string picked = selectedStyle == null ? "" : selectedStyle.Family;
            foreach (BuildingTemplate old in buildingStyles.Where(s => s.Family.StartsWith(OwnFamily)).ToList())
            {
                buildingStyles.Remove(old);
                if (housePreviews.TryGetValue(old, out Texture2D tex) && tex != null) DestroyImmediate(tex);
                housePreviews.Remove(old);
            }
            int at = 0;
            foreach (Tileset t in Tilesets.Items.Where(t => t.Kind == TilesetKind.Building))
            {
                BuildingTemplate style = t.ToStyle(Names, ProblemsOf(t));
                if (style != null) buildingStyles.Insert(at++, style);
            }
            if (picked.StartsWith(OwnFamily)) selectedStyle = buildingStyles.FirstOrDefault(s => s.Family == picked);
            mergePlanFor = (-1, -1, null, 0);
        }

        private void ApplyRoadTilesets()
        {
            if (tileBlend == null || Names == null) return;
            tileBlend.Streets.ClearOwn();
            foreach (Tileset t in Tilesets.Items.Where(t => t.Kind == TilesetKind.Road))
            {
                StreetStyles.Profile[] road = t.ToRoad(Names, ProblemsOf(t));
                if (road != null) tileBlend.Streets.AddOwn(road);
            }
        }

        private void ApplyCaveTilesets()
        {
            if (caveBrushData == null || Names == null) return;
            CaveBrush.Style now = SelectedCaveStyle();
            string picked = now == null || (caveStyleIndex == 0 && !now.Mine) ? "" : now.Label;
            foreach (string family in caveBrushData.Styles.Where(s => s.Mine).Select(s => s.Family).ToList()) caveBrushData.RemoveOwn(family);
            foreach (Tileset t in Tilesets.Items.Where(t => t.Kind == TilesetKind.Cave)) t.AddCave(caveBrushData, protos, canvas.Art, Names, ProblemsOf(t));
            ModulesChanged();
            caveStyleIndex = Mathf.Max(0, caveBrushData.Styles.FindIndex(s => picked.Length > 0 ? s.Label == picked : !s.Mine));
        }

        /// <summary>The pattern the floor tools lay. Picking any other tile ends it.</summary>
        private FloorPattern ActivePattern { get { return floorPattern != null && brushArtId == floorPattern.First ? floorPattern : null; } }

        private void PickPattern(Tileset t)
        {
            floorPattern = t == null || Names == null ? null : t.ToPattern(Names, ProblemsOf(t));
            if (floorPattern != null) brushArtId = floorPattern.First;
        }

        /// <summary>The list of floor patterns in the paint and fill tools.</summary>
        private void DrawPatternPick()
        {
            if (Names == null) return;
            List<Tileset> own = Tilesets.Items.Where(t => t.Kind == TilesetKind.Floor).ToList();
            int now = ActivePattern == null ? 0 : 1 + (floorPattern.Game ? own.Count + GamePatterns.FindIndex(p => p.Name == floorPattern.Name) : own.FindIndex(t => t.Name == floorPattern.Name));
            Mini("Pattern (* yours)");
            int at = Pick("floorpattern", now, new[] { "One tile" }.Concat(own.Select(t => "* " + t.Name)).Concat(GamePatterns.Select(p => p.Name)).ToArray(), 0);
            if (at == now) return;
            if (at > own.Count) { floorPattern = GamePatterns[at - own.Count - 1]; brushArtId = floorPattern.First; GUIUtility.ExitGUI(); }
            PickPattern(at == 0 ? null : own[at - 1]);
            if (at > 0 && floorPattern == null) ShowMessage("This pattern cannot be used", string.Join("\n", tilesetProblems[own[at - 1].Name]));
            GUIUtility.ExitGUI();
        }

        /// <summary>Saves the tileset and picks it in the tool it is for.</summary>
        private void DrawWithTileset()
        {
            if (moduleEdit != null) { ShowMessage("A cave module is open", "Go back to the modules first."); return; }
            if (tilesetDirty || !Tilesets.Items.Contains(tilesetSaved)) { if (!SaveTileset()) return; }
            if (tileset.Kind == TilesetKind.Building && buildingStyles == null) { stylesRequested = true; EnsureBuildingStyles(); }
            if (tileset.Kind == TilesetKind.Road) EnsureTileBlend();
            if (tileset.Kind == TilesetKind.Cave) EnsureCaveBrush();
            if (tileset.Kind == TilesetKind.Floor) PickPattern(tilesetSaved);
            if (tilesetProblems.TryGetValue(tileset.Name, out List<string> why) && why.Count > 0) { ShowMessage("This tileset is not ready", string.Join("\n", why)); return; }
            tilesetsOpen = false;
            cavePlannerOpen = false;
            tab = SideTab.Build;
            switch (tileset.Kind)
            {
                case TilesetKind.Building:
                    BuildingTemplate style = StripStylesAll.FirstOrDefault(s => s.Family == OwnFamily + tileset.Name);
                    if (style != null) { PickBuildingStyle(style); tool = ToolMode.Building; }
                    break;
                case TilesetKind.Floor:
                    tool = tileset.OnRoof ? ToolMode.Roof : ToolMode.Floor;
                    statusMessage = "Pattern " + tileset.Name + ": click or drag on the map, or use Fill.";
                    break;
                case TilesetKind.Road:
                    streetKind = "own|" + tileset.Name;
                    tool = ToolMode.Street;
                    statusMessage = "Road " + tileset.Name + ": drag on the map to draw it.";
                    break;
                case TilesetKind.Cave:
                    caveStyleIndex = Mathf.Max(0, caveBrushData.Styles.FindIndex(s => s.Family == OwnFamily + tileset.Name));
                    OpenCavePlanner();
                    break;
            }
        }
    }
}
