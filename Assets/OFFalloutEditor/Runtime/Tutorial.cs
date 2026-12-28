using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// How the tutorial knows that a step is done. It compares a number of the editor now with the one when the step began, so the
    /// user can also do the step in another way than the text says.
    /// </summary>
    public enum StepRule { Read, On, AtLeast, Up, Change }

    public sealed class TutorialStep
    {
        /// <summary>Why: what the step is for. Show: what "Show me" opens. Key: the number that is watched.</summary>
        public readonly string Title, Why, Show, Key;
        public readonly StepRule Rule;
        public readonly int Count;
        /// <summary>Every click of the step, in order. Names of buttons, tabs and fields stand between stars.</summary>
        public string[] How { get; private set; } = new string[0];

        public TutorialStep(string title, string why, string show, string key = "", StepRule rule = StepRule.Read, int count = 1)
        {
            Title = title; Why = why; Show = show; Key = key; Rule = rule; Count = count;
        }

        public TutorialStep Do(params string[] how) { How = how; return this; }

        /// <summary>The names between stars in bold.</summary>
        public static string Rich(string line, string colour)
        {
            string[] parts = line.Split('*');
            return string.Concat(parts.Select((p, i) => i % 2 == 1 ? "<b><color=#" + colour + ">" + p + "</color></b>" : p));
        }
    }

    public sealed class TutorialLesson
    {
        /// <summary>Help: the help page with more about it.</summary>
        public readonly string Id, Title, About, Help;
        public readonly TutorialStep[] Steps;

        public TutorialLesson(string id, string title, string about, string help, params TutorialStep[] steps)
        {
            Id = id; Title = title; About = about; Help = help; Steps = steps;
        }
    }

    /// <summary>One lesson while the user goes through it.</summary>
    public sealed class TutorialRun
    {
        /// <summary>A number the editor cannot tell yet, for example how many quests there are before the list is read.</summary>
        public const int Unknown = -1;
        /// <summary>Changes when another map or dialogue is opened: numbers of the old one say nothing about it.</summary>
        public const string MapKey = "map";
        /// <summary>These count what happened, on any map. Opening a map is one of them, so another map never starts them again.</summary>
        private static readonly string[] Events = { "made", "tested", "undone", "moved", "caves", "copied", "linked", "contents", "stamped", "sceneries", "labels", "tabbed", "reopened", "found", "worldopened", "models" };
        /// <summary>Things on the map that also count when they are made before their step comes.</summary>
        private static readonly string[] Early = { "walls", "doors", "people", "start", "exits", "ladders" };

        public readonly TutorialLesson Lesson;
        public int At { get; private set; }
        private readonly int[] before;
        private readonly bool[] done;
        private int map;
        private bool started, wentBack, wait;

        public TutorialRun(TutorialLesson lesson)
        {
            Lesson = lesson;
            before = Enumerable.Repeat(Unknown, lesson.Steps.Length).ToArray();
            done = new bool[lesson.Steps.Length];
        }

        public bool Ended { get { return At >= Lesson.Steps.Length; } }
        public TutorialStep Step { get { return Ended ? null : Lesson.Steps[At]; } }
        public bool IsDone(int step) { return done[step]; }
        public int DoneCount { get { return done.Count(d => d); } }

        /// <summary>The user goes on. A step that only explains is done then; another one is skipped.</summary>
        public void Next()
        {
            if (Ended) return;
            if (Step.Rule == StepRule.Read) done[At] = true;
            Forward();
        }

        private void Forward()
        {
            do At++; while (!Ended && done[At]);
            Begin(false);
        }

        public void Back() { GoTo(At - 1); }

        /// <summary>To any step. One that is done already stays on screen until Next.</summary>
        public void GoTo(int step)
        {
            if (step < 0 || step >= Lesson.Steps.Length || step == At) return;
            At = step;
            Begin(true);
        }

        private void Begin(bool back)
        {
            wentBack = back;
            wait = false;
            if (!Ended && !CountsEarly(At)) before[At] = Unknown;
        }

        private bool CountsEarly(int i)
        {
            TutorialStep s = Lesson.Steps[i];
            return Early.Contains(s.Key) && (s.Rule == StepRule.Up || s.Rule == StepRule.Change);
        }

        public static bool IsEvent(string key) { return key.StartsWith("edit:") || Events.Contains(key); }

        /// <summary>Goes on while steps are done. Returns true when the step changed.</summary>
        public bool Update(Func<string, int> look)
        {
            int was = At, mapNow = look(MapKey);
            if (!started || mapNow != map)
            {
                for (int i = 0; i < before.Length; i++) if (!IsEvent(Lesson.Steps[i].Key)) before[i] = Unknown;
                // What was made on the old map is not on this one.
                for (int i = At + 1; i < done.Length; i++) if (CountsEarly(i)) done[i] = false;
                map = mapNow;
                started = true;
            }
            for (int i = At + 1; i < done.Length; i++) if (CountsEarly(i) && !done[i]) done[i] = Look(i, look(Lesson.Steps[i].Key));
            while (!Ended && Step.Rule != StepRule.Read)
            {
                int now = look(Step.Key);
                // The user came back to read a step that is done: it stays until Next.
                if (wentBack) { wait = done[At] || now != Unknown && Done(Step, now, now); wentBack = false; }
                if (wait || !Look(At, now)) break;
                done[At] = true;
                Forward();
            }
            return At != was;
        }

        private bool Look(int i, int now)
        {
            if (before[i] == Unknown) before[i] = now;
            return now != Unknown && Done(Lesson.Steps[i], before[i], now);
        }

        public static bool Done(TutorialStep s, int before, int now)
        {
            switch (s.Rule)
            {
                case StepRule.On: return now > 0;
                case StepRule.AtLeast: return now >= s.Count;
                case StepRule.Up: return now >= before + s.Count;
                case StepRule.Change: return now != before;
                default: return false;
            }
        }
    }

    /// <summary>The lessons the user finished, as one line of text.</summary>
    public static class TutorialProgress
    {
        public static bool Has(string line, string id) { return (line ?? "").Split(',').Contains(id); }
        public static string With(string line, string id) { return Has(line, id) ? line : string.IsNullOrEmpty(line) ? id : line + "," + id; }

        /// <summary>The first lesson that is not finished, or null.</summary>
        public static TutorialLesson Next(string line) { return TutorialLessons.All.FirstOrDefault(l => !Has(line, l.Id)); }
    }
}
