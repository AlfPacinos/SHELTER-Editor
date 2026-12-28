using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Where the pictures of a move come from.</summary>
    public enum MoveSource { Yours, Made, Borrowed, Missing, NotNeeded }

    /// <summary>All moves of a character, ready to be shown and written: the user's, the borrowed and the made ones.</summary>
    public sealed class CharacterSet
    {
        public sealed class Move
        {
            public MoveSource Source;
            /// <summary>Null when it is missing, not needed or wrong.</summary>
            public FrmAnimation Placed;
            public string Problem = "";
            /// <summary>Files of a ready set. They are copied as they are.</summary>
            public Dictionary<string, byte[]> Ready;
        }

        public readonly Dictionary<string, Move> Moves = new Dictionary<string, Move>();
        private readonly CharacterProject project;
        private readonly Func<string, FrmAnimation> borrow;

        /// <summary>"pictures" gives a decoded PNG by its id, "borrow" a placed move of the critter that lends its pictures.</summary>
        public CharacterSet(CharacterProject project, SpriteSheet cutter, Func<string, SheetPicture> pictures, Func<string, FrmAnimation> borrow)
        {
            this.project = project;
            this.borrow = borrow;
            foreach (CharacterFile f in project.Files.Where(f => project.Model.Made.Contains(f.Name.Substring(0, 2))))
            {
                FrmAnimation made = FrmAnimation.Read(project.Bytes(f.Picture));
                Moves[f.Name.Substring(0, 2)] = new Move { Placed = made, Problem = made == null ? "its picture is damaged. Make the moves again." : "" };
            }
            foreach (var g in project.Files.Where(f => !Moves.ContainsKey(f.Name.Substring(0, 2))).ToList().GroupBy(f => f.Name.Substring(0, 2)))
                Moves[g.Key] = new Move { Ready = g.GroupBy(f => f.Name).ToDictionary(f => f.Key, f => project.Bytes(f.First().Picture)) };
            foreach (var m in Moves.Where(m => m.Value.Ready != null).ToList())
            {
                m.Value.Placed = CritterPlace.Placed(m.Key, ReadReady);
                if (m.Value.Placed == null) m.Value.Problem = "the FRM file is damaged.";
            }
            foreach (CharacterSheet s in project.Sheets)
                Moves[s.Code] = new Move { Placed = cutter.Cut(s, pictures(s.Picture), out string problem), Problem = problem };
            // Falls before what is made of them.
            foreach (CritterMove m in CritterCodes.All.OrderBy(m => m.Code == "aa" ? 0 : m.Code[0] == 'b' ? 1 : 2)) if (!Moves.ContainsKey(m.Code)) Moves[m.Code] = Fill(m);
            foreach (Move m in Moves.Values.Where(m => m.Placed != null && SizeOf(m.Placed) > SpriteSheet.MaxFile))
                m.Problem = "it is " + SizeOf(m.Placed) / 1024 + " KB. The game cannot load much more than " + SpriteSheet.MaxFile / 1024 + " KB for one move: use fewer frames or a smaller scale.";
        }

        public FrmAnimation Find(string code) { return Moves.TryGetValue(code, out Move m) ? m.Placed : null; }

        private FrmAnimation ReadReady(string code)
        {
            return CritterPlace.ReadFile(ext => Moves.TryGetValue(code, out Move m) && m.Ready != null && m.Ready.TryGetValue(code + ext, out byte[] b) ? b : null);
        }

        private Move Fill(CritterMove m)
        {
            if (project.Borrowed.Contains(m.Code) && project.BorrowFrom.Length > 0)
            {
                FrmAnimation theirs = borrow(m.Code);
                if (theirs != null) return new Move { Source = MoveSource.Borrowed, Placed = theirs };
            }
            if (m.Needed || CharacterFill.FollowsFrom(m.Code, c => Find(c) != null))
            {
                FrmAnimation made = CharacterFill.Make(m.Code, Find);
                return new Move { Source = made != null ? MoveSource.Made : MoveSource.Missing, Placed = made };
            }
            return new Move { Source = MoveSource.NotNeeded };
        }

        public static int SizeOf(FrmAnimation a)
        {
            return 62 + Enumerable.Range(0, 6).Where(d => d == 0 || a.Dirs[d] != a.Dirs[d - 1]).Sum(d => a.Dirs[d].Sum(f => 12 + f.Width * f.Height));
        }

        /// <summary>Weapons the character has pictures for, and what is missing of each. A half set would make it vanish in a fight.</summary>
        public IEnumerable<string> WeaponGaps()
        {
            foreach (var g in CritterCodes.All.Where(m => CritterCodes.IsWeapon(m.Code)).GroupBy(m => m.Group))
            {
                List<CritterMove> gone = g.Where(m => Find(m.Code) == null).ToList();
                if (gone.Count > 0 && gone.Count < g.Count()) yield return g.Key + ": " + string.Join(", ", gone.Select(m => m.Name.ToLowerInvariant() + " (" + m.Code.ToUpperInvariant() + ")"));
            }
        }

        public bool HasWeapon { get { return CritterCodes.All.Any(m => CritterCodes.IsWeapon(m.Code) && m.Code[1] == 'a' && Find(m.Code) != null); } }

        /// <summary>Everything that stops it from going into the game.</summary>
        public List<string> Problems()
        {
            var list = new List<string>();
            foreach (var m in Moves.Where(m => m.Value.Problem.Length > 0)) list.Add(CritterCodes.Find(m.Key).Name + ": " + m.Value.Problem);
            if (Find("aa") == null && Moves["aa"].Problem.Length == 0) list.Add("Stand is missing. Everything else can be made from it.");
            // Ready sets come from other people and may lack a weapon move the game's critters lack too.
            list.AddRange(WeaponGaps().Where(g => project.Sheets.Select(s => s.Code).Concat(project.Model.Made)
                .Any(c => CritterCodes.IsWeapon(c) && g.StartsWith(CritterCodes.Find(c).Group))).Select(g => g + " still missing. A weapon needs all of its moves."));
            return list;
        }

        /// <summary>The files for the art folder, by what follows the art name: "aa.frm".</summary>
        public Dictionary<string, byte[]> Files()
        {
            var files = new Dictionary<string, byte[]>();
            foreach (var m in Moves.Where(m => m.Value.Placed != null))
            {
                if (m.Value.Ready != null) foreach (var f in m.Value.Ready) files[f.Key] = f.Value;
                else files[m.Key + ".frm"] = CritterPlace.ToFile(m.Key, m.Value.Placed, Find).Write();
            }
            return files;
        }
    }
}
