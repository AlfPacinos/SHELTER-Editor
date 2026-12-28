using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// What is drawn in front when several objects stand on one hex. The game draws them in the order of the map file, things that lie flat first.
    /// Between two hexes the game decides, so there is nothing to choose.
    /// </summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const uint LiesFlat = 0x08;

        /// <summary>The objects on the hex of this one that are drawn together with it, from the back to the front.</summary>
        private List<MapObject> SameHex(MapObject o)
        {
            return map.Objects[o.Elevation].Where(p => p.Tile == o.Tile && ((uint)p.Flags & LiesFlat) == ((uint)o.Flags & LiesFlat) && (p == o
                || !BuildingTemplate.IsBlocker(protos, p.Pid))).ToList();
        }

        private void AddOrderLines(MapObject o)
        {
            List<MapObject> here = SameHex(o);
            if (here.Count < 2) return;
            if (here[here.Count - 1] != o) objectMenu.Add(("Draw in front", () => SetDrawOrder(o, true)));
            if (here[0] != o) objectMenu.Add(("Draw behind", () => SetDrawOrder(o, false)));
        }

        private void SetDrawOrder(MapObject o, bool front)
        {
            List<MapObject> all = map.Objects[o.Elevation], here = SameHex(o);
            if (here.Count < 2) return;
            MapObject beside = front ? here[here.Count - 1] : here[0];
            if (beside == o) return;
            all.Remove(o);
            all.Insert(all.IndexOf(beside) + (front ? 1 : 0), o);
            MarkDirtyAs(front ? "Draw in front" : "Draw behind");
            canvasDirty = true;
            statusMessage = ObjectName(o) + " is drawn " + (front ? "in front of" : "behind") + " the other things on its hex now.";
        }
    }
}
