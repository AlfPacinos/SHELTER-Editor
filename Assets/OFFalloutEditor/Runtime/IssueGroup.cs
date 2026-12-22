using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>One entry of the Check list: a single issue, or all issues of the same kind together.</summary>
    public sealed class IssueGroup
    {
        /// <summary>One place to show: an object of the map, or only a hex.</summary>
        public sealed class Spot
        {
            public MapObject Object;
            public int Tile, Elevation;
            /// <summary>The message for this place; null when the group's text says it all.</summary>
            public string Text;
        }

        /// <summary>The same for the same kind of issue after every check, so an opened list stays open.</summary>
        public string Key;
        public string Text;
        public IssueSeverity Severity;
        public string Category;
        public MapFix Fix;
        public MapHelp Help;
        /// <summary>How many issues or objects it speaks of.</summary>
        public int Count;
        public readonly List<Spot> Spots = new List<Spot>();

        /// <summary>Errors first, then warnings, then notes. The summary line is left out.</summary>
        public static List<IssueGroup> Make(IEnumerable<ValidationIssue> issues)
        {
            var groups = new List<IssueGroup>();
            foreach (var g in issues.Where(i => i.Category != "Summary").GroupBy(i => (i.Severity, i.Category, i.Many ?? i.Message, i.Fix)))
            {
                ValidationIssue first = g.First();
                int n = g.Count();
                var group = new IssueGroup { Severity = first.Severity, Category = first.Category, Fix = first.Fix, Help = first.Help, Count = first.Places != null ? first.Places.Count : n };
                group.Text = n > 1 && first.Many != null ? string.Format(first.Many, n) : first.Message;
                // Numbers in the text may change with the map; the kind does not.
                group.Key = first.Category + first.Fix + new string((first.Many ?? first.Message).Where(c => !char.IsDigit(c)).ToArray());
                foreach (ValidationIssue i in g)
                {
                    if (i.Places != null) group.Spots.AddRange(i.Places.Select(o => new Spot { Object = o, Tile = o.Tile, Elevation = o.Elevation }));
                    else if (i.Owner != null || i.Tile >= 0) group.Spots.Add(new Spot { Object = i.Owner, Tile = i.Owner != null ? i.Owner.Tile : i.Tile, Elevation = i.Owner != null ? i.Owner.Elevation : i.Elevation, Text = n > 1 ? i.Message : null });
                }
                groups.Add(group);
            }
            return groups.OrderByDescending(g => (int)g.Severity).ToList();
        }
    }
}
