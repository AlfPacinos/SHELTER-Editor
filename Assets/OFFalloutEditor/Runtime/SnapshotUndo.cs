using System;
using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>Undo and redo by whole copies: the cave plan and the world map locations are small, so a copy per step is cheap.</summary>
    public sealed class SnapshotUndo<T>
    {
        private readonly List<T> undo = new List<T>(), redo = new List<T>();
        private readonly Func<T, T> copy;
        private const int Max = 60;

        public SnapshotUndo(Func<T, T> copy) { this.copy = copy; }

        public bool CanUndo { get { return undo.Count > 0; } }
        public bool CanRedo { get { return redo.Count > 0; } }

        /// <summary>Remembers the state as it is before a change.</summary>
        public void Push(T before)
        {
            undo.Add(copy(before));
            if (undo.Count > Max) undo.RemoveAt(0);
            redo.Clear();
        }

        /// <summary>The state to go back to, given the state now; default when there is none.</summary>
        public T Undo(T now)
        {
            if (undo.Count == 0) return default(T);
            redo.Add(copy(now));
            T back = undo[undo.Count - 1];
            undo.RemoveAt(undo.Count - 1);
            return back;
        }

        public T Redo(T now)
        {
            if (redo.Count == 0) return default(T);
            undo.Add(copy(now));
            T forward = redo[redo.Count - 1];
            redo.RemoveAt(redo.Count - 1);
            return forward;
        }

        public bool Any(Func<T, bool> which) { return undo.Exists(x => which(x)) || redo.Exists(x => which(x)); }

        public void Clear() { undo.Clear(); redo.Clear(); }
    }
}
