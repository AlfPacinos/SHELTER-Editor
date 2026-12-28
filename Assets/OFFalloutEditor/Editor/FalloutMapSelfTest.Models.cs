using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Self tests for characters from 3D models: the file, the joints, the moves and the finished character.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestModels(GameFileSystem vfs, GameArt art)
        {
            byte[] glb = Resources.Load<TextAsset>("ExampleBody").bytes;
            Check(Resources.Load<TextAsset>("CritterMovesLicence") != null && ModelRecipe.All.All(r => CritterCodes.Find(r.Code) != null)
                && CritterCodes.All.All(m => m.Group == CritterCodes.Deaths || ModelRecipe.Of(m.Code) != null), "3D models: " + ModelRecipe.All.Count() + " moves are known, all but the bloody deaths, and the licence of the moves comes along");
            string[] own = ModelRecipe.All.Select(r => r.Code).Except(new[] { "bo", "bp", "ra", "rb", "ro", "rp" }).ToArray();
            var none = new[] { "m-", "f-" }.SelectMany(s => own.Select(c => s + c)).Where(n => !ModelMaker.Moves.Has(n)).ToList();
            var frames = own.Where(c => c != "kl" && c != "aa" && none.Count == 0
                && Mathf.RoundToInt(ModelMaker.Moves.Length("m-" + c) * 30) + 1 != ModelRecipe.Of(c).Frames).ToList();
            Check(none.Count == 0 && frames.Count == 0, "3D models: a man and a woman have every move, with the frames of the game " + string.Join(" ", none.Concat(frames).Take(8)));
            TestModelFiles(glb);
            TestOddModels();
            TestModelJoints(glb);
            TestModelForms(glb, vfs, art);
            TestModelMoves(glb, vfs, art);
            TestModelSetup(glb, vfs, art);
        }

        /// <summary>Files that are cut off or have wrong bytes in them give a message and nothing worse.</summary>
        private static void TestModelFiles(byte[] glb)
        {
            var wrong = new List<string>();
            int refused = 0;
            void Try(byte[] b, string what)
            {
                try { new ModelBody(ModelFile.Read(b, x => null), 0, false).Attach(true); }
                catch (InvalidDataException) { refused++; }
                catch (Exception ex) { wrong.Add(what + ": " + ex.GetType().Name); }
            }
            for (int i = 0; i < 12; i++) Try(glb.Take(glb.Length * i / 12).ToArray(), "cut at " + i);
            var dice = new System.Random(5);
            for (int i = 0; i < 40; i++)
            {
                byte[] b = (byte[])glb.Clone();
                // The first part is the text that describes the model; the rest are its numbers.
                int text = BitConverter.ToInt32(b, 12);
                for (int k = 0; k < 6; k++) b[i % 2 == 0 ? 20 + dice.Next(text) : 28 + text + dice.Next(b.Length - text - 28)] = (byte)dice.Next(256);
                Try(b, "bytes " + i);
            }
            Try(new byte[0], "empty");
            Try(null, "nothing");
            Check(wrong.Count == 0 && refused >= 14, "3D models: damaged files are refused with a message (" + refused + ")" + (wrong.Count > 0 ? " WRONG: " + string.Join(", ", wrong.Take(5)) : ""));
        }

        private static void TestModelJoints(byte[] glb)
        {
            ModelFile file = ModelMaker.Read(glb);
            ModelBody known = new ModelBody(file, 0, false), guessed;
            file = ModelMaker.Read(glb);
            file.PointNodes = null;
            file.PointWeights = null;
            file.Bones.Clear();
            guessed = new ModelBody(file, 0, false);
            float worst = ModelBones.Dots.Max(d => (known.Joints[d] - guessed.Joints[d]).Length());
            Check(known.OwnSkeleton && !guessed.OwnSkeleton && worst < 0.12f, "3D models: the joints of a body without a skeleton are found (at most " + (worst * 100).ToString("0") + "% of its height off)");
            System.Numerics.Vector3 left = guessed.Joints[ModelBones.ForeL], right = guessed.Joints[ModelBones.ForeR];
            guessed.Move(ModelBones.ForeL, left + new System.Numerics.Vector3(0.02f, 0.03f, 0), true);
            System.Numerics.Vector3 now = guessed.Joints[ModelBones.ForeR];
            Check(Math.Abs(now.Y - (left.Y + 0.03f)) < 0.001f && Math.Abs(now.X + left.X + 0.02f) < 0.001f && now != right, "3D models: dragging the left elbow moves the right one too");
        }

        private static void TestModelMoves(byte[] glb, GameFileSystem vfs, GameArt art)
        {
            var setup = new ModelSetup { Weapons = "h" };
            var maker = new ModelMaker(setup.Body(ModelMaker.Read(glb)), setup, art.PaletteArgb, setup.Codes());
            maker.Wait();
            var p = new CharacterProject { Name = "Example", ArtName = "hmexam" };
            p.Model = setup;
            byte[] own = p.Keep(new byte[] { 1 }) == "" ? null : FrmBytes(vfs);
            p.Files.Add(new CharacterFile { Name = "aq.frm", Picture = p.Keep(own) });
            int n = maker.Error.Length > 0 ? 0 : maker.Put(p);
            Check(n == setup.Codes().Count - 1 && p.Bytes(p.Files.First(f => f.Name == "aq.frm").Picture).SequenceEqual(own),
                "3D models: " + n + " moves are made, and a move the user brought stays" + (maker.Error.Length > 0 ? " " + maker.Error : ""));
            if (n == 0) return;
            var set = new CharacterSet(p, new SpriteSheet(art.PaletteArgb), id => null, c => null);
            var bad = new List<string>();
            foreach (string code in p.Model.Made)
            {
                FrmAnimation a = set.Find(code), game = CritterPlace.ReadPlaced(vfs, "hmjmps", code);
                if (a == null) { bad.Add(code + " missing"); continue; }
                if (game != null && a.Count != game.Count) bad.Add(code + " has " + a.Count + " frames, the game " + game.Count);
                if (a.Dirs.Distinct().Count() != 6) bad.Add(code + " lacks a side");
                if (a.Dirs.Any(d => d.Any(f => f.Pixels.Any(b => b > 228) || f.Pixels.Count(b => b > 0) < 300))) bad.Add(code + " has wrong colours or is nearly empty");
            }
            Check(bad.Count == 0, "3D models: each move has six sides, the frames of the game and colours that do not glow" + (bad.Count > 0 ? " WRONG: " + string.Join(", ", bad.Take(6)) : ""));
            int tall = set.Find("aa").Dirs[2][0].Height;
            // The coloured pixels in their order; the empty edges around them may differ.
            string Drawn(FrmFrame f) { return string.Join(" ", f.Pixels.Where(b => b != 0)); }
            bool Same(string fall, string body)
            {
                return Enumerable.Range(0, 6).All(d =>
                {
                    FrmFrame last = set.Find(fall).Dirs[d].Last(), lies = set.Find(body).Dirs[d][0];
                    return Drawn(last) == Drawn(lies);
                });
            }
            var falls = new[] { ("ba", "ra"), ("bb", "rb") }.Where(f => !Same(f.Item1, f.Item2)).ToList();
            Check(tall > 50 && tall < 75 && falls.Count == 0, "3D models: it is as tall as a person of the game (" + tall + "), and lies as it fell" + string.Join(" ", falls.Select(f => f.Item1)));
            int Way(string c) { return set.Find(c).Dirs[1].Sum(f => f.OffsetX); }
            Check(Way("ab") == ModelMaker.WalkStep && Way("at") == ModelMaker.RunStep && Way("hb") == ModelMaker.WalkStep, "3D models: walking and running go as far as a person of the game");
            Check(set.Problems().Count == 0 && set.HasWeapon, "3D models: the character is ready for the game with its weapon" + string.Join(" / ", set.Problems()));
            // A picture of the user under the made ones: the next move begins where his ends.
            CharacterFile fall = p.Files.First(f => f.Name == "ba.frm"), rise = p.Files.First(f => f.Name == "cj.frm");
            Vector2Int before = FrmPlace(set.Files()["cj.frm"]);
            string ours = fall.Picture;
            fall.Picture = p.Keep(CritterPlace.Shift(set.Find("ba"), Enumerable.Repeat(new Vector2Int(20, 7), 6).ToArray()).Write());
            Vector2Int after = FrmPlace(new CharacterSet(p, new SpriteSheet(art.PaletteArgb), id => null, c => null).Files()["cj.frm"]);
            fall.Picture = ours;
            Check(before - after == new Vector2Int(20, 7) && rise != null, "3D models: a move joins the one before it, also when that is a picture of the user (" + (before - after) + ")");
            p.Sheets.Add(new CharacterSheet { Code = "hj", Picture = own.Length.ToString() });
            CharacterSource.Remove(p, "hj");
            bool stays = p.Sheets.Count == 0 && p.Files.Any(f => f.Name == "hj.frm");
            CharacterSource.Remove(p, "hj");
            var gap = new CharacterSet(p, new SpriteSheet(art.PaletteArgb), id => null, c => null);
            Check(stays && !p.Model.Made.Contains("hj") && gap.Problems().Count == 1, "3D models: taking a PNG away brings the made move back, and a gap in a weapon is told");
            p.Model.Weapons = "";
            var less = new ModelMaker(setup.Body(ModelMaker.Read(glb)), setup, art.PaletteArgb, new List<string> { "aa" });
            less.Wait();
            less.Put(p);
            Check(p.Files.Count == 2 && p.Files.Any(f => f.Name == "aa.frm"), "3D models: making it again without a weapon takes the old moves away");
        }

        private static Vector2Int FrmPlace(byte[] frm) { FrmFrame f = FrmAnimation.Read(frm).Dirs[2][0]; return new Vector2Int(f.ArtOffsetX, f.ArtOffsetY); }

        private static byte[] FrmBytes(GameFileSystem vfs) { return vfs.ReadFile("art/critters/hmjmpsaq.frm"); }

        private static void TestModelSetup(byte[] glb, GameFileSystem vfs, GameArt art)
        {
            var p = new CharacterProject { Name = "Example", ArtName = "hmexam" };
            p.Model.Model = p.Keep(glb);
            ModelBody b = p.Model.Bare(ModelMaker.Read(glb));
            b.Move(ModelBones.HandL, new System.Numerics.Vector3(0.3f, 0.5f, 0), false);
            p.Model.Keep(b);
            p.Model.Brightness = 140;
            CharacterProject back = CharacterProject.FromState(p.State(), p);
            string path = Path.Combine(Path.GetTempPath(), "of_model_" + Guid.NewGuid().ToString("N").Substring(0, 8) + CharacterProject.Extension);
            try
            {
                CharacterLibrary.Write(p, path, true);
                CharacterProject read = CharacterLibrary.Read(path);
                Check(back.Model.BodyKey() == p.Model.BodyKey() && read.Model.BodyKey() == p.Model.BodyKey() && read.Model.Brightness == 140
                    && read.Bytes(read.Model.Model).SequenceEqual(glb)
                    && read.Model.Bare(ModelMaker.Read(glb)).Joints[ModelBones.HandL] == b.Joints[ModelBones.HandL], "3D models: the model and its joints are saved with the character");
            }
            finally { if (File.Exists(path)) File.Delete(path); }
        }
    }
}
