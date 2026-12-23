using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Puts an encounter that has a map of its own in some squares of the world map, and finds it again.</summary>
    public sealed partial class EncounterBook
    {
        /// <summary>
        /// Adds the encounter to the tables of these squares. A table that other squares use too is copied first, so nothing
        /// changes for them. Returns how many tables were copied.
        /// </summary>
        public int Place(EncounterLine line, ICollection<(int, int)> squares)
        {
            int copied = 0;
            foreach (IGrouping<string, Square> same in Squares.Where(s => squares.Contains(s.Key)).Select(s => s.Value).GroupBy(s => s.Table.ToLowerInvariant()).ToList())
            {
                Table t = TableOf(same.Key);
                if (t == null) throw new InvalidOperationException("A square uses the table " + same.Key + ", which is not there.");
                if (t.Lines.Count >= MostLines) throw new InvalidOperationException("The table " + t.Name + " is full: the game has room for " + MostLines + " encounters. Leave its squares out.");
                if (same.Count() < SquaresOf(t))
                {
                    t = CopyTable(t, FreeName("My_Table", Tables.Select(o => o.Name)));
                    foreach (Square s in same) s.Table = t.Name;
                    copied++;
                }
                t.Lines.Add(Copy(line));
            }
            return copied;
        }

        /// <summary>The encounters that always happen on this map, each once, with the squares where they can happen.</summary>
        public List<(EncounterLine line, List<(int, int)> squares)> On(string look)
        {
            return Tables.SelectMany(t => t.Lines.Where(l => l.Raw == null && look.Length > 0 && l.Map.Equals(look, StringComparison.OrdinalIgnoreCase)).Select(l => (t, l)))
                .GroupBy(x => x.l.Write()).Select(g => (g.First().l, Squares.Where(s => g.Any(x => x.t.Name.Equals(s.Value.Table, StringComparison.OrdinalIgnoreCase))).Select(s => s.Key).ToList())).ToList();
        }

        /// <summary>Takes an encounter out of every table that has it.</summary>
        public void Remove(string written) { foreach (Table t in Tables) t.Lines.RemoveAll(l => l.Raw == null && l.Write() == written); }

        /// <summary>The script that this critter has most often in the groups of the game, or -1. Without one it may only stand there.</summary>
        public int UsualScript(int pid)
        {
            return Groups.Where(g => !g.IsNew).SelectMany(g => EncounterFoe.In(this, g)).Where(f => f.Pid == pid && f.Script > 0)
                .GroupBy(f => f.Script).OrderByDescending(g => g.Count()).Select(g => g.Key).DefaultIfEmpty(-1).First();
        }

        /// <summary>The team of a group; those who are in one do not fight each other. -1: each critter keeps its own.</summary>
        public int TeamOf(Group g) { return g.Team >= 0 ? g.Team : g.IsNew ? 200 + Groups.IndexOf(g) % 50 : -1; }
    }
}
