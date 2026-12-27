using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>A quest shape that the author saved for reuse: text, stages, objectives and rewards.</summary>
    [Serializable]
    public sealed class QuestTemplate
    {
        public string Name = "";
        public string Description = "";
        public int Display = 1;
        public int Completed = 2;
        public int Failed = -1;
        public List<QuestStage> Stages = new List<QuestStage>();
        public List<QuestObjective> Objectives = new List<QuestObjective>();
        public List<QuestReward> Rewards = new List<QuestReward>();

        public static QuestTemplate FromQuest(string name, Quest q)
        {
            var t = new QuestTemplate { Name = (name ?? "").Trim() };
            if (q == null) return t;
            t.Description = q.Description ?? "";
            t.Display = q.Display;
            t.Completed = q.Completed;
            t.Failed = q.Failed;
            foreach (QuestStage s in q.Stages) t.Stages.Add(Copy(s));
            foreach (QuestObjective o in q.Objectives) t.Objectives.Add(Copy(o));
            foreach (QuestReward r in q.Rewards) t.Rewards.Add(Copy(r));
            return t;
        }

        /// <summary>Copies the template into a quest. The quest keeps its text id, variable, place and note.</summary>
        public void ApplyTo(Quest q)
        {
            if (q == null) return;
            q.Description = Description ?? "";
            q.Display = Display;
            q.Completed = Completed;
            q.Failed = Failed;
            q.Stages = Stages == null ? new List<QuestStage>() : Stages.Where(s => s != null).Select(Copy).ToList();
            q.Objectives = Objectives == null ? new List<QuestObjective>() : Objectives.Where(o => o != null).Select(Copy).ToList();
            q.Rewards = Rewards == null ? new List<QuestReward>() : Rewards.Where(r => r != null).Select(Copy).ToList();
        }

        private static QuestStage Copy(QuestStage s)
        {
            return new QuestStage { Value = s.Value, Name = s.Name ?? "", Journal = s.Journal ?? "" };
        }

        private static QuestObjective Copy(QuestObjective o)
        {
            return new QuestObjective { Text = o.Text ?? "", DoneAt = o.DoneAt };
        }

        private static QuestReward Copy(QuestReward r)
        {
            return new QuestReward { Text = r.Text ?? "", Gvar = r.Gvar, Amount = r.Amount, ItemPid = r.ItemPid,
                ItemCount = r.ItemCount, Xp = r.Xp, Caps = r.Caps };
        }
    }

    /// <summary>The user's quest templates in a JSON file under the editor's data folder.</summary>
    [Serializable]
    public sealed class QuestTemplateLibrary
    {
        public List<QuestTemplate> Templates = new List<QuestTemplate>();

        public static string DefaultPath
        {
            get { return Path.Combine(Application.persistentDataPath, "QuestTemplates", "templates.json"); }
        }

        public static QuestTemplateLibrary Load(string path = null)
        {
            string file = string.IsNullOrEmpty(path) ? DefaultPath : path;
            try
            {
                if (File.Exists(file))
                {
                    QuestTemplateLibrary lib = JsonUtility.FromJson<QuestTemplateLibrary>(File.ReadAllText(file, Encoding.UTF8));
                    if (lib != null && lib.Templates != null)
                    {
                        lib.Templates.RemoveAll(t => t == null);
                        return lib;
                    }
                }
            }
            catch (Exception ex) { Debug.LogWarning(ex.Message); }
            return new QuestTemplateLibrary();
        }

        public void Save(string path = null)
        {
            string file = string.IsNullOrEmpty(path) ? DefaultPath : path;
            SafeFile.Write(file, new UTF8Encoding(false).GetBytes(JsonUtility.ToJson(this, true)), false);
        }

        public QuestTemplate Find(string name)
        {
            string key = (name ?? "").Trim();
            return Templates.FirstOrDefault(t => string.Equals(t.Name, key, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Saves a quest as a template. A template with the same name is replaced.</summary>
        public void SaveFrom(string name, Quest q)
        {
            string key = (name ?? "").Trim();
            if (key.Length == 0) key = "Template";
            QuestTemplate made = QuestTemplate.FromQuest(key, q);
            int at = Templates.FindIndex(t => string.Equals(t.Name, key, StringComparison.OrdinalIgnoreCase));
            if (at >= 0) Templates[at] = made;
            else Templates.Add(made);
            Save();
        }

        public void Remove(string name)
        {
            QuestTemplate old = Find(name);
            if (old == null) return;
            Templates.Remove(old);
            Save();
        }
    }
}
