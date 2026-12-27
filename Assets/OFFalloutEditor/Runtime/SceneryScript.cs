using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace OFFalloutEditor
{
    public enum ObjectChange { Nothing, Picture, Opens, Unlocks, UnlocksAndOpens, Locks, Vanishes }
    public enum PlayerGoes { Nowhere, Hex, Map }

    /// <summary>One thing the player can do to an object: use an item or a skill on it, or use it with bare hands, and what happens then.</summary>
    [Serializable]
    public sealed class SceneryRule
    {
        /// <summary>Its number in the script's memory, from 1. It stays when rules are moved.</summary>
        public int Id;
        /// <summary>The item that is used, 0 for bare hands, -1 when it is not chosen yet.</summary>
        public int Pid = -1;
        /// <summary>The skill that is used on it, or -1. Then Pid does not count.</summary>
        public int Skill = -1;
        public bool UsedUp = true, Once = true;
        /// <summary>The Id of a rule that must have worked before, or 0.</summary>
        public int After;
        public List<DialogueCondition> When = new List<DialogueCondition>();
        public CheckKind Check;
        public int CheckRef, CheckMod;
        public string Says = "", FailSays = "";
        public List<DialogueAction> Results = new List<DialogueAction>();
        public ObjectChange Change;
        public int Frame = 1;
        public PlayerGoes Goes;
        public int Hex = -1, Level, Map = -1;

        public bool BySkill { get { return Skill >= 0; } }
        public bool ByHand { get { return Skill < 0 && Pid == 0; } }
        public bool ByItem { get { return Skill < 0 && Pid != 0; } }
        public bool DoesNothing { get { return Says.Trim().Length == 0 && Results.Count == 0 && Change == ObjectChange.Nothing && Goes == PlayerGoes.Nowhere; } }
    }

    /// <summary>
    /// What happens when the player uses items on an object of the map, such as a rope on a well. It becomes a script of the game.
    /// This description is kept beside the script's source, so that it can be changed later.
    /// </summary>
    [Serializable]
    public sealed class SceneryScript
    {
        /// <summary>The script remembers in one number which rules have worked, so there is room for this many.</summary>
        public const int MostRules = 30;
        public const string Extension = ".use.json";
        public string Name = "", Title = "";
        public int ScriptIndex = -1;
        /// <summary>What the player reads when looking at the object. Empty: the game's own text.</summary>
        public string Look = "";
        public List<SceneryRule> Rules = new List<SceneryRule>();
        /// <summary>The script the object had before. This one is a copy of it with the uses in front, so it goes on doing what it did. Empty: none.</summary>
        public string BaseName = "";
        /// <summary>For a critter: its day. Then there are no rules.</summary>
        public CritterDay Day = new CritterDay();
        [NonSerialized] internal byte[] BaseCode;
        [NonSerialized] internal ScriptCode Base;
        [NonSerialized] private int baseLocals;

        // What makes sense without an NPC and without a dialogue window.
        public static readonly CondKind[] Asks = DialogueKinds.CondOrder.Where(k => !k.ToString().StartsWith("Npc")).Except(new[]
            { CondKind.SeesPlayer, CondKind.LineExists, CondKind.RoomForFollower, CondKind.Variable, CondKind.LocalVar, CondKind.LocalFlag }).ToArray();
        public static readonly ActionKind[] Does =
        {
            ActionKind.GiveItem, ActionKind.TakeItem, ActionKind.Caps, ActionKind.GiveXp, ActionKind.Karma, ActionKind.SetQuest, ActionKind.SetGlobal, ActionKind.AddGlobal, ActionKind.GlobalFlagOn, ActionKind.GlobalFlagOff,
            ActionKind.SetMapVar, ActionKind.AddMapVar, ActionKind.Message, ActionKind.PlaySound, ActionKind.FadeOut, ActionKind.FadeIn, ActionKind.PassTime, ActionKind.Heal, ActionKind.Poison, ActionKind.CurePoison,
            ActionKind.RadiationUp, ActionKind.RadiationDown, ActionKind.TrainSkill, ActionKind.GivePerk, ActionKind.MarkArea, ActionKind.WorldMap, ActionKind.SharedValue, ActionKind.RunScript
        };

        public static SceneryScript Create(string title, string name) { var s = new SceneryScript { Title = title, Name = name }; s.AddRule(); return s; }

        public SceneryRule Find(int id) { return Rules.Find(r => r.Id == id); }

        public SceneryRule AddRule()
        {
            if (Rules.Count >= MostRules) return null;
            int id = 1;
            while (Find(id) != null) id++;
            var r = new SceneryRule { Id = id };
            Rules.Add(r);
            return r;
        }

        public void Remove(SceneryRule r)
        {
            Rules.Remove(r);
            foreach (SceneryRule o in Rules.Where(o => o.After == r.Id)) o.After = 0;
        }

        public SceneryScript Copy() { return JsonUtility.FromJson<SceneryScript>(JsonUtility.ToJson(this)); }

        /// <summary>The same as a dialogue: each rule is a node. That gives its texts, its variables and its way into the game.</summary>
        public DialogueGraph ToGraph()
        {
            var g = new DialogueGraph { ScriptName = Name, NpcName = Title, ScriptIndex = ScriptIndex, RefuseText = Look, Uses = this, GameLocals = baseLocals };
            foreach (SceneryRule r in Rules)
                g.Nodes.Add(new DialogueNode { Id = r.Id, Title = "Rule " + (Rules.IndexOf(r) + 1), NpcText = r.Says, OnEnter = r.Results, Lines = { new DialogueLine { Text = r.FailSays, Conditions = r.When } } });
            if (Day.On && Day.Guards)
            {
                g.Nodes.Add(new DialogueNode { Id = CritterDay.WarnNode, Title = "Guard", NpcText = Day.WarnSays, Lines = { new DialogueLine { Conditions = Day.MayPass } } });
                g.Nodes.Add(new DialogueNode { Id = CritterDay.FightNode, Title = "Guard attacks", NpcText = Day.FightSays });
            }
            return g;
        }

        public List<string> Problems()
        {
            var list = new List<string>();
            if (!DialogueDocument.IsValidName(Name + ".MSG", out string bad)) list.Add("Script name: " + bad);
            if (Day.On) list.AddRange(Day.Problems());
            else if (Rules.Count == 0) list.Add("There is no rule: nothing would happen.");
            for (int i = 0; i < Rules.Count; i++)
            {
                SceneryRule r = Rules[i];
                string at = "Rule " + (i + 1) + ": ";
                if (r.ByItem && r.Pid < 0) list.Add(at + "choose the item.");
                if (r.DoesNothing) list.Add(at + "nothing happens. Write a message or add a result.");
                if (r.After == r.Id) list.Add(at + "it cannot wait for itself.");
                else if (r.After != 0 && Find(r.After) == null) list.Add(at + "the rule it waits for is gone.");
                if (r.Change == ObjectChange.Picture && r.Frame < 0) list.Add(at + "the picture number cannot be below 0.");
                if (r.Goes == PlayerGoes.Hex && (r.Hex < 0 || r.Hex >= MapConstants.HexCount || r.Level < 0 || r.Level > 2)) list.Add(at + "choose the hex where the player goes.");
                if (r.Goes == PlayerGoes.Map && r.Map < 0) list.Add(at + "choose the map where the player goes.");
            }
            foreach (List<SceneryRule> loop in Loops()) list.Add("These rules wait for each other, so none of them can work: " + string.Join(", ", loop.Select(r => Rules.IndexOf(r) + 1)) + ".");
            list.AddRange(ToGraph().ResultProblems());
            return list;
        }

        private IEnumerable<List<SceneryRule>> Loops()
        {
            var told = new HashSet<int>();
            foreach (SceneryRule r in Rules)
            {
                var way = new List<SceneryRule>();
                for (SceneryRule at = r; at != null && !way.Contains(at); at = at.After == 0 ? null : Find(at.After)) way.Add(at);
                SceneryRule last = way[way.Count - 1];
                if (last.After != r.Id || last == r || told.Contains(r.Id)) continue;
                foreach (SceneryRule w in way) told.Add(w.Id);
                yield return way;
            }
        }

        /// <summary>A name of 8 letters that no script has: from the object's name and a number.</summary>
        public static string FreeName(string title, IList<string> scripts, string letter = "U")
        {
            string start = new string((title ?? "").ToUpperInvariant().Where(c => c >= 'A' && c <= 'Z').Take(5).ToArray());
            if (start.Length == 0) start = "THING";
            for (int i = 1; i < 1000; i++) if (DialogueSetup.LineOf(scripts, letter + start.Substring(0, Math.Min(start.Length, 7 - i.ToString().Length)) + i) < 0) return letter + start.Substring(0, Math.Min(start.Length, 7 - i.ToString().Length)) + i;
            return "";
        }

        public static string PathOf(GameFileSystem fs, string name) { return Path.Combine(DialoguePatch.Folder(fs), name.ToLowerInvariant() + Extension); }

        /// <summary>The description of a script made here, or null when the script is somebody else's.</summary>
        public static SceneryScript Load(GameFileSystem fs, string name)
        {
            string path = PathOf(fs, name);
            if (!File.Exists(path)) return null;
            SceneryScript s = null;
            try { s = JsonUtility.FromJson<SceneryScript>(File.ReadAllText(path, Encoding.UTF8)); } catch (ArgumentException ex) { Debug.LogWarning(ex.Message); }
            if (s == null || s.Rules == null || !string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("The description of this script cannot be read:\n" + path);
            return s;
        }

        /// <summary>Reads the script this one goes on from. Every export starts from the game's present version of it.</summary>
        internal void ReadBase(GameFileSystem fs)
        {
            Base = null;
            BaseCode = null;
            baseLocals = 0;
            if (BaseName.Length == 0) return;
            BaseCode = fs.ReadFile("scripts/" + BaseName.ToLowerInvariant() + ".int");
            if (BaseCode == null) throw new FileNotFoundException("The object's script " + BaseName + ".int is not in the game, so its work cannot be kept. Take the tick off \"Keep what its script does\".");
            Base = ScriptCode.Read(BaseCode);
            if (Base.Find("Rule1") != null || Base.Find("DayPlan") != null) throw new InvalidDataException(BaseName + " already has uses made with S.H.E.L.T.E.R., but their description is not here. Only the one who made them can change them.");
            string[] lines = DialogueSetup.Lines(fs);
            int at = DialogueSetup.LineOf(lines, BaseName);
            baseLocals = Math.Max(at < 0 ? 0 : DialogueSetup.LocalsOf(lines[at]), DialogueScript.HighestLocal(new ScriptText().All(Base)) + 1);
        }

        /// <summary>Compiles the script and puts it in the game. A new one gets its line in the script list.</summary>
        public string Export(GameFileSystem fs, string compilerPath, out bool compiled)
        {
            ReadBase(fs);
            DialogueGraph g = ToGraph();
            string report = DialogueSetup.Export(fs, g, fs.GameRoot, compilerPath, out compiled);
            if (!compiled) return report;
            ScriptIndex = g.ScriptIndex;
            SafeFile.Write(PathOf(fs, Name), new UTF8Encoding(false).GetBytes(JsonUtility.ToJson(this, true)), false);
            return report;
        }
    }
}
