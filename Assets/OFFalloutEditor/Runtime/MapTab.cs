using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>One map that is open in the tab bar: everything the editor keeps for a map of its own.</summary>
    public sealed class MapTab
    {
        public FalloutMap Map;
        public string Path;
        public bool Dirty, PendingCommit;
        public List<EdgeBlock> Edges = new List<EdgeBlock>();
        public MapHistory History = new MapHistory();
        public int Elevation;
        public MapObject Selected;
        public float Zoom;
        public Vector2 Pan;
        /// <summary>The map as it was last loaded or saved, to say what a save writes.</summary>
        public FalloutMap SavedMap;
        public List<EdgeBlock> SavedEdges;

        public string Name { get { return Map == null ? "NO MAP" : Map.Name; } }

        /// <summary>True for the empty map the editor starts with: a newly opened map takes its place.</summary>
        public bool IsPristine()
        {
            if (Map == null || Path != null || Dirty || PendingCommit || History.UndoCount > 0 || Map.Name != "NEWMAP.MAP") return false;
            if (Map.GlobalVars.Count > 0 || Map.LocalVars.Count > 0 || Map.AllTopLevelObjects().Count() > 0) return false;
            return Map.PresentElevations().All(e => Map.Tiles[e].All(GroundFill.IsEmpty));
        }
    }
}
