using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// What a move of the game is made of. Frames, speed and the frame where the blow lands are those of the game's own man, so
    /// sounds and hits come when the player expects them.
    /// </summary>
    public sealed class ModelRecipe
    {
        public enum Way { Loop, Once, Still, Aim, Lower, Shot, Burst, Draw, PutAway }

        public string Code = "", Clip = "";
        public int Frames = 1, Fps = 10, Action;
        /// <summary>The seconds of the clip, and the second that comes on the action frame; under 0 when it does not matter.</summary>
        public float From, To, Moment = -1;
        public Way How = Way.Once;
        /// <summary>The upper body of this clip, held on top of the legs.</summary>
        public string Arms = "";
        public float ArmsAt;
        /// <summary>The first or last frames glide from or into the stand of this weapon, or the end of another move.</summary>
        public string Before = "", After = "";
        /// <summary>The part of the move with something in the hand.</summary>
        public float HeldFrom, HeldTo = 1;
        public float Push;
        /// <summary>Longer steps: the game moves everybody 69 pixels in one walk, more than people really take.</summary>
        public float Swing = 1;

        public char Weapon { get { return CritterLetter(Code); } }

        private static char CritterLetter(string code) { return code.Length == 2 && ModelWeapon.Letters.IndexOf(code[0]) >= 0 ? code[0] : ' '; }

        private static readonly Dictionary<string, ModelRecipe> all = Make().ToDictionary(r => r.Code);
        public static IEnumerable<ModelRecipe> All { get { return all.Values; } }
        public static ModelRecipe Of(string code) { return all.TryGetValue(code, out ModelRecipe r) ? r : null; }

        /// <summary>The second of the clip for a frame. Around the moment that matters, the clip is stretched so it comes on time.</summary>
        public float Second(int frame)
        {
            if (Frames < 2 || How == Way.Once && frame == Frames - 1) return To;
            if (How == Way.Loop) return From + (To - From) * frame / Frames;
            if (Moment < 0 || Action <= 0 || Action >= Frames - 1) return From + (To - From) * frame / (Frames - 1);
            return frame <= Action ? From + (Moment - From) * frame / Action : Moment + (To - Moment) * (frame - Action) / (Frames - 1 - Action);
        }

        private const float LongStep = 1.5f;

        private static ModelRecipe R(string code, int frames, int fps, int action, string clip, float from, float to, float moment = -1, Way how = Way.Once)
        {
            return new ModelRecipe { Code = code, Frames = frames, Fps = fps, Action = action, Clip = clip, From = from, To = to, Moment = moment, How = how };
        }

        private static List<ModelRecipe> Make()
        {
            var l = new List<ModelRecipe>
            {
                R("aa", 12, 8, 0, "idle-a", 0, 3.1f, -1, Way.Loop),
                R("ab", 8, 10, 0, "walk", 0, 1.625f, -1, Way.Loop),
                R("at", 10, 20, 0, "jog", 0, 1.2f, -1, Way.Loop),
                R("ae", 8, 8, 7, "climb-ladder", 0, 1.8f),
                R("ak", 9, 8, 4, "pick-up", 0.1f, 1.75f, 0.85f),
                R("al", 11, 8, 8, "interact", 0.2f, 2.1f, 1.1f),
                R("an", 8, 10, 1, "dodge-back", 0, 0.8f),
                R("ao", 6, 10, 0, "hit-chest", 0, 0.4f),
                R("ap", 6, 10, 0, "idle-a", 0, 0.5f),
                R("aq", 11, 10, 3, "punch-cross", 0.05f, 1.1f, 0.42f),
                R("ar", 17, 10, 6, "kick-front", 0, 1.25f, 0.5f),
                R("as", 12, 10, 4, "overhandthrow", 0, 1.2f, 0.52f),
                R("ba", 10, 8, 0, "death-b", 0.12f, 1.55f),
                R("bb", 6, 8, 0, "death-a", 1.75f, 4.1f),
                R("bo", 4, 8, 0, "death-b", 1.55f, 1.55f, -1, Way.Still),
                R("bp", 4, 8, 0, "death-a", 4.1f, 4.1f, -1, Way.Still),
                R("ra", 1, 10, 0, "death-b", 1.55f, 1.55f, -1, Way.Still),
                R("rb", 1, 10, 0, "death-a", 4.1f, 4.1f, -1, Way.Still),
                R("ro", 1, 10, 0, "death-b", 1.55f, 1.55f, -1, Way.Still),
                R("rp", 1, 10, 0, "death-a", 4.1f, 4.1f, -1, Way.Still),
                R("cj", 17, 8, 0, "laytoidle", 0, 1.5f),
                R("ch", 11, 8, 0, "death-a", 4.1f, 1.2f)
            };
            l.Find(r => r.Code == "ap").Push = 1;
            l.Find(r => r.Code == "cj").Before = "ba";
            l.Find(r => r.Code == "ch").Before = "bb";
            foreach (string code in new[] { "ae", "ak", "al", "an", "ao", "ap", "aq", "ar", "as", "ch", "cj" }) l.Find(r => r.Code == code).After = "aa";
            foreach (string code in new[] { "ak", "al", "an", "ao", "aq", "ar", "as", "ba", "bb" }) l.Find(r => r.Code == code).Before = "aa";
            l.Find(r => r.Code == "ab").Swing = LongStep;
            l.Find(r => r.Code == "at").Swing = 1.15f;
            Close(l);
            Guns(l);
            return l;
        }

        private static void Close(List<ModelRecipe> l)
        {
            string[] stand = { "one-hand-weapon-idle", "one-hand-weapon-idle", "two-handed-overhead-slam", "polearm-idle" };
            int[,] count = { { 12, 5, 5, 9 }, { 12, 9, 8, 8 }, { 18, 11, 12, 8 }, { 12, 10, 9, 11 } };
            int[] dodge = { 4, 2, 2, 2 };
            for (int w = 0; w < 4; w++)
            {
                string c = ModelWeapon.Letters[w].ToString();
                ModelRecipe a = w == 2 ? R("fa", count[w, 0], 8, 0, "idle-a", 0, 3.1f, -1, Way.Loop) : R(c + "a", count[w, 0], 8, 0, stand[w], 0, w == 3 ? 2.6f
                    : 2.58f, -1, Way.Loop);
                if (w == 2) a.Arms = stand[w];
                l.Add(a);
                l.Add(R(c + "b", 8, 10, 0, "walk", 0, 1.625f, -1, Way.Loop));
                l.Last().Arms = stand[w];
                l.Last().Swing = LongStep;
                l.Add(R(c + "c", count[w, 1], 8, 0, "", 0, 0, -1, Way.Draw));
                l.Last().HeldFrom = 0.4f;
                l.Add(R(c + "d", count[w, 2], 8, 0, "", 0, 0, -1, Way.PutAway));
                l.Last().HeldTo = 0.6f;
                l.Add(R(c + "e", count[w, 3], 10, dodge[w], "dodge-back", 0, 0.8f));
            }
            l.Add(R("df", 10, 10, 5, "dagger-stab", 0, 1.35f, 0.6f));
            l.Add(R("dg", 12, 10, 5, "one-hand-slash-combo", 0, 0.9f, 0.4f));
            l.Add(R("dm", 12, 10, 4, "knife-throw", 0, 1.2f, 0.5f));
            l.Add(R("ef", 10, 10, 4, "dagger-stab", 0, 1.35f, 0.6f));
            l.Add(R("eg", 12, 10, 7, "sword-attack", 0, 1.7f, 0.8f));
            l.Add(R("ff", 9, 10, 3, "two-handed-horizontal-swing", 0, 1.5f, 0.7f));
            l.Add(R("fg", 15, 10, 6, "two-handed-overhead-slam", 0, 1.75f, 0.85f));
            l.Add(R("gf", 9, 10, 3, "spear-thrust", 0, 1.2f, 0.45f));
            l.Add(R("gm", 15, 10, 8, "spear-throw", 0, 1.3f, 0.55f));
            foreach (ModelRecipe r in l.Where(r => r.Weapon != ' ' && r.How == Way.Once))
            {
                r.Before = r.After = r.Code[0] + "a";
                if (r.Code[1] == 'm') { r.HeldTo = r.Action / (r.Frames - 1f); r.After = "aa"; }
            }
        }

        private static void Guns(List<ModelRecipe> l)
        {
            // Stand, take out, put away, dodge, aim, lower, one shot, burst, long fire. 0: the game has no such move.
            int[,] count = { { 9, 6, 10, 9, 4, 3, 5, 0, 0 }, { 16, 6, 10, 9, 4, 4, 5, 9, 0 }, { 15, 9, 9, 8, 5, 6, 4, 8, 0 }, { 11, 12, 12, 9, 5, 6,
                4, 7, 4 }, { 9, 7, 7, 7, 4, 4, 0, 12, 0 }, { 10, 11, 11, 8, 5, 6, 7, 0, 0 } };
            int[] dodge = { 1, 1, 2, 2, 1, 2 };
            for (int w = 0; w < 6; w++)
            {
                string c = ModelWeapon.Letters[w + 4].ToString();
                void Add(int column, char code, Way how, int fps, int action, string clip, float from, float to)
                {
                    if (count[w, column] > 0) l.Add(R(c + code, count[w, column], fps, action, clip, from, to, -1, how));
                }
                Add(0, 'a', Way.Loop, 8, 0, "rifle-idle", 0, 1.9f);
                l.Add(R(c + "b", 8, 10, 0, "walk", 0, 1.625f, -1, Way.Loop));
                l.Last().Swing = LongStep;
                Add(1, 'c', Way.Draw, 8, 0, "", 0, 0);
                l.Last().HeldFrom = 0.35f;
                Add(2, 'd', Way.PutAway, 8, 0, "", 0, 0);
                l.Last().HeldTo = 0.65f;
                Add(3, 'e', Way.Once, 10, dodge[w], "dodge-back", 0, 0.8f);
                Add(4, 'h', Way.Aim, 10, 0, "rifle-idle", 0, 0);
                Add(5, 'i', Way.Lower, 10, 0, "rifle-idle", 0, 0);
                Add(6, 'j', Way.Shot, 10, w == 5 ? 3 : w < 2 ? 1 : 0, "rifle-idle", 0, 0);
                Add(7, 'k', Way.Burst, 10, w == 1 ? 1 : 0, "rifle-idle", 0, 0);
                Add(8, 'l', Way.Burst, 10, 0, "rifle-idle", 0, 0);
            }
        }
    }
}
