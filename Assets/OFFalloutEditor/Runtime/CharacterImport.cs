using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>
    /// Writes a character into the game: pictures, prototype, name, and a line at the end of the two critter lists. The lists come
    /// last, so when something fails before them, the game does not know the character yet and a second try writes over what is left.
    /// </summary>
    public static class CharacterImport
    {
        public const string ArtList = "art/critters/critters.lst", ProtoList = "proto/critters/critters.lst", Texts = "text/english/game/pro_crit.msg";
        private const int CritterType = (int)ObjectType.Critter << 24;

        /// <summary>How a character of the project stands in the lists of this game.</summary>
        public enum Standing { New, Here, LinesGone, ListsChanged }

        private static string[] Lines(GameFileSystem fs, string list) { return ProtoDatabase.SplitLines(fs.ReadFile(list)); }
        private static string First(string line) { return line.Trim().Split(' ', '\t', ';', ',')[0]; }
        private static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }

        /// <summary>Its place in this game. A folder that was moved or copied is known by the lines in its lists. Empty when it was never added here.</summary>
        private static CharacterPlace PlaceIn(GameFileSystem fs, CharacterProject p)
        {
            List<CharacterPlace> all = p.Places();
            CharacterPlace here = all.FirstOrDefault(a => GameFileSystem.SameFolder(a.GameFolder, fs.GameRoot));
            if (here != null || all.Count == 0) return here ?? new CharacterPlace();
            string[] art = Lines(fs, ArtList), protos = Lines(fs, ProtoList);
            here = all.FirstOrDefault(a => a.Pid != 0 && Fits(art, protos, a, p.ArtName, out bool artHere, out bool protoHere) && artHere && protoHere);
            return here != null ? here.In(fs.GameRoot) : new CharacterPlace();
        }

        private static bool Fits(string[] art, string[] protos, CharacterPlace a, string artName, out bool artHere, out bool protoHere)
        {
            int line = PidUtil.Low24(a.Pid) - 1;
            artHere = a.ArtLine < art.Length && Same(First(art[a.ArtLine]), artName);
            protoHere = line < protos.Length && Same(First(protos[line]), a.ProtoFile);
            return (artHere || art.Length == a.ArtLine) && (protoHere || protos.Length == line);
        }

        /// <summary>Makes the project's own fields the ones of this game, and keeps those of the other games.</summary>
        public static void Enter(GameFileSystem fs, CharacterProject p)
        {
            if (GameFileSystem.SameFolder(p.GameFolder, fs.GameRoot)) return;
            CharacterPlace here = PlaceIn(fs, p), last = p.Place;
            p.Others.RemoveAll(o => GameFileSystem.SameFolder(o.GameFolder, fs.GameRoot));
            if (last.ArtLine >= 0 && last.GameFolder.Length > 0) p.Others.Add(last);
            p.Place = here;
        }

        public static Standing Find(GameFileSystem fs, CharacterProject project)
        {
            CharacterPlace p = PlaceIn(fs, project);
            if (p.Pid == 0 || p.ArtLine < 0) return Standing.New;
            string[] art = Lines(fs, ArtList), protos = Lines(fs, ProtoList);
            bool fits = Fits(art, protos, p, project.ArtName, out bool artHere, out bool protoHere);
            if (artHere && protoHere) return Standing.Here;
            // A mod or a reinstall can bring back lists without our lines. They fit again when the lists end just before them.
            return fits ? Standing.LinesGone : Standing.ListsChanged;
        }

        /// <summary>The number of the critter that lends its burned and shocked pictures: the one the copied critter uses, if it has them all.</summary>
        public static int AliasLine(GameFileSystem fs, int likeArt)
        {
            string[] art = Lines(fs, ArtList);
            bool Good(int n)
            {
                string name = n >= 0 && n < art.Length ? First(art[n]) : "";
                return name.Length > 0 && CritterCodes.AliasCodes.All(c => fs.FileExists("art/critters/" + name + c + ".frm") || fs.FileExists("art/critters/" + name + c + ".fr0"));
            }
            string[] parts = likeArt >= 0 && likeArt < art.Length ? art[likeArt].Split(',') : new string[0];
            if (parts.Length > 1 && int.TryParse(parts[1].Trim(), out int alias) && Good(alias)) return alias;
            int man = Array.FindIndex(art, l => Same(First(l), "hmjmps"));
            return Good(man) ? man : -1;
        }

        /// <summary>Everything that would go wrong, before anything is written.</summary>
        public static List<string> Problems(GameFileSystem fs, ProtoDatabase db, CharacterProject p, CharacterSet set)
        {
            var list = new List<string>();
            Standing standing = Find(fs, p);
            if (p.Name.Trim().Length == 0) list.Add("Give the character a name.");
            if (Plain(p.Name).Length > ProtoWriter.LongestName) list.Add("The name is too long: the game has room for " + ProtoWriter.LongestName + " letters.");
            if ((p.Name + p.Description).Any(c => c > 255)) list.Add("The game cannot show some letters of the name or the description.");
            if (p.ArtName.Length != 6 || !p.ArtName.StartsWith(CharacterProject.Prefixes[p.Sort]) || CharacterProject.CleanTail(p.ArtName) != p.ArtName) list.Add("The file name needs exactly 6 small letters or digits, and must start with " + CharacterProject.Prefixes[p.Sort] + ".");
            else if (standing == Standing.New && Array.FindIndex(Lines(fs, ArtList), l => Same(First(l), p.ArtName)) is int at && at >= 0 && !IsOurs(fs, p, at)) list.Add("The game already has a critter with the file name " + p.ArtName + ". Choose another one.");
            if (!db.TryGet(p.Like, out ProtoInfo like) || PidUtil.TypeOf(p.Like) != (int)ObjectType.Critter || fs.ReadFile("proto/critters/" + like.FileName) == null) list.Add("Choose the critter it fights and behaves like.");
            else if (AliasLine(fs, like.Fid & 0xFFF) < 0) list.Add("The game has no critter with all burned and shocked pictures, not even hmjmps. Is the game folder complete?");
            if (standing == Standing.New && Lines(fs, ArtList).Length >= MapConstants.ArtLimit) list.Add("The game has no room for more critter pictures (" + MapConstants.ArtLimit + ").");
            if (standing == Standing.ListsChanged) list.Add("The lists of the game changed since this character was added: its line now belongs to something else. Duplicate it and add the copy as a new character.");
            if (fs.ReadFile(Texts) == null) list.Add("The game has no " + Texts + ".");
            list.AddRange(set.Problems());
            return list;
        }

        /// <summary>True for an art line this project added in a try that did not finish.</summary>
        private static bool IsOurs(GameFileSystem fs, CharacterProject p, int line) { CharacterPlace here = PlaceIn(fs, p); return here.Pid == 0 && here.ArtLine == line; }

        /// <summary>
        /// Writes everything and notes in the project where it stands. Returns the files the character needs. For a character that is already there it
        /// writes the pictures, the name and, when another critter was chosen to copy, the prototype; its numbers stay.
        /// </summary>
        public static List<string> Write(GameFileSystem fs, ProtoDatabase db, CharacterProject p, CharacterSet set)
        {
            List<string> problems = Problems(fs, db, p, set);
            if (problems.Count > 0) throw new InvalidOperationException(string.Join("\n", problems));
            fs.NeedVisible(Texts, ArtList, ProtoList);
            Enter(fs, p);
            Standing standing = Find(fs, p);
            bool isNew = standing == Standing.New;
            string[] art = Lines(fs, ArtList), protos = Lines(fs, ProtoList);
            ProtoInfo like = db.ByPid[p.Like];
            if (isNew)
            {
                int half = Array.FindIndex(art, l => Same(First(l), p.ArtName));
                p.ArtLine = half >= 0 ? half : art.Length;
                p.ProtoFile = FreeName(protos);
                p.GameFolder = fs.GameRoot;
                p.Written = new List<string>();
            }
            int line = isNew ? protos.Length + 1 : PidUtil.Low24(p.Pid);
            var written = new List<string>();

            Dictionary<string, byte[]> files = set.Files();
            int lender = AliasLine(fs, like.Fid & 0xFFF);
            CharacterAlias.Complete(fs, files, First(art[lender]), set);
            foreach (var f in files) { string to = "art/critters/" + p.ArtName + f.Key; Put(fs, to, f.Value, isNew); written.Add(to); }
            DropOld(fs, p, files.Keys);
            p.Written = files.Keys.ToList();

            string proto = "proto/critters/" + p.ProtoFile;
            byte[] old = isNew ? null : fs.ReadFile(proto);
            // The prototype may have been changed in the meantime: it is only made again for another critter to copy.
            bool make = old == null || p.WrittenLike != p.Like || p.WrittenScript != p.KeepScript;
            int text = make ? FreeText(db, line) : BigEndian(old, 4);
            if (make)
            {
                byte[] pro = (byte[])fs.ReadFile("proto/critters/" + like.FileName).Clone();
                FrmPicture.Be(pro, 0x00, CritterType | line, 4);
                FrmPicture.Be(pro, 0x04, text, 4);
                FrmPicture.Be(pro, 0x08, CritterType | p.ArtLine, 4);
                if (!p.KeepScript) FrmPicture.Be(pro, 0x1C, -1, 4);
                GameList.Write(fs, proto, pro, true, true);
                p.WrittenLike = p.Like;
                p.WrittenScript = p.KeepScript;
            }
            GameList.SetTexts(fs, Texts, new Dictionary<int, string> { { text, Plain(p.Name) }, { text + 1, Plain(p.Description) } });

            // The game always takes ten pictures, that for aimed shots among them, from the critter named here: it is its own.
            string artLine = p.ArtName + "," + p.ArtLine + "," + (files.ContainsKey("at.frm") || files.ContainsKey("at.fr0") ? 1 : 0);
            if (p.ArtLine >= art.Length) GameList.Append(fs, ArtList, new[] { artLine });
            else if (art[p.ArtLine].Trim() != artLine) ReplaceLine(fs, ArtList, p.ArtLine, artLine);
            if (line > protos.Length) GameList.Append(fs, ProtoList, new[] { p.ProtoFile });
            p.Pid = CritterType | line;
            written.AddRange(new[] { proto, Texts, ArtList, ProtoList });
            written.AddRange(CritterSounds.Give(fs, p.ArtName, SoundsFor(p, First(art[like.Fid & 0xFFF]))));
            return written;
        }

        /// <summary>People have the voices of the game, so only a creature takes the sounds of the critter it copies by itself.</summary>
        public static string SoundsFor(CharacterProject p, string likeArt)
        {
            string from = p.SoundsOf ?? CritterSounds.Like;
            return from != CritterSounds.Like ? from : p.Sort == 2 ? likeArt : CritterSounds.None;
        }

        /// <summary>Writes a picture, unless the same one is there already.</summary>
        private static void Put(GameFileSystem fs, string file, byte[] data, bool keepBackup)
        {
            byte[] old = fs.ReadFile(file);
            if (old != null && old.SequenceEqual(data) && File.Exists(GameList.PathOf(fs, file))) return;
            GameList.Write(fs, file, data, keepBackup, false);
        }

        /// <summary>A name for the prototype. A file nobody lists is left from a try that failed, and is written over.</summary>
        private static string FreeName(string[] protos)
        {
            var used = new HashSet<string>(protos.Select(First), StringComparer.OrdinalIgnoreCase);
            for (int n = protos.Length + 1; ; n++) if (!used.Contains(n.ToString("00000000") + ".pro")) return n.ToString("00000000") + ".pro";
        }

        /// <summary>The number of its name: 100 times its line, as for all critters of the game, unless a listed critter uses that one.</summary>
        private static int FreeText(ProtoDatabase db, int line)
        {
            var used = new HashSet<int>(db.Catalog.Where(c => PidUtil.TypeOf(c.Pid) == (int)ObjectType.Critter && PidUtil.Low24(c.Pid) != line).SelectMany(c => new[] { c.MessageId, c.MessageId + 1 }));
            int id = line * 100;
            while (used.Contains(id) || used.Contains(id + 1)) id += 100;
            return id;
        }

        /// <summary>
        /// Takes away pictures of this character that no longer belong to it, or that would hide a new one: the game prefers
        /// "ba.fr0" to "ba.frm". A file this project did not write stays as .bak.
        /// </summary>
        private static void DropOld(GameFileSystem fs, CharacterProject p, ICollection<string> now)
        {
            string folder = GameList.PathOf(fs, "art/critters");
            foreach (string path in Directory.GetFiles(folder, p.ArtName + "*.fr?"))
            {
                string name = Path.GetFileName(path).ToLowerInvariant().Substring(p.ArtName.Length);
                bool ours = p.Written.Contains(name);
                if (now.Contains(name) || (!ours && !(name.Length == 6 && now.Any(n => n.Substring(0, 2) == name.Substring(0, 2))))) continue;
                if (!ours) SafeFile.KeepBackup(path);
                File.SetAttributes(path, FileAttributes.Normal);
                File.Delete(path);
            }
        }

        /// <summary>Changes our own line of a list. Every other byte stays.</summary>
        private static void ReplaceLine(GameFileSystem fs, string list, int line, string text)
        {
            Encoding latin = Encoding.GetEncoding(28591);
            string[] all = latin.GetString(fs.ReadFile(list)).Split('\n');
            all[line] = text + (all[line].EndsWith("\r") ? "\r" : "");
            GameList.Write(fs, list, latin.GetBytes(string.Join("\n", all)), true, false);
        }

        /// <summary>Text for a .msg file, where braces and line breaks have a meaning.</summary>
        public static string Plain(string text)
        {
            string s = System.Text.RegularExpressions.Regex.Replace((text ?? "").Replace('{', '(').Replace('}', ')'), @"\s+", " ").Trim();
            return s.Length > 500 ? s.Substring(0, 500) : s;
        }

        private static int BigEndian(byte[] d, int at) { return d[at] << 24 | d[at + 1] << 16 | d[at + 2] << 8 | d[at + 3]; }
    }
}
