using System;
using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>
    /// Undo and redo for map edits. Keeps full map copies. Edits close together in time
    /// (typing a value, one paint drag) become one step.
    /// </summary>
    public sealed class MapHistory
    {
        public const int MaxSteps = 40;
        private const double GroupSeconds = 1.0;

        private readonly List<FalloutMap> undo = new List<FalloutMap>();
        private readonly List<FalloutMap> redo = new List<FalloutMap>();
        private FalloutMap baseline;
        private DateTime lastCommit = DateTime.MinValue;
        private bool groupBroken = true;

        public bool CanUndo { get { return undo.Count > 0; } }
        public bool CanRedo { get { return redo.Count > 0; } }
        public int UndoCount { get { return undo.Count; } }

        /// <summary>Forgets all steps. Call after New, Open or Generate.</summary>
        public void Reset(FalloutMap current)
        {
            undo.Clear();
            redo.Clear();
            baseline = current == null ? null : current.Clone();
            groupBroken = true;
        }

        /// <summary>The next edit starts a new undo step.</summary>
        public void BreakGroup()
        {
            groupBroken = true;
        }

        /// <summary>Records the map after an edit. The state before the edit becomes an undo step.</summary>
        public void Commit(FalloutMap current)
        {
            if (current == null) return;
            DateTime now = DateTime.UtcNow;
            bool newStep = groupBroken || (now - lastCommit).TotalSeconds > GroupSeconds;
            if (newStep && baseline != null)
            {
                undo.Add(baseline);
                if (undo.Count > MaxSteps) undo.RemoveAt(0);
            }
            redo.Clear();
            baseline = current.Clone();
            lastCommit = now;
            groupBroken = false;
        }

        /// <summary>Returns the map before the last step, or null when there is nothing to undo.</summary>
        public FalloutMap Undo()
        {
            if (undo.Count == 0) return null;
            if (baseline != null) redo.Add(baseline);
            baseline = undo[undo.Count - 1];
            undo.RemoveAt(undo.Count - 1);
            groupBroken = true;
            return baseline.Clone();
        }

        /// <summary>Returns the map after the last undone step, or null when there is nothing to redo.</summary>
        public FalloutMap Redo()
        {
            if (redo.Count == 0) return null;
            if (baseline != null) undo.Add(baseline);
            baseline = redo[redo.Count - 1];
            redo.RemoveAt(redo.Count - 1);
            groupBroken = true;
            return baseline.Clone();
        }
    }
}
