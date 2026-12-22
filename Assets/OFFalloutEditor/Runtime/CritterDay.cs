using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    public enum DayKind { Stand, Round, Wander, Away }

    /// <summary>What a critter does from one hour on.</summary>
    [Serializable]
    public sealed class DayPart
    {
        public int Hour;
        public DayKind Kind;
        /// <summary>Stand, wander and away use the first; a round goes through all of them and starts again.</summary>
        public List<int> Hexes = new List<int>();
        /// <summary>0 to 5, or -1 to look anywhere.</summary>
        public int Facing = -1;
        public int Radius = 5;
        public int Wait = 5;
    }

    /// <summary>A critter's day: where it is at which hour, its rounds, and what it guards. It becomes part of the critter's script.</summary>
    [Serializable]
    public sealed class CritterDay
    {
        public const int MostParts = 12, MostHexes = 24, WarnNode = 101, FightNode = 102;
        /// <summary>Set for critters. JsonUtility cannot leave a field out.</summary>
        public bool On;
        /// <summary>Whose day it is: the map's name and the number of the object on it.</summary>
        public string Critter = "";
        public int Level;
        public List<DayPart> Parts = new List<DayPart>();
        /// <summary>Leave out what the old script does by itself all the time, such as walking about.</summary>
        public bool DropOld;
        public bool Guards;
        /// <summary>The middle of the guarded place, or -1: wherever the critter is.</summary>
        public int GuardHex = -1;
        public int GuardRadius = 5, Warnings = 2, GuardWait = 8;
        public string WarnSays = "Stay back.", FightSays = "I warned you!";
        /// <summary>When all of these are true, the player may pass. None: never.</summary>
        public List<DialogueCondition> MayPass = new List<DialogueCondition>();

        public IEnumerable<DayPart> InOrder { get { return Parts.OrderBy(p => p.Hour); } }

        public List<string> Problems()
        {
            var list = new List<string>();
            if (Parts.Count == 0 && !Guards) list.Add("Add a part of the day, or let it guard a place.");
            if (Parts.Count > MostParts) list.Add("There is room for " + MostParts + " parts of the day.");
            foreach (DayPart p in Parts)
            {
                string at = "From " + p.Hour + ":00: ";
                if (p.Hour < 0 || p.Hour > 23) list.Add(at + "the hour goes from 0 to 23.");
                if (p.Hexes.Count == 0) list.Add(at + "choose the hex on the map.");
                else if (p.Kind == DayKind.Round && p.Hexes.Count < 2) list.Add(at + "a round needs two hexes or more.");
                if (p.Hexes.Count > MostHexes) list.Add(at + "a round has room for " + MostHexes + " hexes.");
                if (p.Hexes.Any(h => h < 0 || h >= MapConstants.HexCount)) list.Add(at + "a hex is not on the map.");
                if (p.Kind == DayKind.Wander && (p.Radius < 1 || p.Radius > 30)) list.Add(at + "it can wander 1 to 30 hexes away.");
                if (p.Wait < 0) list.Add(at + "the wait cannot be below 0.");
            }
            foreach (var g in Parts.GroupBy(p => p.Hour).Where(g => g.Count() > 1)) list.Add("Two parts of the day start at " + g.Key + ":00.");
            if (Guards && (GuardRadius < 1 || Warnings < 0 || GuardWait < 1)) list.Add("Guard: the distance and the seconds must be 1 or more.");
            if (Guards && Warnings > 0 && WarnSays.Trim().Length == 0) list.Add("Guard: write what it says as a warning.");
            return list;
        }
    }
}
