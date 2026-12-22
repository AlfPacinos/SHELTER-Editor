using System;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    public static partial class FalloutMapSelfTest
    {
        /// <summary>What the Megamod needs: master.dat as a folder, scripts with loose bytes at the end, damaged maps.</summary>
        private static void TestUnpackedGame(string game)
        {
            string temp = Path.Combine(Path.GetTempPath(), "of_unpacked_test_" + Guid.NewGuid().ToString("N"));
            try
            {
                WriteTestText(Path.Combine(temp, "Master.dat", "ART", "x.txt"), "A");
                WriteTestText(Path.Combine(temp, "Master.dat", "MAPS", "One.MAP"), "OLD");
                WriteTestText(Path.Combine(temp, "Master.dat", "data", "maps.txt"), "M");
                WriteTestText(Path.Combine(temp, "data", "maps", "one.map"), "NEW");
                using (GameFileSystem fs = GameFileSystem.Open(Path.Combine(temp, "data")))
                    Check(fs.HasMaster && !fs.HasCritters && fs.HasArchives && !fs.IsFallout1 && GameFileSystem.SameFolder(fs.GameRoot, temp) && fs.ReadFile("maps/one.map")[0] == 'N'
                        && fs.EveryArchiveMap().Single().data[0] == 'O' && fs.ListMapNames().Count == 1 && fs.OwnerOf("art/x.txt", out _) == FileOwner.Game && GameFileSystem.FindGameRootOf(Path.Combine(temp, "data", "maps", "one.map")) != null,
                        "Game folder: master.dat can be an unpacked folder, as in the Megamod; loose files still win");
                File.Delete(Path.Combine(temp, "Master.dat", "data", "maps.txt"));
                using (GameFileSystem fs = GameFileSystem.Open(temp)) Check(fs.IsFallout1, "Game folder: an unpacked Fallout 1 is told apart");
            }
            finally { try { Directory.Delete(temp, true); } catch (IOException) { } }
            if (!Directory.Exists(game)) return;
            using (GameFileSystem fs = GameFileSystem.Open(game))
            {
                byte[] script = fs.ReadFile("scripts/acklint.int");
                string Text(byte[] d) { var sb = new System.Text.StringBuilder(); foreach (ScriptProcedure p in ScriptCode.Read(d).Procedures.Where(p => p.HasBody)) new ScriptText().Procedure(sb, p); return sb.ToString(); }
                string plain = Text(script);
                bool same = new[] { 1, 2, 3, 26 }.All(n => { byte[] loose = script.Concat(Enumerable.Repeat((byte)0x0D, n)).ToArray(); return !ScriptCode.Read(loose).Unread.Any() && Text(loose) == plain; });
                Check(same && plain.Length > 100, "Scripts: loose bytes behind the last part do not matter");

                ProtoDatabase db = ProtoDatabase.Load(fs);
                byte[] map = fs.ReadMapForEdit("DESERT1.MAP");
                int bad = 0; string said = "";
                try { FalloutMapIO.ReadBytes(map, pid => bad++ == 3 ? null : db.SubtypeOf(pid)); } catch (InvalidDataException e) { said = e.Message; }
                Check(said.Contains("Reading went wrong after object"), "Maps: a map made for other items says where reading went wrong");
            }
        }
    }
}
