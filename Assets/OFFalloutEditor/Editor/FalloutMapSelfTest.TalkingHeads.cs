using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using V3 = System.Numerics.Vector3;

namespace OFFalloutEditor
{
    /// <summary>Self tests for talking heads: the rules on the heads of the game, the pictures, the recordings, and a small game to write into.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestTalkingHeads(GameFileSystem vfs, GameArt art)
        {
            TestHeadRules(vfs);
            HeadProject p = new HeadProject { Name = "Test {head}", FileName = "tests" };
            HeadBuild b = HeadBuild.Example(HeadBuild.Face, p.ShirtColour, "test");
            Dictionary<string, byte[]> frms = TestHeadPictures(p, b, art);
            TestHeadModel();
            TestPersonalities(p, b, art);
            TestReadyEyes();
            float[] voice = TestHeadVoice(vfs, p);
            TestHeadProject(p);
            if (voice != null) TestHeadImport(vfs, p, frms, voice);
            TestVoicesStay();
        }

        private static int HeadFramesOf(string file) { return file[1] == 'f' ? file[2] == '1' ? 2 : 8 : 9; }

        /// <summary>What the editor believes about heads, measured on every head of the game.</summary>
        private static void TestHeadRules(GameFileSystem vfs)
        {
            var wrong = new List<string>();
            List<TalkingHeads.Entry> all = TalkingHeads.Load(vfs).Heads;
            int tall = 0, colours = 0;
            foreach (TalkingHeads.Entry h in all)
                foreach (string f in HeadActs.Files)
                {
                    FrmAnimation a = FrmAnimation.Read(vfs.ReadFile("art/heads/" + h.Name + f + ".frm"));
                    if (a == null || a.Count != HeadFramesOf(f)) { wrong.Add(h.Name + f); continue; }
                    tall = Math.Max(tall, a.Dirs[0].Max(x => x.Height));
                    colours = Math.Max(colours, a.Dirs[0].Max(x => x.Pixels.Max(c => (int)c)));
                }
            // Mods bring heads with other frames, which the game shows too. Those of the game itself are the measure.
            string[] own = { "elder", "hakun", "lynet", "marcu", "myron", "sulik" };
            int seen = own.Count(o => all.Any(h => h.Name == o));
            Check(seen > 3 && !wrong.Any(w => own.Any(w.StartsWith)) && tall == HeadRender.Height && colours <= 228,
                "Heads of the game: " + seen + " of its own have the 16 files with the frames the editor makes, " + tall + " pixels tall. Of " + all.Count * 16
                + " files, " + wrong.Count + " of mods are different");
        }

        private static Dictionary<string, byte[]> TestHeadPictures(HeadProject p, HeadBuild b, GameArt art)
        {
            var maker = new HeadMaker(b.Head, p, art.PaletteArgb, "test", "np");
            maker.Wait();
            Check(maker.Done && maker.Error.Length == 0 && maker.Finished == 117, "Talking head: all 117 pictures are drawn " + maker.Error);
            Dictionary<string, byte[]> frms = maker.Frms();
            var read = frms.ToDictionary(f => f.Key, f => FrmAnimation.Read(f.Value));
            int width = read["nf1"].Dirs[0][0].Width;
            Check(frms.Count == 16 && read.All(f => f.Value.Count == HeadFramesOf(f.Key) && f.Value.Fps == 10
                && f.Value.Dirs[0].All(x => x.Width == width && x.Height == 200
                && x.Pixels.All(c => c <= 228))), "Talking head: 16 files with the frames of the game, one width (" + width + "), and only steady colours");
            bool Same(string f, int i, string g, int k) { return read[f].Dirs[0][i].Pixels.SequenceEqual(read[g].Dirs[0][k].Pixels); }
            bool ends = Same("ng", 0, "nf1", 0) && Same("ng", 8, "gf1", 0) && Same("gn", 0, "gf1", 0) && Same("gn", 8, "nf1", 0)
                && Same("nb", 0, "nf1", 0) && Same("nb", 8, "bf1", 0) && Same("bn", 0, "bf1", 0) && Same("bn", 8, "nf1", 0);
            bool rest = "ngb".All(m => Same(m + "f1", 0, m + "f2", 0) && Same(m + "f1", 0, m + "f3", 0) && Same(m + "f1", 0, m + "p", 0));
            Check(ends && rest, "Talking head: every change of mood begins and ends on the face of that mood, and so does every fidget");
            // The mouth, and nothing else, moves while it speaks. Rows 95 to 160 are the lower half of the face.
            var mouths = Enumerable.Range(0, 9).Select(i => read["np"].Dirs[0][i].Pixels).ToArray();
            int Off(byte[] x, byte[] y, int from, int to) { return Enumerable.Range(from * width, (to - from) * width).Count(i => x[i] != y[i]); }
            bool differ = Enumerable.Range(0, 9).All(i => Enumerable.Range(0, i).All(k => Off(mouths[i], mouths[k], 90, 170) > 25));
            int above = Enumerable.Range(1, 8).Max(i => Off(mouths[0], mouths[i], 0, 70));
            Check(differ && above < 20, "Talking head: nine different mouths, and the eyes stay still while it speaks (" + above + " pixels)");
            int shut = Off(read["nf1"].Dirs[0][0].Pixels, read["nf1"].Dirs[0][1].Pixels, 60, 90), chin = Off(read["nf1"].Dirs[0][0].Pixels,
                read["nf1"].Dirs[0][1].Pixels, 110, 200);
            Check(shut > 40 && chin < 5, "Talking head: a blink closes the eyes and moves nothing else (" + shut + " and " + chin + " pixels)");
            return frms;
        }

        /// <summary>The example body of the characters has a skeleton and a very simple face.</summary>
        private static void TestHeadModel()
        {
            ModelFile file = ModelMaker.Read(Resources.Load<TextAsset>("ExampleBody").bytes);
            float low = file.Points.Min(q => q.Y), high = file.Points.Max(q => q.Y);
            HeadBuild b = HeadBuild.Make(HeadBuild.Face, file, null, null, true, null, "a"), again = HeadBuild.Make(HeadBuild.Face, file, null, null,
                true, null, "a");
            float at = (b.Place.Eyes.Y - low) / (high - low);
            Check(at > 0.85f && at < 1 && b.Place.Size > (high - low) * 0.05f && b.Place.Size < (high - low) * 0.12f && b.Dots.All(d => !float.IsNaN(d.X)),
                "Talking head: the editor finds the face of a whole body (eyes at " + at.ToString("0.00") + " of its height)");
            Check((again.Place.Eyes - b.Place.Eyes).Length() < 1e-4f && again.Dots.Zip(b.Dots, (x, y) => (x - y).Length()).Max() < 1e-3f, "Talking head: the same model gives the same face again");
            var p = new HeadProject { Model = "x" };
            p.At = b.Place;
            V3 end = b.Dots[HeadDots.MouthEnd], to = end + new V3(0.05f, 0, 0), model = b.Place.Out(to);
            b.SetDots(p, (HeadDots.MouthEnd, to), (HeadDots.Twin(HeadDots.MouthEnd), new V3(-to.X, to.Y, to.Z)));
            HeadBuild moved = HeadBuild.Make(HeadBuild.Face, file, p.At, p.ByHand, true, null, "b");
            Check((moved.Place.Out(moved.Dots[HeadDots.MouthEnd]) - model).Length() < b.Place.Size * 0.01f, "Talking head: a dot set by hand stays where it was put");
            // Three clicks give the same place as the search, also on a model that lies on its back.
            var lay = System.Numerics.Quaternion.CreateFromAxisAngle(V3.UnitX, -1.5708f);
            V3 Lies(V3 q) { return V3.Transform(q, lay); }
            ModelFile lying = ModelMaker.Read(Resources.Load<TextAsset>("ExampleBody").bytes);
            lying.Points = lying.Points.Select(Lies).ToArray();
            V3 ahead = Lies(V3.Transform(V3.UnitZ, System.Numerics.Quaternion.Conjugate(b.Place.Turn))), up = Lies(V3.UnitY);
            // The user turns and tips it until it looks at them.
            HeadPlace whole = Enumerable.Range(0, 16).Select(i => HeadBuild.Whole(lying, i % 4,
                i / 4)).OrderByDescending(w => w.Way(ahead).Z + w.Way(up).Y).First();
            V3 Mid(int d) { return whole.In(Lies(b.Place.Out((b.Dots[d] + b.Dots[d + 1]) / 2))); }
            HeadPlace clicked = HeadBuild.FromClicks(whole, Mid(HeadDots.EyeIn), Mid(HeadDots.Twin(HeadDots.EyeIn)),
                whole.In(Lies(b.Place.Out(b.Dots[HeadDots.Chin]))));
            V3 eyes = clicked.In(Lies(b.Place.Eyes)), front = clicked.Way(ahead);
            Check(eyes.Length() < 0.3f && front.Z > 0.85f && Math.Abs(clicked.Size / b.Place.Size - 1) < 0.35f,
                "Talking head: three clicks show the editor where the face is, also on a model that lies (eyes " + eyes.Length().ToString("0.00") + " off, front " + front.Z.ToString("0.00") + ", size " + (clicked.Size / b.Place.Size).ToString("0.00") + ")");
            var bad = new List<string>();
            foreach (var spoil in new Action<ModelFile>[] { f => { f.Points = f.Points
                .Select(q => new V3(q.X, 0, q.Z)).ToArray(); }, f => { f.Triangles = f.Triangles
                .Take(3).ToArray(); f.TriangleMaterial = f.TriangleMaterial.Take(1).ToArray(); } })
            {
                ModelFile f = ModelMaker.Read(Resources.Load<TextAsset>("ExampleBody").bytes);
                spoil(f);
                try { HeadBuild.Make(HeadBuild.Face, f, null, null, true, new V3(0.2f, 0.2f, 0.2f),
                    "c"); } catch (Exception ex) { bad.Add(ex.GetType().Name + " " + ex.Message); }
            }
            Check(bad.Count == 0, "Talking head: a flat model or a single triangle does no harm " + string.Join(", ", bad));
        }

        private static byte[] WavOf(float[] sound, int rate)
        {
            var s = new MemoryStream();
            var w = new BinaryWriter(s);
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + sound.Length * 2); w.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16);
            w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data")); w.Write(sound.Length * 2);
            foreach (float f in sound) w.Write((short)Mathf.Clamp(f * 32767f, -32768f, 32767f));
            return s.ToArray();
        }

        /// <summary>A line of the game goes the whole way as if it were a recording of the user, and is compared with the original.</summary>
        private static float[] TestHeadVoice(GameFileSystem vfs, HeadProject p)
        {
            var doc = DialogueDocument.Read("X.MSG", vfs.ReadFile(DialogueDocument.Folder + "/vclynett.msg") ?? vfs.ReadFile(DialogueDocument.Folder + "/vclynet.msg"));
            int same = 0, all = 0, lines = 0;
            double quiet = 0;
            float[] last = null;
            foreach (DialogueEntry e in doc.Entries.Where(e => e.Sound.Length > 0 && e.Text.Length > 60).Take(12))
            {
                byte[] acm = vfs.ReadFile("sound/speech/lynet/" + e.Sound + ".acm"), lipData = vfs.ReadFile("sound/speech/lynet/" + e.Sound + ".lip");
                if (acm == null || lipData == null || !AcmDecoder.TryDecode(acm, out float[] sound, out _, out int rate)) continue;
                LipFile was = LipFile.Read(lipData), made = LipSync.Make("test", sound, e.Text);
                for (int i = 0; i < sound.Length; i += 220) { all++; if (was.MouthAt(i) == made.MouthAt(i)) same++; }
                byte[] mine = AcmWriter.Write(WaveSound.SpeechFromWav(WavOf(sound, rate)));
                if (!AcmDecoder.TryDecode(mine, out last, out _, out int now) || now != 22050) { last = null; break; }
                quiet += Math.Sqrt(last.Average(x => (double)x * x));
                p.Speeches.Clear();
                p.Speeches.Add(new HeadSpeech { Name = "hello", Words = e.Text, Sound = p.Keep(mine) });
                lines++;
            }
            double part = same / (double)Math.Max(1, all);
            Check(lines > 5 && last != null && part > 0.4 && quiet / lines > 0.02, "Talking head: " + lines + " recordings become sounds of the game, and the lips are those of the game "
                + (part * 100).ToString("0") + "% of the time");
            bool refused = false;
            try { WaveSound.SpeechFromWav(Encoding.ASCII.GetBytes("This is no sound at all, only some words in a file.")); } catch (InvalidDataException) { refused = true; }
            Check(refused, "Talking head: a file that is no recording is refused with a message");
            return last;
        }

        private static void TestHeadProject(HeadProject p)
        {
            p.At = new HeadPlace { Eyes = new V3(1, 2, 3), Size = 0.5f, Turn = System.Numerics.Quaternion.Identity };
            var dots = Enumerable.Repeat(new V3(float.NaN), HeadDots.Count).ToArray();
            dots[3] = new V3(0.1f, 0.2f, 0.3f);
            p.ByHand = dots;
            HeadProject q = HeadProject.FromJson(p.ToJson());
            Check(q.At.Value.Eyes == new V3(1, 2, 3) && float.IsNaN(q.ByHand[2].X) && (q.ByHand[3] - dots[3]).Length() < 1e-5f
                && q.Speeches.Count == p.Speeches.Count
                && q.Bytes(q.Speeches[0].Sound).SequenceEqual(p.Bytes(p.Speeches[0].Sound)), "Talking head: a saved head comes back with its face, dots and sounds");
            p.At = null;
            p.ByHand = null;
            int refused = 0;
            foreach (string s in new[] { "", "{}", "hello", new CharacterProject().ToJson() }) try { HeadProject.FromJson(s); } catch (InvalidDataException) { refused++; }
            HeadProject odd = HeadProject.FromJson(p.ToJson().Replace("\"Size\":70", "\"Size\":-5000").Replace("\"Shirt\":0", "\"Shirt\":77"));
            Check(refused == 4 && odd.Size == 30 && odd.Shirt == 5 && HeadProject.CleanName("Ünser Kopf_7!", 5) == "nserk", "Talking head: other files are refused, and odd numbers are put right");
            Check(p.FreeSound("hello") == "hello2" && p.FreeSound("A very long name") == "averylon" && p.FreeSound("???") == "line", "Talking head: every recording gets a sound name of its own");
        }

        private static void TestVoicesStay()
        {
            string path = Path.Combine(Path.GetTempPath(), "of_voices.msg");
            DialogueDocument Of(string s) { return DialogueDocument.Read("X.MSG", Encoding.GetEncoding(28591).GetBytes(s)); }
            File.WriteAllText(path, "{100}{abc}{Hello there.}\r\n{101}{def}{Old words.}\r\n{120}{ghi}{Good bye.}\r\n");
            DialogueDocument doc = DialogueVoices.Keep(Of("{100}{}{Hello there.}\r\n{101}{}{New words.}\r\n{102}{}{More.}\r\n{103}{}{Good bye.}\r\n"), path, out List<string> lost);
            Check(doc.Entries[0].Sound == "abc" && doc.Entries[1].Sound == "" && doc.Entries[2].Sound == "" && doc.Entries[3].Sound == "ghi"
                && lost.SequenceEqual(new[] { "def" }),
                "Dialogue designer: a line keeps its recorded voice under another number, and loses it when its words change");
            DialogueDocument odd = Of("{100}{}{x}\r\n");
            odd.Entries[0].Text = "Don\u2019t \u2014 please\u2026";
            DialogueDocument first = DialogueDocument.Read("X.MSG", odd.WriteBytes());
            first.Entries[0].Sound = "abc";
            File.WriteAllBytes(path, first.WriteBytes());
            Check(DialogueVoices.Keep(odd, path, out _).Entries[0].Sound == "abc", "Dialogue designer: a line with letters the game does not have keeps its voice, too");
            File.Delete(path);
        }
    }
}
