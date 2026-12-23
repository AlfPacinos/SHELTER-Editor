using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Undo and redo for map edits. Keeps full map copies (and the Hi-Res edges when given). Edits close together in time
    /// (typing a value, one paint drag) become one step.
    /// </summary>
    public sealed class MapHistory
    {
        public const int MaxSteps = 200;
        private const double GroupSeconds = 1.0;

        private sealed class Step
        {
            public FalloutMap Map;
            public List<EdgeBlock> Edges;
            public string Label = "Map edit";
        }

        private readonly List<Step> undo = new List<Step>();
        private readonly List<Step> redo = new List<Step>();
        private Step baseline;
        private DateTime lastCommit = DateTime.MinValue;
        private bool groupBroken = true;

        public bool CanUndo { get { return undo.Count > 0; } }
        public bool CanRedo { get { return redo.Count > 0; } }
        public int UndoCount { get { return undo.Count; } }

        /// <summary>Short names of the undo steps, oldest first, and of the redo steps, next first.</summary>
        public List<string> UndoLabels { get { return undo.Select(s => s.Label).ToList(); } }
        public List<string> RedoLabels { get { return redo.AsEnumerable().Reverse().Select(s => s.Label).ToList(); } }

        /// <summary>The edges of the step the last Undo or Redo went to (a copy), or null when none were stored.</summary>
        public List<EdgeBlock> RestoredEdges { get; private set; }

        private static Step Snap(FalloutMap map, IList<EdgeBlock> edges, string label = null)
        {
            return new Step { Map = map.Clone(), Edges = CloneEdges(edges), Label = string.IsNullOrEmpty(label) ? "Map edit" : label };
        }

        public static List<EdgeBlock> CloneEdges(IList<EdgeBlock> edges)
        {
            return edges?.Select(e => new EdgeBlock
            {
                Elevation = e.Elevation, Left = e.Left, Top = e.Top, Right = e.Right, Bottom = e.Bottom,
                Version2Data = e.Version2Data == null ? null : (int[])e.Version2Data.Clone()
            }).ToList();
        }

        /// <summary>Forgets all steps. Call after New or Open.</summary>
        public void Reset(FalloutMap current, IList<EdgeBlock> edges = null)
        {
            undo.Clear();
            redo.Clear();
            baseline = current == null ? null : Snap(current, edges);
            groupBroken = true;
        }

        /// <summary>The next edit starts a new undo step.</summary>
        public void BreakGroup()
        {
            groupBroken = true;
        }

        /// <summary>Records the map after an edit. The state before the edit becomes an undo step.</summary>
        public void Commit(FalloutMap current, IList<EdgeBlock> edges = null, string label = null)
        {
            if (current == null) return;
            DateTime now = DateTime.UtcNow;
            bool newStep = groupBroken || (now - lastCommit).TotalSeconds > GroupSeconds;
            if (newStep && baseline != null)
            {
                baseline.Label = string.IsNullOrEmpty(label) ? (string.IsNullOrEmpty(baseline.Label) ? "Map edit" : baseline.Label) : label;
                undo.Add(baseline);
                if (undo.Count > MaxSteps) undo.RemoveAt(0);
            }
            else if (!string.IsNullOrEmpty(label) && undo.Count > 0) undo[undo.Count - 1].Label = label;
            redo.Clear();
            baseline = Snap(current, edges);
            lastCommit = now;
            groupBroken = false;
        }

        /// <summary>The state after the last edit; another object after every edit, undo or new map.</summary>
        public object State { get { return baseline; } }

        /// <summary>The undo steps, oldest first, as copies. Used to keep them on disk when the editor closes.</summary>
        public List<(FalloutMap Map, List<EdgeBlock> Edges)> Snapshots()
        {
            return undo.Select(s => (s.Map.Clone(), CloneEdges(s.Edges))).ToList();
        }

        /// <summary>Fills the undo history with steps read from disk, with the given map as the state after them.</summary>
        public void RestoreUndo(FalloutMap current, IList<EdgeBlock> edges, IEnumerable<(FalloutMap Map, List<EdgeBlock> Edges)> steps)
        {
            Reset(current, edges);
            foreach (var s in steps) undo.Add(new Step { Map = s.Map, Edges = CloneEdges(s.Edges), Label = "Earlier edit" });
            if (undo.Count > MaxSteps) undo.RemoveRange(0, undo.Count - MaxSteps);
        }

        /// <summary>Records the map as the new outcome of the last step, without another step.</summary>
        public void Amend(FalloutMap current, IList<EdgeBlock> edges = null)
        {
            redo.Clear();
            string label = baseline == null ? null : baseline.Label;
            baseline = Snap(current, edges, label);
        }

        /// <summary>Returns the map before the last step, or null when there is nothing to undo.</summary>
        public FalloutMap Undo()
        {
            return Move(undo, redo);
        }

        /// <summary>Returns the map after the last undone step, or null when there is nothing to redo.</summary>
        public FalloutMap Redo()
        {
            return Move(redo, undo);
        }

        private FalloutMap Move(List<Step> from, List<Step> to)
        {
            if (from.Count == 0) return null;
            Step moved = from[from.Count - 1];
            from.RemoveAt(from.Count - 1);
            if (baseline != null) { baseline.Label = moved.Label; to.Add(baseline); }
            baseline = moved;
            groupBroken = true;
            RestoredEdges = CloneEdges(baseline.Edges);
            return baseline.Map.Clone();
        }
    }
}
