using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self tests for the values of item and scenery prototypes, against the original data of both games.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestProtos(GameFileSystem vfs, ProtoDatabase db, GameArt art)
        {
            using (var master = new DatArchive(Path.Combine(vfs.GameRoot, "master.dat")))
            {
                TestProtoLayout("Fallout 2", master.Read, false, 531, 1851);
                TestProtoNames(vfs, db, master.Read);
                TestKnownProtos(master.Read, art);
            }
            string first = Path.Combine(Environment.GetEnvironmentVariable("OF_FALLOUT1_GAME") ?? "C:/Program Files (x86)/Steam/steamapps/common/Fallout", "MASTER.DAT");
            if (!File.Exists(first)) Lines.Add("SKIP Fallout 1 prototypes: not found: " + first);
            else using (var master = new Dat1Archive(first)) TestProtoLayout("Fallout 1", master.Read, true, 242, 908);

            List<ProtoInfo> mine = db.Catalog.Where(p => ProtoWriter.CanEdit(p.Pid)).ToList();
            var odd = mine.Where(p => vfs.FileExists(ProtoWriter.FileOf(p)) && ProtoRecord.Read(PidUtil.TypeOf(p.Pid), vfs.ReadFile(ProtoWriter.FileOf(p)), vfs.IsFallout1) == null).ToList();
            Check(mine.Count > 2000 && odd.Count == 0, "Prototypes of the installed game and its mods can all be opened (" + mine.Count + ")" + string.Join(", ", odd.Take(5).Select(p => p.FileName)));
            TestProtoFields();
            TestProtoFiles(vfs, art);
        }

        /// <summary>Every file has the length its kind needs, and writing back what was read changes no byte.</summary>
        private static void TestProtoLayout(string game, Func<string, byte[]> read, bool fallout1, int items, int scenery)
        {
            var bad = new List<string>();
            int[] count = { 0, 0 };
            var outside = new Dictionary<string, int>();
            foreach (int type in new[] { 0, 2 })
            {
                string folder = "proto/" + (type == 0 ? "items" : "scenery") + "/";
                foreach (string name in ProtoDatabase.SplitLines(read(folder + (type == 0 ? "items.lst" : "scenery.lst"))).Select(l => l.Trim().Split(' ')[0]).Where(n => n.Length > 0).Distinct())
                {
                    byte[] raw = read(folder + name);
                    if (raw == null) continue;
                    ProtoRecord r = ProtoRecord.Read(type, raw, fallout1);
                    if (r == null) { bad.Add(name + " has length " + raw.Length); continue; }
                    count[type / 2]++;
                    foreach (ProtoField f in r.Fields)
                    {
                        int v = f.Get(r.Raw);
                        f.Set(r.Raw, v);
                        if (!r.Raw.SequenceEqual(raw)) { bad.Add(name + " " + f.Key); break; }
                        if (f.Kind == ProtoKind.Number && (v < f.Min || v > f.Max)) outside[f.Key] = outside.TryGetValue(f.Key, out int n) ? n + 1 : 1;
                    }
                }
            }
            Check(bad.Count == 0 && count[0] == items && count[1] == scenery, game + ": " + count[0] + " items and " + count[1] + " pieces of scenery open, and stay the same byte by byte" + (bad.Count > 0 ? " WRONG " + string.Join(", ", bad.Take(5)) : ""));
            // The meaningless numbers in unused values are known; anything else here means a value is read from the wrong place.
            string[] known = { "Charges", "Leads to map" };
            Check(outside.Keys.All(known.Contains), game + ": the values lie in the ranges of the screen " + string.Join(", ", outside.Select(o => o.Key + " x" + o.Value)));
        }

        /// <summary>The table leaves no byte out, no two named values share bits, and a value changes only its own bits.</summary>
        private static void TestProtoFields()
        {
            var bad = new List<string>();
            var noTip = new HashSet<string>();
            foreach (var kind in Enumerable.Range(0, 7).Select(s => (0, s)).Concat(Enumerable.Range(0, 6).Select(s => (2, s))))
                foreach (bool f1 in new[] { false, true })
                {
                    ProtoField[] fields = ProtoLayout.For(kind.Item1, kind.Item2, f1);
                    int length = ProtoLayout.Length(kind.Item1, kind.Item2);
                    var named = new byte[length];
                    var any = new byte[length];
                    foreach (ProtoField f in fields)
                    {
                        var probe = new byte[length];
                        var all = new ProtoField { Offset = f.Offset, Bytes = f.Bytes, Mask = f.Mask };
                        all.Set(probe, -1);
                        var from = new byte[length];
                        for (int i = 0; i < length; i++) from[i] = 0x5A;
                        byte[] to = (byte[])from.Clone();
                        f.Set(to, f.Kind == ProtoKind.Tick ? 1 - f.Get(to) : 0);
                        for (int i = 0; i < length; i++)
                        {
                            if (((from[i] ^ to[i]) & ~probe[i]) != 0) bad.Add(f.Key + " changes other bits");
                            if (f.Kind != ProtoKind.Hex && (named[i] & probe[i]) != 0) bad.Add(f.Key + " shares bits");
                            if (f.Kind != ProtoKind.Hex) named[i] |= probe[i];
                            any[i] |= probe[i];
                        }
                        if (f.Row == null && !UiTips.Text.ContainsKey("Proto:" + f.Key)) noTip.Add(f.Key);
                        if (f.Row != null && !UiTips.Text.ContainsKey("Proto column:" + f.Column)) noTip.Add(f.Column);
                    }
                    if (fields.Select(f => f.Key).Distinct().Count() != fields.Length) bad.Add("two values with one key in " + kind);
                    // 0 to 7 are the numbers of the prototype and its texts, 0x20 the kind: shown, never edited.
                    for (int i = 8; i < length; i++) if (any[i] != 0xFF && (i < 0x20 || i > 0x23)) bad.Add("byte " + i.ToString("X") + " of " + kind + " is missing");
                }
            Check(bad.Count == 0, "Prototype values: the table covers all bytes of all 13 kinds, and each value changes only its own bits" + string.Join("; ", bad.Distinct().Take(6)));
            Check(noTip.Count == 0, "Prototype values: each has a tooltip" + (noTip.Count > 0 ? " MISSING: " + string.Join(", ", noTip) : ""));
        }

        /// <summary>The drop-downs have a name for every value the game itself uses.</summary>
        private static void TestProtoNames(GameFileSystem vfs, ProtoDatabase db, Func<string, byte[]> read)
        {
            var names = new ProtoNames(vfs, db);
            var none = new Dictionary<string, int>();
            foreach (ProtoInfo p in db.Catalog.Where(p => ProtoWriter.CanEdit(p.Pid) && !p.Name.ToLowerInvariant().Contains("reserved")))
            {
                ProtoRecord r = ProtoRecord.Read(PidUtil.TypeOf(p.Pid), read(ProtoWriter.FileOf(p)), false);
                if (r == null) continue;
                foreach (ProtoField f in r.Fields.Where(f => f.Kind == ProtoKind.Choice || f.Kind == ProtoKind.Letter && f.List != "any"))
                {
                    if (names.List(f.List).IndexOf(r.Get(f.Key)) >= 0) continue;
                    string key = f.Key + " " + r.Get(f.Key);
                    none[key] = none.TryGetValue(key, out int n) ? n + 1 : 1;
                }
            }
            Check(none.Count == 0, "Prototype values: the drop-downs name every value the original game uses" + (none.Count > 0 ? " NOT " : "") + string.Join(", ", none.Take(20).Select(n => n.Key + " x" + n.Value)));
            Check(names.List("caliber").NameOf(8) == "10mm" && names.List("damage").NameOf(2) == "Fire" && names.List("perk").Names.Length == 120 && names.List("stat").NameOf(35).ToLowerInvariant().Contains("hit points") && names.List("weapon").NameOf('A').Contains("10mm Pistol"),
                "Prototype values: names come from the game (" + names.List("stat").NameOf(35) + "; " + names.List("perk").NameOf(60) + "; " + names.List("weapon").NameOf('A') + "; " + names.List("container").NameOf('A') + ")");
        }

        /// <summary>Values every player knows, so the names stand at the right numbers.</summary>
        private static void TestKnownProtos(Func<string, byte[]> read, GameArt art)
        {
            ProtoRecord Of(int pid) { return ProtoRecord.Read(0, read("proto/items/" + ProtoDatabase.SplitLines(read("proto/items/items.lst"))[pid - 1].Trim().Split(' ')[0]), false); }
            string Say(ProtoRecord r, params string[] keys) { return string.Join(" ", keys.Select(k => r.Get(k))); }
            string gun = Say(Of(8), "Damage, least", "Damage, most", "First attack: range", "First attack: action points", "Caliber", "Loaded with", "Rounds it holds", "First attack", "Strength needed", "Two hands", "Weapon sound");
            Check(gun == "5 12 25 5 8 29 12 6 3 0 65", "Prototype values: the 10mm Pistol is right (" + gun + ")");
            string stim = Say(Of(40), "Effect 1: Changes", "Effect 2: Changes", "Effect 1: At once", "Effect 2: At once"), coat = Say(Of(1), "Armor class", "Normal: Weakens %", "Normal: Stops", "Worn by a man");
            Check(stim == "-2 35 10 20" && coat.StartsWith("15 25 2 "), "Prototype values: Stimpak and Leather Armor are right (" + stim + " / " + coat + ")");
            Check(art.NameOf(Of(8).Get("Inventory picture")).Length > 0 && art.ListOf(GameArt.InventoryArt).Count > 300 && art.GetFrame(art.ResolveObjectArt(Of(8).Get("Inventory picture")), 0, 0) != null, "Inventory pictures load");
            List<string>[] texts = new[] { "pro_item", "pro_scen" }.SelectMany(n => MsgFile.Read(read("text/english/game/" + n + ".msg"))).GroupBy(t => t.Key % 100).Where(g => g.Key < 2).OrderBy(g => g.Key).Select(g => g.Select(t => t.Value).ToList()).ToArray();
            Check(texts[0].Max(t => t.Length) <= ProtoWriter.LongestName && texts[1].Max(t => t.Length) <= ProtoWriter.LongestDescription, "Prototype texts: the longest name has " + texts[0].Max(t => t.Length) + " letters, the longest description " + texts[1].Max(t => t.Length));
        }
    }
}
