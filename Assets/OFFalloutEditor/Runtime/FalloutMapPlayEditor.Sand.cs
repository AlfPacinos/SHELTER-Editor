using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Painting desert: each square gets the sand tile that belongs there, so the ground shows no seams.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private bool lineUpSand = true;
        /// <summary>Where the sand block lies on this map, while sand is being painted; null when the brush is any other tile.</summary>
        private (int x, int y)? sandPlace;

        private bool BrushIsSand { get { return protos != null && brushArtId >= 0 && brushArtId < protos.TileNames.Length && (protos.TileNames[brushArtId] ?? "").ToLowerInvariant().StartsWith("edg500"); } }

        /// <summary>Call when a stroke or fill starts. True when the brush lays lined-up sand.</summary>
        private bool LinesUpSand(bool roof)
        {
            sandPlace = null;
            if (!roof && ActivePattern != null && ActivePattern.OnDesert)
            {
                EnsureTileBlend();
                if (tileBlend != null) floorPattern.Move = GroundLibrary.PlaceOf(tileBlend.Sand, map.Tiles[activeElevation], out _, out _);
            }
            if (roof || ActivePattern != null || !lineUpSand || !BrushIsSand) return false;
            EnsureTileBlend();
            if (tileBlend == null || !tileBlend.Sand.Ready || !tileBlend.Sand.IsSand(brushArtId)) return false;
            sandPlace = GroundLibrary.PlaceOf(tileBlend.Sand, map.Tiles[activeElevation], out _, out _);
            return true;
        }

        /// <summary>What the brush lays, for the status line.</summary>
        private string BrushName { get { return sandPlace.HasValue ? "sand, lined up with the desert floor" : ActivePattern != null ? ActivePattern.Name : "tile " + brushArtId; } }

        /// <summary>True when both tiles belong to one ground that is made of several: sand, a ready-made floor or the pattern in use.</summary>
        private bool OneGround(int a, int b)
        {
            if (a <= MapConstants.NoTile || b <= MapConstants.NoTile || Names == null) return false;
            return (Names.OfTile(a).StartsWith("edg500") && Names.OfTile(b).StartsWith("edg500")) || (ActivePattern.Has(a) && ActivePattern.Has(b)) || GamePatterns.Any(p => p.Has(a) && p.Has(b));
        }

        private int BrushTileAt(int square, bool roof)
        {
            FloorPattern pattern = ActivePattern;
            if (pattern != null) return pattern.At(square);
            return sandPlace.HasValue && !roof ? tileBlend.Sand.TileAt(square, sandPlace.Value) : brushArtId;
        }

        private void DrawSandSwitch()
        {
            DrawPatternPick();
            if (BrushIsSand && ActivePattern == null) lineUpSand = GUILayout.Toggle(lineUpSand, Tip(" Line up desert sand"));
        }
    }
}
