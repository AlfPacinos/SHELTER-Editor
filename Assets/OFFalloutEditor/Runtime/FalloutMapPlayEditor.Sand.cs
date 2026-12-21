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
            if (roof || !lineUpSand || !BrushIsSand) return false;
            EnsureTileBlend();
            if (tileBlend == null || !tileBlend.Sand.Ready || !tileBlend.Sand.IsSand(brushArtId)) return false;
            sandPlace = tileBlend.Sand.OffsetOf(map.Tiles[activeElevation], out _);
            return true;
        }

        private int BrushTileAt(int square, bool roof)
        {
            return sandPlace.HasValue && !roof ? tileBlend.Sand.TileAt(square, sandPlace.Value) : brushArtId;
        }

        private void DrawSandSwitch()
        {
            if (BrushIsSand) lineUpSand = GUILayout.Toggle(lineUpSand, Tip(" Line up desert sand"));
        }
    }
}
