using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    public sealed partial class PieceImport
    {
        /// <summary>The prototype for a piece under its new number. Its script stays behind: the number of a script means another one here.</summary>
        private NewProto Copy(Plan plan, ProtoInfo p, byte[] raw, int type, int art, Dictionary<string, int> next)
        {
            string folder = FolderOf(type), list = "proto/" + folder + "/" + folder + ".lst";
            byte[] made = (byte[])raw.Clone();
            // Where stairs and ladders lead is kept in another order in Fallout 1: take one of the open game, and only its looks from the other.
            int kind = (int)Word(raw, KindAt);
            if (type == (int)ObjectType.Scenery && kind >= 1 && kind <= 4 && From.Fs.IsFallout1 != To.Fs.IsFallout1)
            {
                ProtoInfo like = To.Db.Catalog.FirstOrDefault(o => PidUtil.TypeOf(o.Pid) == type && o.Subtype == kind);
                byte[] other = like == null ? null : RawOf(To, like);
                if (other == null) return null;
                made = (byte[])other.Clone();
                Array.Copy(raw, FidAt + 4, made, FidAt + 4, SidAt - FidAt - 4);
            }
            if (!next.TryGetValue(list, out int line))
            {
                byte[] now = To.Fs.ReadFile(list);
                if (now == null) return null;
                line = ProtoDatabase.SplitLines(now).Length;
            }
            next[list] = ++line;
            int pid = type << 24 | line;
            FrmPicture.Be(made, 0, pid, 4);
            FrmPicture.Be(made, FidAt, type << 24 | art, 4);
            FrmPicture.Be(made, SidAt, -1, 4);
            // The game shows a container with its picture on the ground when it has none for the inventory.
            if (type == (int)ObjectType.Item) FrmPicture.Be(made, InventoryAt, -1, 4);
            return new NewProto { From = p.Pid, Pid = pid, Raw = made, Name = Short(p.Name, ProtoWriter.LongestName),
                Description = Short(p.Description, ProtoWriter.LongestDescription) };
        }

        private static string Short(string text, int most)
        {
            string s = new string((text ?? "").Where(c => c >= ' ' && c < 256 && c != '{' && c != '}').ToArray());
            return s.Length > most ? s.Substring(0, most) : s;
        }

        private static string TextsOf(int type)
        {
            return "text/english/game/" + (type == (int)ObjectType.Item ? "pro_item" : type == (int)ObjectType.Scenery ? "pro_scen" : "pro_wall") + ".msg";
        }

        /// <summary>
        /// Writes a plan into the data folder of the open game. The files come first and the lists last, so a write that stops half way
        /// leaves the game as it was. Returns the files written.
        /// </summary>
        public List<string> Write(Plan plan)
        {
            var written = new List<string>();
            if (plan.Empty) return written;
            GameFileSystem fs = To.Fs;
            foreach (NewArt a in plan.Art) if (a.Number != To.Pictures.Names(a.Folder).Length + plan.Art
                .Where(b => b.Folder == a.Folder).ToList().IndexOf(a)) throw new InvalidOperationException("The art list changed.");
            var texts = new Dictionary<string, Dictionary<int, string>>();
            var lists = new Dictionary<string, List<string>>();
            void Line(string list, string text) { if (!lists.TryGetValue(list, out List<string> l)) lists[list] = l = new List<string>(); l.Add(text); }
            foreach (NewArt a in plan.Art) Line(PictureIndex.ListOf(a.Folder), a.Name + ".frm");
            foreach (IGrouping<int, NewProto> g in plan.Protos.GroupBy(p => PidUtil.TypeOf(p.Pid)))
            {
                string folder = FolderOf(g.Key), list = "proto/" + folder + "/" + folder + ".lst";
                string[] now = ProtoDatabase.SplitLines(fs.ReadFile(list));
                if (g.First().Pid != (g.Key << 24 | (now.Length + 1))) throw new InvalidOperationException("The list of " + folder + " changed since. Try again.");
                List<string> names = now.ToList();
                foreach (NewProto p in g)
                {
                    p.File = GameList.FreeProtoName(fs, folder, names, PidUtil.Low24(p.Pid));
                    names.Add(p.File);
                    Line(list, p.File);
                }
                SetTexts(g.Key, g.ToList(), texts);
            }
            fs.NeedVisible(plan.Art.Select(a => "art/" + a.Folder + "/" + a.Name + ".frm").Concat(plan.Protos.Select(FileOf)).Concat(texts.Keys)
                .Concat(lists.Keys).ToArray());
            foreach (NewArt a in plan.Art) Put("art/" + a.Folder + "/" + a.Name + ".frm", a.Frm, false);
            foreach (NewProto p in plan.Protos) Put(FileOf(p), p.Raw, GameList.MustBeReadOnly(FileOf(p)));
            foreach (var t in texts) if (t.Value.Count > 0) { GameList.SetTexts(fs, t.Key, t.Value); written.Add(t.Key); }
            // Art lists before prototype lists: art nobody uses does no harm, a prototype without art does.
            foreach (var l in lists.OrderBy(l => l.Key, StringComparer.Ordinal)) { GameList.Append(fs, l.Key, l.Value); written.Add(l.Key); }
            return written;

            void Put(string file, byte[] data, bool readOnly) { GameList.Write(fs, file, data, false, readOnly); written.Add(file); }
        }

        /// <summary>A piece of scenery of the user's own: one picture and one prototype, written like a piece of another game.</summary>
        public static int AddScenery(Side to, string name, byte[] frm, byte[] raw, string title, string description)
        {
            var import = new PieceImport(null, to);
            var plan = new Plan();
            int art = to.Pictures.Names("scenery").Length, pid = (int)ObjectType.Scenery << 24 | ProtoDatabase.SplitLines(to.Fs.ReadFile("proto/scenery/scenery.lst")).Length + 1;
            if (art >= MapConstants.ArtLimit) throw new InvalidOperationException("The game has no room for more pictures of scenery.");
            plan.Art.Add(new NewArt { Folder = "scenery", Name = import.FreeName(plan, "scenery", name), Frm = frm, Number = art });
            byte[] made = (byte[])raw.Clone();
            FrmPicture.Be(made, 0, pid, 4);
            FrmPicture.Be(made, FidAt, (int)ObjectType.Scenery << 24 | art, 4);
            FrmPicture.Be(made, SidAt, -1, 4);
            plan.Protos.Add(new NewProto { Pid = pid, Raw = made, Name = Short(title, ProtoWriter.LongestName), Description = Short(description,
                ProtoWriter.LongestDescription) });
            import.Write(plan);
            return pid;
        }

        private static string FileOf(NewProto p) { return "proto/" + FolderOf(PidUtil.TypeOf(p.Pid)) + "/" + p.File; }

        /// <summary>A piece shares the text of one with the same name and description, or gets a new one.</summary>
        private void SetTexts(int type, List<NewProto> protos, Dictionary<string, Dictionary<int, string>> texts)
        {
            string file = TextsOf(type);
            Dictionary<int, string> now = MsgFile.Read(To.Fs.ReadFile(file)), more = texts[file] = new Dictionary<int, string>();
            var known = new Dictionary<(string, string), int>();
            foreach (ProtoInfo o in To.Db.Catalog.Where(o => PidUtil.TypeOf(o.Pid) == type && o.MessageId >= 0 && now.ContainsKey(o.MessageId)))
                if (!known.ContainsKey((o.Name, o.Description))) known[(o.Name, o.Description)] = o.MessageId;
            var used = new HashSet<int>(now.Keys.Concat(To.Db.Catalog
                .Where(o => PidUtil.TypeOf(o.Pid) == type).SelectMany(o => new[] { o.MessageId, o.MessageId + 1 })));
            foreach (NewProto p in protos)
            {
                if (!known.TryGetValue((p.Name, p.Description), out int id))
                {
                    for (id = 100 * PidUtil.Low24(p.Pid); used.Contains(id) || used.Contains(id + 1);) id += 2;
                    used.Add(id);
                    used.Add(id + 1);
                    more[id] = p.Name;
                    more[id + 1] = p.Description;
                    known[(p.Name, p.Description)] = id;
                }
                FrmPicture.Be(p.Raw, 4, id, 4);
            }
        }
    }
}
