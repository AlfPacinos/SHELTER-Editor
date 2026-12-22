using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace OFFalloutEditor
{
    internal sealed partial class BlockerLearn
    {
        internal sealed class Result
        {
            public int Arts;
            /// <summary>Of the hexes proposed, the share the maps block; of the hexes the maps usually block, the share proposed.</summary>
            public double Precision, Recall;
            public override string ToString() { return Arts + " pictures, right " + Precision.ToString("P0") + ", found " + Recall.ToString("P0"); }
        }

        /// <summary>
        /// Compares shapes with maps they were not learned from. A hex where a wall or other scenery stood does not count,
        /// as no blocker was needed there. "Usually" is in 60% of the placements or more.
        /// </summary>
        public static Result Score(BlockerLearn test, Func<Seen, IEnumerable<Vector2Int>> shape)
        {
            var r = new Result();
            double right = 0, proposed = 0, found = 0, usual = 0;
            foreach (Seen s in test.Art.Values.Where(s => s.Total >= 4))
            {
                IEnumerable<Vector2Int> answer = shape(s);
                if (answer == null) continue;
                r.Arts++;
                var set = new HashSet<Vector2Int>(answer);
                foreach (Vector2Int o in set.Union(s.Hits.Keys))
                {
                    s.Hits.TryGetValue(o, out int hits);
                    s.Taken.TryGetValue(o, out int taken);
                    double free = s.Total - taken;
                    if (free <= 0) continue;
                    if (set.Contains(o)) { proposed++; right += hits / free; }
                    if (free >= 3 && hits >= 0.6 * free) { usual++; if (set.Contains(o)) found++; }
                }
            }
            r.Precision = proposed == 0 ? 0 : right / proposed;
            r.Recall = usual == 0 ? 0 : found / usual;
            return r;
        }

        /// <summary>What the editor would say if this were its table: the maps, then the names left open, then the picture.</summary>
        public Func<Seen, IEnumerable<Vector2Int>> AsEditor()
        {
            Dictionary<string, List<Vector2Int>> shapes = Shapes();
            var open = new HashSet<string>(OpenNames());
            return s =>
            {
                if (shapes.TryGetValue(s.Key, out List<Vector2Int> known)) return known;
                if (open.Contains(SolidShapes.Key(s.Container, s.Name)) || (!s.Container && SolidShapes.NamedOpen(s.Name))) return new Vector2Int[0];
                var guess = s.Frame.Width >= SolidShapes.MinWidth ? SolidShapes.Guess(s.Frame) : new List<Vector2Int>();
                return s.Container ? guess.Prepend(Vector2Int.zero) : guess;
            };
        }

        /// <summary>The text of SolidShapes.Table.cs for what was learned.</summary>
        public string TableSource()
        {
            var sb = new StringBuilder("namespace OFFalloutEditor\n{\n    public static partial class SolidShapes\n    {\n");
            sb.Append("        // Made by BlockerLearn.TableSource from the " + MapsRead + " maps of master.dat. The self test makes it again and compares.\n");
            void Text(string name, IEnumerable<string> entries)
            {
                var lines = new List<string>();
                var line = new StringBuilder();
                foreach (string e in entries)
                {
                    if (line.Length > 0 && line.Length + e.Length > 170) { lines.Add(line.ToString()); line.Clear(); }
                    line.Append(e).Append('|');
                }
                lines.Add(line.ToString().TrimEnd('|'));
                sb.Append("        private const string " + name + " =\n" + string.Join(" +\n", lines.Select(l => "            \"" + l + "\"")) + ";\n");
            }
            Text("OpenNameList", OpenNames());
            Text("Table", Shapes().OrderBy(s => s.Key, StringComparer.Ordinal).Select(s => SolidShapes.Format(s.Key, s.Value)));
            return sb.Append("    }\n}\n").ToString();
        }
    }
}
