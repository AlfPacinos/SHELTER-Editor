using System;

namespace OFFalloutEditor
{
    /// <summary>Makes a dialogue for a quest entry. It is the other way round of MakeDelivery.</summary>
    public static class QuestDialogue
    {
        /// <summary>A free 8-character script name for the quest's dialogue, such as QST9.</summary>
        public static string ScriptNameFor(Quest q)
        {
            string s = "QST" + (q != null ? Math.Max(0, q.Gvar) : 0);
            return s.Length > 8 ? s.Substring(0, 8) : s;
        }

        /// <summary>A new dialogue that offers the quest, takes it and finishes it with the quest's rewards.</summary>
        public static DialogueGraph CreateForQuest(Quest q, string scriptName)
        {
            string name = string.IsNullOrWhiteSpace(scriptName) ? ScriptNameFor(q) : scriptName.Trim().ToUpperInvariant();
            var g = new DialogueGraph { ScriptName = name, NpcName = "Quest giver" };
            DialogueNode from = g.AddNode(40, 40);
            from.Title = "Greeting";
            from.NpcText = "Hello. I may have work for you.";
            from.Replies.Add(new DialogueReply { Text = "Goodbye.", Target = -1 });
            g.Starts.Add(new DialogueStart { Node = from.Id });
            g.MakeQuest(from, q);
            return g;
        }
    }
}
