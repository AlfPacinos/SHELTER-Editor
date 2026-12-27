using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Finding and replacing the same words in all the lines and replies of a dialogue.</summary>
    public sealed partial class DialogueGraph
    {
        /// <summary>Every piece of text the talk says: the NPC lines, the other lines and the player replies.</summary>
        public IEnumerable<string> AllTexts()
        {
            foreach (DialogueNode n in Nodes)
            {
                if (!string.IsNullOrEmpty(n.NpcText)) yield return n.NpcText;
                foreach (DialogueLine l in n.Lines) if (!string.IsNullOrEmpty(l.Text)) yield return l.Text;
                foreach (DialogueReply r in n.Replies)
                {
                    if (!string.IsNullOrEmpty(r.Text)) yield return r.Text;
                    foreach (DialogueLine o in r.Others) if (!string.IsNullOrEmpty(o.Text)) yield return o.Text;
                }
            }
        }

        private static int CountWord(string text, string term)
        {
            int n = 0, at = 0;
            while (!string.IsNullOrEmpty(text) && (at = text.IndexOf(term, at, StringComparison.OrdinalIgnoreCase)) >= 0)
            {
                n++;
                at += term.Length;
            }
            return n;
        }

        private static string SwapWord(string text, string term, string with)
        {
            if (string.IsNullOrEmpty(text)) return text;
            var sb = new System.Text.StringBuilder();
            int at = 0, last = 0;
            while ((at = text.IndexOf(term, at, StringComparison.OrdinalIgnoreCase)) >= 0)
            {
                sb.Append(text, last, at - last).Append(with ?? "");
                at += term.Length;
                last = at;
            }
            return sb.Append(text, last, text.Length - last).ToString();
        }

        /// <summary>How many times the words show in the NPC lines and the replies. Case is not looked at.</summary>
        public int CountText(string term)
        {
            if (string.IsNullOrWhiteSpace(term)) return 0;
            return AllTexts().Sum(t => CountWord(t, term));
        }

        /// <summary>Changes the words in all the NPC lines and the replies. Returns how many places changed.</summary>
        public int ReplaceText(string term, string with)
        {
            if (string.IsNullOrWhiteSpace(term)) return 0;
            int n = 0;
            foreach (DialogueNode node in Nodes)
            {
                n += CountWord(node.NpcText, term);
                node.NpcText = SwapWord(node.NpcText, term, with);
                foreach (DialogueLine l in node.Lines) { n += CountWord(l.Text, term); l.Text = SwapWord(l.Text, term, with); }
                foreach (DialogueReply r in node.Replies)
                {
                    n += CountWord(r.Text, term);
                    r.Text = SwapWord(r.Text, term, with);
                    foreach (DialogueLine o in r.Others) { n += CountWord(o.Text, term); o.Text = SwapWord(o.Text, term, with); }
                }
            }
            return n;
        }
    }
}
