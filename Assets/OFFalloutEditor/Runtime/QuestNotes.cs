using System;
using System.Globalization;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>
    /// The parts of a quest the game has no place for: failed stage, goals, rewards, quests to do first and the starting dialogue.
    /// They stand in data/quests.stages, one line each: a word, the quest's variable, then the values, with tabs between.
    /// </summary>
    public static class QuestNotes
    {
        public static void Write(Quest q, StringBuilder sb)
        {
            void Line(string kind, params object[] values)
            {
                sb.Append(kind).Append('\t').Append(q.Gvar);
                foreach (object v in values) sb.Append('\t').Append(v is int i ? i.ToString(CultureInfo.InvariantCulture) : Clean(v as string));
                sb.Append("\r\n");
            }
            if (q.Failed >= 0) Line("failed", q.Failed);
            if (!string.IsNullOrWhiteSpace(q.StarterDialogue)) Line("starter", q.StarterDialogue.Trim());
            foreach (int first in q.Prerequisites) Line("needs", first);
            foreach (QuestObjective o in q.Objectives) Line("goal", o.DoneAt, o.Text);
            foreach (QuestReward r in q.Rewards) Line("reward", r.Xp, r.Caps, r.ItemPid, r.ItemCount, r.Gvar, r.Amount, r.Text);
        }

        /// <summary>True when the line is one of these; a line of an unknown quest is passed over.</summary>
        public static bool Read(QuestBook book, string[] parts)
        {
            string kind = parts[0].Trim();
            if (Array.IndexOf(new[] { "failed", "starter", "needs", "goal", "reward" }, kind) < 0) return false;
            Quest q = int.TryParse(parts[1], out int gvar) ? book.ByGvar(gvar) : null;
            if (q == null) return true;
            int Number(int at, int otherwise) { return parts.Length > at && int.TryParse(parts[at], out int v) ? v : otherwise; }
            string Text(int at) { return parts.Length > at ? parts[at].Trim() : ""; }
            switch (kind)
            {
                case "failed": q.Failed = Number(2, -1); break;
                case "starter": q.StarterDialogue = Text(2); break;
                case "needs": if (Number(2, -1) >= 0 && !q.Prerequisites.Contains(Number(2, -1))) q.Prerequisites.Add(Number(2, -1)); break;
                case "goal": q.Objectives.Add(new QuestObjective { DoneAt = Number(2, -1), Text = Text(3) }); break;
                default:
                    q.Rewards.Add(new QuestReward
                    {
                        Xp = Number(2, 0), Caps = Number(3, 0), ItemPid = Number(4, -1), ItemCount = Number(5, 1),
                        Gvar = Number(6, -1), Amount = Number(7, 0), Text = Text(8)
                    });
                    break;
            }
            return true;
        }

        private static string Clean(string text)
        {
            return (text ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
        }
    }
}
