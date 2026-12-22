using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Something that happens: give or take items, set a variable, karma, XP, quest stage, barter, combat, no more talking.</summary>
    [Serializable]
    public sealed class DialogueAction
    {
        public ActionKind Kind;
        public int Ref;
        /// <summary>A second number: the flag, the level of a hex, the lowest number of a pick, the modifier of a roll.</summary>
        public int Extra;
        public int Value = 1;
        /// <summary>The script lines of "Run script", the words of a message, or the name of a variable, sound or part of the script.</summary>
        public string Text = "";
        /// <summary>The number of a message in the .MSG file it came from.</summary>
        public int Msg;
        /// <summary>A value written in script, for a variable or the debug log.</summary>
        public string Script = "";
        /// <summary>It only happens when these pass.</summary>
        public List<DialogueCondition> When = new List<DialogueCondition>();
        /// <summary>What "Remember an answer" asks.</summary>
        public List<DialogueCondition> Tests = new List<DialogueCondition>();

        public bool HasWords { get { return Kind == ActionKind.Message || Kind == ActionKind.FloatLine || Kind == ActionKind.SayAndWait || Kind == ActionKind.SayLine; } }
        public bool HasVariable { get { return Kind >= ActionKind.SetVariable && Kind <= ActionKind.RollVariable || (Kind == ActionKind.GiveItem || Kind == ActionKind.TakeItem || Kind == ActionKind.HandOver) && Text.Length > 0; } }

        public DialogueAction Copy()
        {
            var a = (DialogueAction)MemberwiseClone();
            a.When = When.Select(c => c.Copy()).ToList();
            a.Tests = Tests.Select(c => c.Copy()).ToList();
            return a;
        }

        /// <summary>The variables that conditions and results name.</summary>
        public static IEnumerable<string> VariablesOf(DialogueGraph g)
        {
            return g.AllActions().Where(a => a.HasVariable).Select(a => a.Text)
                .Concat(g.AllConditionLists().SelectMany(l => l).Where(c => c.Kind == CondKind.Variable).Select(c => c.Text)).Distinct(StringComparer.OrdinalIgnoreCase);
        }

        public static bool IsName(string s) { return System.Text.RegularExpressions.Regex.IsMatch(s ?? "", @"^[A-Za-z_]\w{0,40}$"); }
    }
}
