using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>One Pip-Boy quest: a global variable whose value is the quest stage.</summary>
    [Serializable]
    public sealed class Quest
    {
        /// <summary>Message number in map.msg naming the place the quest is listed under.</summary>
        public int Location;
        /// <summary>Message number in quests.msg with the quest text.</summary>
        public int DescriptionId;
        public string Description = "";
        public int Gvar;
        /// <summary>Stage at which the Pip-Boy shows the quest.</summary>
        public int Display = 1;
        /// <summary>Stage at which the Pip-Boy shows it as done.</summary>
        public int Completed = 2;
        public string Comment = "";
        /// <summary>Named stages, for the editor and the dialogue designer (not stored by the game).</summary>
        public List<QuestStage> Stages = new List<QuestStage>();
    }

    [Serializable]
    public sealed class QuestStage
    {
        public int Value;
        public string Name = "";
    }

    /// <summary>The game's quest list (data\quests.txt) with its texts (quests.msg) and place names (map.msg).</summary>
    public sealed class QuestBook
    {
        public readonly List<Quest> Quests = new List<Quest>();
        public readonly SortedDictionary<int, string> Places = new SortedDictionary<int, string>();
        public DialogueDocument QuestTexts = DialogueDocument.CreateNew("QUESTS.MSG");
        public const string ListPath = "data/quests.txt", TextPath = "text/english/game/quests.msg", PlacePath = "text/english/game/map.msg";

        public static QuestBook Load(GameFileSystem vfs)
        {
            var book = new QuestBook();
            if (vfs == null) return book;
            byte[] msg = vfs.ReadFile(TextPath);
            if (msg != null) book.QuestTexts = DialogueDocument.Read("QUESTS.MSG", msg);
            byte[] places = vfs.ReadFile(PlacePath);
            if (places != null)
                foreach (DialogueEntry e in DialogueDocument.Read("MAP.MSG", places).Entries)
                    if (e.Id >= 1500 && e.Id < 1600) book.Places[e.Id] = e.Text.Trim();
            byte[] list = vfs.ReadFile(ListPath);
            if (list != null) book.ReadList(Encoding.GetEncoding(28591).GetString(list));
            return book;
        }

        /// <summary>Reads "location, description, gvar, display, completed" lines; the comment line above a quest is kept with it.</summary>
        public void ReadList(string text)
        {
            Quests.Clear();
            string lastComment = "";
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.StartsWith("#", StringComparison.Ordinal)) { string c = line.TrimStart('#').Trim(); lastComment = c.Contains("quests.msg") || c.Contains("threshold") ? "" : c; continue; }
                if (line.Length == 0) { lastComment = ""; continue; }
                string[] parts = line.Split(',');
                if (parts.Length < 5) continue;
                var n = new int[5];
                bool ok = true;
                for (int i = 0; i < 5; i++) ok &= int.TryParse(parts[i].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out n[i]);
                if (!ok) continue;
                var q = new Quest { Location = n[0], DescriptionId = n[1], Gvar = n[2], Display = n[3], Completed = n[4], Comment = lastComment };
                q.Description = QuestTexts.Entries.FirstOrDefault(e => e.Id == q.DescriptionId)?.Text ?? "";
                Quests.Add(q);
                lastComment = "";
            }
        }

        public Quest ByGvar(int gvar) { return Quests.FirstOrDefault(q => q.Gvar == gvar); }

        public string Place(int location) { return Places.TryGetValue(location, out string s) ? s : "place " + location; }

        /// <summary>A short name for the quest that uses this variable, or the variable name.</summary>
        public string NameOf(int gvar, GameNames names)
        {
            Quest q = ByGvar(gvar);
            if (q == null) return names != null ? names.Global(gvar) : "GVAR " + gvar;
            string d = q.Description ?? "";
            return d.Length > 40 ? d.Substring(0, 40) + "..." : d.Length > 0 ? d : (names != null ? names.Global(gvar) : "GVAR " + gvar);
        }

        public int NextDescriptionId() { return Math.Max(100, QuestTexts.Entries.Count == 0 ? 100 : QuestTexts.Entries.Max(e => e.Id) + 1); }

        /// <summary>The quest list in the game's format, with a comment line above each quest.</summary>
        public string WriteList()
        {
            var sb = new StringBuilder();
            sb.Append("#\r\n# quests.txt (written by Old Fallout Map Editor)\r\n#\r\n#   location, description, gvar_index, display_threshold, completed_threshold\r\n#\r\n\r\n");
            foreach (Quest q in Quests)
            {
                if (!string.IsNullOrWhiteSpace(q.Comment)) sb.Append("# ").Append(q.Comment.Trim()).Append("\r\n");
                sb.Append(q.Location).Append(", ").Append(q.DescriptionId).Append(", ").Append(q.Gvar).Append(", ").Append(q.Display).Append(", ").Append(q.Completed).Append("\r\n");
            }
            return sb.ToString();
        }

        /// <summary>Puts each quest's text into quests.msg, adding or changing its line.</summary>
        public void SyncTexts()
        {
            foreach (Quest q in Quests)
            {
                DialogueEntry e = QuestTexts.Entries.FirstOrDefault(x => x.Id == q.DescriptionId);
                if (e == null) QuestTexts.Entries.Add(new DialogueEntry { Id = q.DescriptionId, Text = q.Description });
                else if (e.Text != q.Description) e.Text = q.Description;
            }
        }

        public List<string> Validate(GameNames names)
        {
            var issues = new List<string>();
            foreach (Quest q in Quests)
            {
                string label = string.IsNullOrWhiteSpace(q.Description) ? "Quest " + q.DescriptionId : q.Description;
                if (label.Length > 30) label = label.Substring(0, 30) + "...";
                if (string.IsNullOrWhiteSpace(q.Description)) issues.Add(label + ": the quest text is empty.");
                if (names != null && names.Globals.Count > 0 && (q.Gvar < 0 || q.Gvar >= names.Globals.Count)) issues.Add(label + ": global variable " + q.Gvar + " does not exist.");
                if (q.Completed <= q.Display) issues.Add(label + ": the done stage must be higher than the shown stage.");
                if (Quests.Count(o => o.DescriptionId == q.DescriptionId) > 1) issues.Add(label + ": another quest uses text " + q.DescriptionId + ".");
            }
            return issues;
        }
    }
}
