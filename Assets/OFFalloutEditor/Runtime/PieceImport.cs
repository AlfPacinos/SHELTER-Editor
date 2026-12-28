using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Brings walls, scenery, doors, containers and floor tiles of another game into the open one. A number means another thing in every
    /// game, so each piece is first looked for by its picture. Only what the open game does not have is copied, under new numbers.
    /// </summary>
    public sealed partial class PieceImport
    {
        /// <summary>A game with everything needed to read its pieces.</summary>
        public sealed class Side
        {
            public readonly GameFileSystem Fs;
            public readonly ProtoDatabase Db;
            public readonly GameArt Art;
            public readonly PictureIndex Pictures;
            public Side(GameFileSystem fs, ProtoDatabase db, GameArt art) { Fs = fs; Db = db; Art = art; Pictures = new PictureIndex(fs, art); }
        }

        public sealed class NewArt { public string Folder, Name, From; public byte[] Frm; public int Number; }
        public sealed class NewProto { public int From, Pid; public string File; public byte[] Raw; public string Name, Description; }

        public sealed class Plan
        {
            /// <summary>From the numbers of the other game to those of the open one.</summary>
            public readonly Dictionary<int, int> Pids = new Dictionary<int, int>(), Tiles = new Dictionary<int, int>();
            public readonly List<NewArt> Art = new List<NewArt>();
            public readonly List<NewProto> Protos = new List<NewProto>();
            /// <summary>Why a piece cannot come along, by its number in the other game.</summary>
            public readonly Dictionary<int, string> Refused = new Dictionary<int, string>();
            /// <summary>Tiles that became the closest one of the open game.</summary>
            public readonly List<int> Nearest = new List<int>();
            public int NewTiles { get { return Art.Count(a => a.Folder == "tiles"); } }
            public bool Empty { get { return Art.Count == 0 && Protos.Count == 0; } }
        }

        private const int FidAt = 8, FlagsAt = 0x14, ActionsAt = 0x18, SidAt = 0x1C, KindAt = 0x20, InventoryAt = 0x34;
        /// <summary>What makes two pieces with one picture behave alike: lying flat, blocking, see-through, light and shots.</summary>
        private const uint SameFlags = 0x8 | 0x10 | 0x800 | 0xFC000 | 0x10000000 | 0x20000000 | 0x80000000;

        public readonly Side From, To;
        private Dictionary<(int type, int art), List<ProtoInfo>> byArt;

        public PieceImport(Side from, Side to) { From = from; To = to; }

        private static string FolderOf(int type)
        {
            return type == (int)ObjectType.Item ? "items" : type == (int)ObjectType.Scenery ? "scenery" : type == (int)ObjectType.Wall ? "walls" : null;
        }

        /// <summary>Why a kind of piece cannot be brought over; null when it can.</summary>
        public static string WhyNot(ProtoInfo p)
        {
            int type = PidUtil.TypeOf(p.Pid);
            if (type == (int)ObjectType.Wall || type == (int)ObjectType.Scenery) return null;
            if (type == (int)ObjectType.Item) return p.Subtype == 1 ? null : "Of the items, only containers can come along: the numbers inside the others mean other things here.";
            return type == (int)ObjectType.Critter ? "Critters stay behind." : "This is part of every game.";
        }

        /// <summary>What would happen; nothing is written. Tiles are taken in the order given, so the most important ones go first.</summary>
        public Plan Make(IEnumerable<int> pids, IEnumerable<int> tiles, bool addTiles)
        {
            var plan = new Plan();
            var next = new Dictionary<string, int>();
            foreach (int pid in pids.Distinct()) Add(plan, pid, next);
            List<int> all = tiles.Where(t => t > MapConstants.NoTile).Distinct().ToList();
            foreach (int t in all) AddTile(plan, t, addTiles, next);
            return plan;
        }

        /// <summary>How many more pictures a list can take.</summary>
        public int Room(string folder) { return Math.Max(0, MapConstants.ArtLimit - To.Pictures.Names(folder).Length); }

        private void Add(Plan plan, int pid, Dictionary<string, int> next)
        {
            // Blockers, exit grids and the like are the same in every game.
            if (PidUtil.TypeOf(pid) == (int)ObjectType.Misc) { if (To.Db.TryGet(pid, out _)) plan.Pids[pid] = pid; else plan.Refused[pid] = "The open game does not have it."; return; }
            if (!From.Db.TryGet(pid, out ProtoInfo p)) { plan.Refused[pid] = "The other game does not have it."; return; }
            string why = WhyNot(p);
            if (why != null) { plan.Refused[pid] = why; return; }
            int type = PidUtil.TypeOf(pid);
            // An item lies on the ground with a picture of the items.
            string folder = FolderOf(type);
            byte[] frm = From.Pictures.File(folder, p.Fid & 0x0FFF), raw = RawOf(From, p);
            if (frm == null || raw == null || raw.Length < 0x24) { plan.Refused[pid] = "Its picture is missing in the other game."; return; }
            string sign = PictureIndex.Sign(frm);
            int art = To.Pictures.Find(folder, sign);
            if (art >= 0)
            {
                ProtoInfo same = Same(type, art, raw);
                if (same != null) { plan.Pids[pid] = same.Pid; return; }
            }
            else art = TakeArt(plan, folder, From.Pictures.Names(folder)[p.Fid & 0x0FFF], frm, sign, next);
            if (art < 0) { plan.Refused[pid] = "The game has no room for more pictures of " + folder + "."; return; }
            NewProto made = Copy(plan, p, raw, type, art, next);
            if (made == null) { plan.Refused[pid] = "The open game has nothing of this kind to copy from."; return; }
            plan.Protos.Add(made);
            plan.Pids[pid] = made.Pid;
        }

        private static byte[] RawOf(Side side, ProtoInfo p)
        {
            string folder = FolderOf(PidUtil.TypeOf(p.Pid));
            return folder == null ? null : side.Fs.ReadFile("proto/" + folder + "/" + p.FileName);
        }

        private static uint Word(byte[] b, int at) { return at + 4 > b.Length ? 0u : (uint)(b[at] << 24 | b[at + 1] << 16 | b[at + 2] << 8 | b[at + 3]); }

        /// <summary>A piece of the open game with this picture that behaves the same and brings no script.</summary>
        private ProtoInfo Same(int type, int art, byte[] raw)
        {
            if (byArt == null)
                byArt = To.Db.Catalog.Where(p => FolderOf(PidUtil.TypeOf(p.Pid)) != null)
                    .GroupBy(p => (PidUtil.TypeOf(p.Pid), p.Fid & 0x0FFF)).ToDictionary(g => g.Key, g => g.ToList());
            // The same picture can stand on several lines of the list.
            if (!byArt.TryGetValue((type, art), out List<ProtoInfo> list)) return null;
            foreach (ProtoInfo p in list.Where(p => p.Sid == -1))
            {
                byte[] other = RawOf(To, p);
                if (other == null || other.Length < 0x24 || ((Word(other, FlagsAt) ^ Word(raw, FlagsAt)) & SameFlags) != 0) continue;
                if (type == (int)ObjectType.Wall ? Word(other, ActionsAt) == Word(raw, ActionsAt) : Word(other, KindAt) == Word(raw, KindAt)) return p;
            }
            return null;
        }

        private int TakeArt(Plan plan, string folder, string name, byte[] frm, string sign, Dictionary<string, int> next)
        {
            NewArt known = plan.Art.FirstOrDefault(a => a.Folder == folder && a.From == sign);
            if (known != null) return known.Number;
            string key = "art/" + folder;
            int number = next.TryGetValue(key, out int n) ? n : To.Pictures.Names(folder).Length;
            if (number >= MapConstants.ArtLimit) return -1;
            next[key] = number + 1;
            plan.Art.Add(new NewArt { Folder = folder, Name = FreeName(plan, folder, name), Frm = frm, From = sign, Number = number });
            return number;
        }

        /// <summary>The name it had, or one near it when the open game uses that for another picture.</summary>
        private string FreeName(Plan plan, string folder, string name)
        {
            string stem = ArtImport.CleanName(name.EndsWith(".frm", StringComparison.Ordinal) ? name.Substring(0, name.Length - 4) : name);
            if (stem.Length == 0) stem = "new";
            var used = new HashSet<string>(To.Pictures.Names(folder));
            bool Taken(string s) { return used.Contains(s + ".frm") || To.Fs.FileExists("art/" + folder + "/" + s + ".frm") || plan.Art.Any(a => a.Folder == folder
                && a.Name == s); }
            string now = stem;
            for (int i = 1; Taken(now); i++)
            {
                string end = "_" + i;
                now = stem.Substring(0, Math.Min(stem.Length, 8 - end.Length)) + end;
            }
            return now;
        }

        private void AddTile(Plan plan, int tile, bool add, Dictionary<string, int> next)
        {
            byte[] frm = From.Pictures.File("tiles", tile);
            string sign = PictureIndex.Sign(frm);
            int there = sign == null ? MapConstants.NoTile : To.Pictures.Find("tiles", sign);
            if (there < 0 && add) there = TakeArt(plan, "tiles", From.Pictures.Names("tiles")[tile], frm, sign, next);
            if (there < 0)
            {
                float[] look = PictureIndex.Look(From.Art.GetTileFrame(tile), From.Art.PaletteArgb);
                there = look == null ? MapConstants.NoTile : To.Pictures.NearestTile(look);
                plan.Nearest.Add(tile);
            }
            plan.Tiles[tile] = there;
        }
    }
}
