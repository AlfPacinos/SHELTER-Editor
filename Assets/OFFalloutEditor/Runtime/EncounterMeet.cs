using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace OFFalloutEditor
{
    /// <summary>Whom the player meets on an encounter map, and in which squares of the world map.</summary>
    public sealed class EncounterMeet
    {
        public EncounterLine Line = new EncounterLine { Chance = 20, Min = 2, Max = 4, Said = "" };
        public readonly HashSet<(int, int)> Areas = new HashSet<(int, int)>();
        /// <summary>How it stands in the game's file, or null when it is not there yet.</summary>
        public string Was;
        public FalloutMap Map;

        public EncounterMeet For(FalloutMap map)
        {
            var m = new EncounterMeet { Map = map, Was = Was, Line = EncounterLine.Read(Line.Write()) };
            // A line without a group cannot be read back; the fields are still the user's.
            if (m.Line.Raw != null) m.Line = new EncounterLine { Chance = Line.Chance, Min = Line.Min, Max = Line.Max, Does = Line.Does, Group = Line.Group, With = Line.With, LevelFrom = Line.LevelFrom, LevelTo = Line.LevelTo };
            m.Line.Said = Line.Said;
            m.Areas.UnionWith(Areas);
            return m;
        }

        /// <summary>DEN_Slavers becomes "Slavers": the first part of the game's names is a place.</summary>
        public static string Plain(string group)
        {
            string s = Regex.Replace(group, "^[A-Z][A-Z0-9]+_", "").Replace('_', ' ').Trim();
            return s.Length == 0 ? group : s;
        }
    }
}
