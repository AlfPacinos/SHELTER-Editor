using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>Self test for writing a talking head into the game. It works on a small game folder of its own, never on the real one.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestHeadImport(GameFileSystem vfs, HeadProject p, Dictionary<string, byte[]> frms, float[] voice)
        {
            string root = Path.Combine(Path.GetTempPath(), "of_miniheads"), data = Path.Combine(root, "data");
            DeleteGameFolder(root);
            string At(string file) { return Path.Combine(data, file); }
            void Put(string file, byte[] bytes) { Directory.CreateDirectory(Path.GetDirectoryName(At(file))); File.WriteAllBytes(At(file), bytes); }
            Put("color.pal", vfs.ReadFile("color.pal"));
            Put("art/tiles/tiles.lst", Encoding.ASCII.GetBytes("reserved.frm\r\n"));
            const string oldList = "reserv\r\nelder,3,3,3", oldText = "# talk\r\n{100}{}{You see a man.}\r\n{101}{}{Hello.}\r\n";
            Put("art/heads/heads.lst", Encoding.ASCII.GetBytes(oldList));
            Put("text/english/dialog/bob.msg", Encoding.ASCII.GetBytes(oldText));
            HeadSpeech s = p.Speeches[0];
            s.Dialogue = "BOB.MSG";
            s.Line = 101;
            p.Stands.Clear();
            Func<HeadSpeech, LipFile> lips = x => LipSync.Make(x.Name, voice, x.Words);
            using (GameFileSystem game = GameFileSystem.Open(root))
            {
                bool Refused(Action<HeadProject> spoil)
                {
                    HeadProject bad = HeadProject.FromState(p.State(), p);
                    spoil(bad);
                    return HeadImport.Problems(game, bad).Count == 1;
                }
                Check(HeadImport.Problems(game, p).Count == 0 && Refused(b => b.FileName = "") && Refused(b => b.FileName = "ELDER")
                    && Refused(b => b.Speeches[0].Line = 7)
                    && Refused(b => b.Speeches[0].Name = ""), "Talking head: a used or missing name and a line that is gone are found before anything is written");
                bool stopped = false;
                try { HeadImport.Write(game, p, frms, x => throw new InvalidDataException("damaged")); } catch (InvalidDataException) { stopped = true; }
                Check(stopped && !File.Exists(At("art/heads/testsnf1.frm")), "Talking head: with a damaged recording nothing at all is written");
                stopped = false;
                using (new FileStream(At("art/heads/heads.lst"), FileMode.Open, FileAccess.Read, FileShare.Read)) try { HeadImport.Write(game, p, frms,
                    lips); } catch (Exception) { stopped = true; }
                Check(stopped && File.ReadAllText(At("art/heads/heads.lst")) == oldList && File.ReadAllText(At("text/english/dialog/bob.msg")) == oldText,
                    "Talking head: when writing stops half way, the list and the dialogue did not change");
                int number = HeadImport.Write(game, p, frms, lips);
                Check(number == 2 && File.ReadAllText(At("art/heads/heads.lst")) == oldList + "\r\ntests,3,3,3\r\n" && File.Exists(At("art/heads/heads.lst.bak"))
                    && HeadImport.NumberIn(game, p) == 2, "Talking head: a second try adds one line at the end of the list, and the old list is kept");
                Check(File.ReadAllText(At("text/english/dialog/bob.msg")) == oldText.Replace("{101}{}", "{101}{hello}"), "Talking head: the dialogue names the sound, and nothing else in it changes");
                LipFile lip = LipFile.Read(game.ReadFile("sound/speech/tests/hello.lip"));
                bool heard = AcmDecoder.TryDecode(game.ReadFile("sound/speech/tests/hello.acm"), out float[] sound, out _, out _);
                Check(heard && lip.Name.ToLowerInvariant() == "hello" && Math.Abs(lip.SoundBytes - sound.Length * 2) < 4, "Talking head: the sound and its lips lie in the folder of the head");
                TalkingHeads all = TalkingHeads.Load(game);
                Check(all.Heads.Count == 1 && all.Heads[0].Index == 2 && all.Heads[0].Name == "tests", "Talking head: the head can be chosen for a dialogue");

                // Changed later: other pictures, a line of a mod behind it, and the project says another file name.
                File.AppendAllText(At("art/heads/heads.lst"), "other,3,3,3\r\n");
                p.FileName = "newer";
                byte[] before = File.ReadAllBytes(At("art/heads/testsnf1.frm"));
                Dictionary<string, byte[]> changed = frms.ToDictionary(f => f.Key, f => f.Value);
                changed["nf1"] = frms["gf1"];
                int again = HeadImport.Write(game, p, changed, lips);
                Check(again == 2 && File.ReadAllText(At("art/heads/heads.lst")).EndsWith("tests,3,3,3\r\nother,3,3,3\r\n") && !before.SequenceEqual(File.ReadAllBytes(At("art/heads/testsnf1.frm")))
                    && !File.Exists(At("art/heads/newernf1.frm")), "Talking head: an update changes the pictures and keeps the number");
                // The user chose another line, and the dialogue got new numbers.
                s.Line = 100;
                s.Text = "You see a man.";
                HeadImport.Write(game, p, changed, lips);
                string both = File.ReadAllText(At("text/english/dialog/bob.msg"));
                File.WriteAllText(At("text/english/dialog/bob.msg"), both.Replace("{101}", "{103}").Replace("{100}", "{101}"));
                HeadImport.Write(game, p, changed, lips);
                Check(both.Contains("{100}{hello}{You") && both.Contains("{101}{}{Hello") && s.Line == 101 && File.ReadAllText(At("text/english/dialog/bob.msg")).Contains("{101}{hello}{You")
                    && Refused(b => b.Speeches[0].Text = "Other words."), "Talking head: a recording follows its words, and the line it had before is silent again");
                HeadProject silent = HeadProject.FromState(p.State(), p);
                silent.Speeches.Clear();
                HeadImport.Write(game, silent, changed, lips);
                Check(!File.ReadAllText(At("text/english/dialog/bob.msg")).Contains("hello") && silent.Stands[0].Voices.Count == 0, "Talking head: a recording taken away is not said any more after an update");
                File.WriteAllText(At("art/heads/heads.lst"), "reserv\r\nelder,3,3,3\r\n");
                int back = HeadImport.Write(game, p, changed, lips);
                File.WriteAllText(At("art/heads/heads.lst"), "reserv\r\nelder,3,3,3\r\nmine,3,3,3\r\n");
                Check(back == 2 && HeadImport.Problems(game, p).Count == 1, "Talking head: after a list without it came back it gets its number again, or a message when the number is taken");
            }
            DeleteGameFolder(root);
        }
    }
}
