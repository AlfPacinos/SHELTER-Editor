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
        /// <summary>Stage at which the quest is failed (-1 = never fails).</summary>
        public int Failed = -1;
        public string Comment = "";
        /// <summary>Optional sub-objectives.</summary>
        public List<QuestObjective> Objectives = new List<QuestObjective>();
        /// <summary>Rewards granted when the quest is completed.</summary>
        public List<QuestReward> Rewards = new List<QuestReward>();
        /// <summary>Quest global variables that must be completed before this one shows.</summary>
        public List<int> Prerequisites = new List<int>();
        /// <summary>Script name of the dialogue that starts this quest (for reference).</summary>
        public string StarterDialogue = "";
        /// <summary>Named stages, for the editor and the dialogue designer (not stored by the game).</summary>
        public List<QuestStage> Stages = new List<QuestStage>();
    }

    [Serializable]
    public sealed class QuestStage
    {
        public int Value;
        public string Name = "";
        /// <summary>Optional journal text shown when this stage is reached.</summary>
        public string Journal = "";
    }

    [Serializable]
    public sealed class QuestObjective
    {
        public string Text = "";
        /// <summary>Named stage value at which this objective is complete (-1 = always).</summary>
        public int DoneAt = -1;
    }

    [Serializable]
    public sealed class QuestReward
    {
        public string Text = "";
        /// <summary>Global variable to add to, or -1 for none.</summary>
        public int Gvar = -1;
        public int Amount = 0;
        /// <summary>Item PID to give, or -1 for none.</summary>
        public int ItemPid = -1;
        public int ItemCount = 1;
        public int Xp = 0;
        public int Caps = 0;
    }

    /// <summary>The game's quest list (data\quests.txt) with its texts (quests.msg) and place names (map.msg).</summary>
    public sealed class QuestBook
    {
        public readonly List<Quest> Quests = new List<Quest>();
        public readonly SortedDictionary<int, string> Places = new SortedDictionary<int, string>();
        public DialogueDocument QuestTexts = DialogueDocument.CreateNew("QUESTS.MSG");
        public const string ListPath = "data/quests.txt", TextPath = "text/english/game/quests.msg", PlacePath = "text/english/game/map.msg", StagesPath = "data/quests.stages";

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
            byte[] stages = vfs.ReadFile(StagesPath);
            if (stages != null) book.ReadStages(Encoding.GetEncoding(28591).GetString(stages));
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

        /// <summary>Reads editor-only named stages from the sidecar file.</summary>
        public void ReadStages(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.TrimEnd('\r'); // Empty parts at the end count: a stage may have no name.
                if (line.Trim().Length == 0) continue;
                string[] parts = line.Split('\t');
                if (parts.Length < 3) continue;
                if (QuestNotes.Read(this, parts)) continue;
                if (!int.TryParse(parts[1].Trim(), out int value)) continue;
                Quest q = ByNoteKey(parts[0]);
                if (q == null) continue;
                if (q.Stages.Any(s => s.Value == value)) continue;
                string name = parts[2].Replace("\r", " ").Replace("\n", " ");
                string journal = parts.Length > 3 ? parts[3].Replace("\\n", "\n") : "";
                q.Stages.Add(new QuestStage { Value = value, Name = name, Journal = journal });
            }
        }

        /// <summary>Writes the editor-only named stages to the sidecar file.</summary>
        public string WriteStages()
        {
            var sb = new StringBuilder();
            foreach (Quest q in Quests)
                foreach (QuestStage st in q.Stages)
                {
                    string name = (st.Name ?? "").Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ');
                    string journal = (st.Journal ?? "").Replace("\n", "\\n").Replace('\t', ' ');
                    sb.Append(NoteKey(q)).Append('\t').Append(st.Value).Append('\t').Append(name).Append('\t').Append(journal).Append("\r\n");
                }
            foreach (Quest q in Quests) QuestNotes.Write(q, NoteKey(q), sb);
            return sb.ToString();
        }

        /// <summary>The variable names the quest in the notes. When two quests share one, the number of the text is added.</summary>
        internal string NoteKey(Quest q)
        {
            string key = q.Gvar.ToString(CultureInfo.InvariantCulture);
            return Quests.Count(o => o.Gvar == q.Gvar) > 1 ? key + "/" + q.DescriptionId.ToString(CultureInfo.InvariantCulture) : key;
        }

        internal Quest ByNoteKey(string key)
        {
            string[] parts = key.Trim().Split('/');
            if (!int.TryParse(parts[0], out int gvar)) return null;
            Quest same = parts.Length > 1 && int.TryParse(parts[1], out int text)
                ? Quests.FirstOrDefault(q => q.Gvar == gvar && q.DescriptionId == text) : null;
            return same ?? ByGvar(gvar);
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
            sb.Append("#\r\n# quests.txt (written by S.H.E.L.T.E.R.)\r\n#\r\n#   location, description, gvar_index, display_threshold, completed_threshold\r\n#\r\n\r\n");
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

        public List<string> Validate(GameNames names, ProtoDatabase protos = null)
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
                var values = new HashSet<int>();
                foreach (QuestStage st in q.Stages)
                {
                    if (st.Value <= q.Display || st.Value >= q.Completed) issues.Add(label + ": named stage " + st.Value + " must be between the shown and done stages.");
                    if (!values.Add(st.Value)) issues.Add(label + ": two named stages use value " + st.Value + ".");
                }
                foreach (QuestReward r in q.Rewards)
                {
                    if (r.Xp < 0 || r.Caps < 0) issues.Add(label + ": a reward has a negative amount.");
                    if (names != null && names.Globals.Count > 0 && r.Gvar >= names.Globals.Count)
                        issues.Add(label + ": reward global variable " + r.Gvar + " does not exist.");
                    if (r.ItemPid < 0) continue;
                    if (r.ItemCount < 1) issues.Add(label + ": reward item " + r.ItemPid + " has a count below 1.");
                    else if (protos != null && !QuestInsights.IsRealItem(protos, r.ItemPid))
                        issues.Add(label + ": reward item " + r.ItemPid + " is not an item in the game data.");
                }
            }
            return issues;
        }
    }
}
