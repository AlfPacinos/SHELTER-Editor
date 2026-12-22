using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    public static partial class SolidShapes
    {
        private const int MostGuessed = 40;
        /// <summary>How far behind and in front of the picture's bottom edge a hex still counts as covered, in pixels.</summary>
        private const int GuessBehind = 18, GuessInFront = 6;
        private const float MostDepth = 60f;
        private static readonly int[] Samples = { -10, -6, -2, 2, 6, 10 };

        /// <summary>
        /// The hexes under the base of a picture, without the object's own hex. In this view the base of a solid thing never rises
        /// faster than the hex rows do (12 up for 16 across). What rises faster hangs in the air, like the crown of a tree.
        /// </summary>
        public static List<Vector2Int> Guess(FrmFrame f)
        {
            var found = new List<Vector2Int>();
            if (f == null || f.Pixels == null || f.Width <= 0 || f.Height <= 0) return found;
            var bottom = new int[f.Width];
            int low = 0;
            for (int x = 0; x < f.Width; x++)
            {
                bottom[x] = -1;
                for (int y = f.Height - 1; y >= 0 && bottom[x] < 0; y--) if (f.Pixels[y * f.Width + x] != 0) bottom[x] = y;
                if (bottom[x] > bottom[low]) low = x;
            }
            float left = f.ArtOffsetX + f.OffsetX - f.Width * 0.5f, top = f.ArtOffsetY + f.OffsetY - f.Height + 1f;
            // The object stands on its own hex, so its body reaches at least that far back from the front edge.
            int own = Mathf.Clamp(Mathf.FloorToInt(-left), 0, f.Width - 1);
            float behind = Mathf.Clamp(bottom[own] < 0 ? 0f : top + bottom[own], GuessBehind, MostDepth);
            bool Covered(Vector2Int hex)
            {
                int hits = 0;
                foreach (int k in Samples)
                {
                    int x = Mathf.FloorToInt(hex.x + k - left);
                    if (x < 0 || x >= f.Width || bottom[x] < bottom[low] - 0.8f * Mathf.Abs(x - low) - 8f) continue;
                    float edge = top + bottom[x];
                    if (hex.y >= edge - behind && hex.y <= edge + GuessInFront) hits++;
                }
                return hits >= 3;
            }
            // Only hexes joined to the object's own hex: a far piece of the picture is a shadow or a wire.
            var seen = new HashSet<Vector2Int> { Vector2Int.zero };
            var queue = new Queue<Vector2Int>(seen);
            while (queue.Count > 0 && found.Count < MostGuessed)
            {
                Vector2Int from = queue.Dequeue();
                foreach (Vector2Int step in HexLattice.Offsets.Take(6))
                {
                    if (!seen.Add(from + step) || found.Count >= MostGuessed || !Covered(from + step)) continue;
                    found.Add(from + step);
                    queue.Enqueue(from + step);
                }
            }
            return found;
        }
    }
}
