using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>One picture to add to the game: its new name, what it is, and the sprite it works like.</summary>
    public sealed class NewPicture
    {
        public string Name = "", Kind = Tileset.Wall, Like = "", Source = "";
        public byte[] Frm;
        public const string Door = "door";
    }

    /// <summary>
    /// Adds pictures to the game as new walls, doors and tiles. New lines only go at the end of the lists, so every number maps
    /// already use stays the same. The art and prototypes are written first and the lists last: a write that stops half way
    /// leaves the game as it was.
    /// </summary>
    public static class ArtImport
    {
        private static string ArtFolder(string kind) { return kind == Tileset.Tile ? "tiles" : kind == Tileset.Wall ? "walls" : "scenery"; }
        private static int TypeOf(string kind) { return kind == Tileset.Wall ? (int)ObjectType.Wall : (int)ObjectType.Scenery; }

        /// <summary>A name the game accepts: up to 8 plain letters and digits.</summary>
        public static string CleanName(string name)
        {
            string s = new string((name ?? "").ToLowerInvariant().Where(c => (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_').ToArray());
            return s.Length > 8 ? s.Substring(0, 8) : s;
        }

        /// <summary>How many more pictures of a kind the art list can take: map files keep 12 bits for the number.</summary>
        public static int Room(GameFileSystem fs, string kind)
        {
            string f = ArtFolder(kind);
            return Math.Max(0, MapConstants.ArtLimit - ProtoDatabase.SplitLines(fs.ReadFile("art/" + f + "/" + f + ".lst")).Length);
        }

        /// <summary>Everything that would go wrong, before anything is written.</summary>
        public static List<string> Problems(GameFileSystem fs, ArtNames names, IList<NewPicture> pictures)
        {
            var list = new List<string>();
            foreach (NewPicture p in pictures)
            {
                string folder = "art/" + ArtFolder(p.Kind) + "/", label = p.Name.Length > 0 ? p.Name : p.Source;
                if (p.Name.Length == 0 || CleanName(p.Name) != p.Name) list.Add(label + ": the name must be 1 to 8 small letters or digits.");
                else if (fs.FileExists(folder + p.Name + ".frm")) list.Add(p.Name + ": the game already has a picture with this name.");
                else if (pictures.Count(q => ArtFolder(q.Kind) == ArtFolder(p.Kind) && q.Name == p.Name) > 1) list.Add(p.Name + ": two of the new pictures have this name.");
                string bad = FrmPicture.Problem(p.Frm, p.Kind == Tileset.Tile, out _, out _);
                if (bad != null) list.Add(label + ": " + bad);
                if (p.Kind != Tileset.Tile && LikeProto(names, p) == null) list.Add(label + ": choose the " + (p.Kind == NewPicture.Door ? "door" : "wall") + " it works like.");
            }
            foreach (var g in pictures.GroupBy(p => ArtFolder(p.Kind)))
            {
                string kind = g.First().Kind;
                int room = Room(fs, kind);
                if (g.Count() > room) list.Add("The game has room for " + room + " more " + g.Key + " and you are adding " + g.Count() + ". Map files cannot use more than " + MapConstants.ArtLimit + ".");
            }
            return list.Distinct().ToList();
        }

        private static ProtoInfo LikeProto(ArtNames names, NewPicture p)
        {
            return names.Building.TryGetValue(p.Like ?? "", out ProtoInfo like) && PidUtil.TypeOf(like.Pid) == TypeOf(p.Kind) ? like : null;
        }

        /// <summary>Writes the pictures into the data folder of the game. Returns the files written, lists included.</summary>
        public static List<string> Write(GameFileSystem fs, ArtNames names, IList<NewPicture> pictures)
        {
            List<string> problems = Problems(fs, names, pictures);
            if (problems.Count > 0) throw new InvalidOperationException(string.Join("\n", problems));
            var lists = new Dictionary<string, List<string>>();
            List<string> Lines(string list)
            {
                if (lists.TryGetValue(list, out List<string> l)) return l;
                byte[] now = fs.ReadFile(list);
                if (now == null) throw new FileNotFoundException("The game has no " + list + ".");
                return lists[list] = ProtoDatabase.SplitLines(now).ToList();
            }
            var files = new Dictionary<string, byte[]>();
            foreach (NewPicture p in pictures)
            {
                string f = ArtFolder(p.Kind);
                List<string> art = Lines("art/" + f + "/" + f + ".lst");
                files["art/" + f + "/" + p.Name + ".frm"] = p.Frm;
                art.Add(p.Name + ".frm");
                if (p.Kind == Tileset.Tile) continue;
                // The prototype is a copy of the sprite it works like: what it blocks, its material and which side turns see-through.
                List<string> protos = Lines("proto/" + f + "/" + f + ".lst");
                byte[] pro = (byte[])fs.ReadFile("proto/" + f + "/" + LikeProto(names, p).FileName).Clone();
                int line = protos.Count + 1, type = TypeOf(p.Kind) << 24;
                string file = GameList.FreeProtoName(fs, f, protos, line);
                FrmPicture.Be(pro, 0, type | line, 4);
                FrmPicture.Be(pro, 8, type | (art.Count - 1), 4);
                files["proto/" + f + "/" + file] = pro;
                protos.Add(file);
            }
            fs.NeedVisible(files.Keys.Concat(lists.Keys).ToArray());
            var written = new List<string>();
            foreach (var file in files) { GameList.Write(fs, file.Key, file.Value, false, false); written.Add(file.Key); }
            // Art lists before prototype lists: art nobody uses does no harm, a prototype without art does.
            foreach (var list in lists.OrderBy(l => l.Key, StringComparer.Ordinal))
            {
                GameList.Append(fs, list.Key, list.Value.Skip(ProtoDatabase.SplitLines(fs.ReadFile(list.Key)).Length).ToList());
                written.Add(list.Key);
            }
            return written;
        }
    }
}
