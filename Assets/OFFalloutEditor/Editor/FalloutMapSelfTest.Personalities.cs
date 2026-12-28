using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self tests for the personalities of talking heads, and for the eyes that are read from a model.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestPersonalities(HeadProject p, HeadBuild b, GameArt art)
        {
            var seen = new Dictionary<string, string>();
            var same = new List<string>();
            foreach (HeadManner m in HeadManner.All)
                foreach (string f in new[] { "gf1", "nf1", "bf1" })
                {
                    // The poses are enough to compare: the pictures are drawn from nothing else.
                    string key = f + string.Join("|", HeadActs.Poses(f, b.Head, 1, 1, 1, m).Select(PoseText));
                    if (seen.TryGetValue(key, out string other)) same.Add(m.Name + " waits as " + other + " in " + f); else seen[key] = m.Name;
                }
            HeadManner before = p.Manner;
            p.Manner = HeadManner.All[1].Copy();
            var maker = new HeadMaker(b.Head, p, art.PaletteArgb, "commanding", "np");
            maker.Wait();
            p.Manner = before;
            if (!maker.Done || maker.Error.Length > 0 || maker.Finished != 117) same.Add("the pictures of Commanding: " + maker.Error);
            Check(same.Count == 0, "Personalities: all " + HeadManner.All.Length + " act in their own way in every mood " + string.Join("; ", same));

            string folder = Path.Combine(Path.GetTempPath(), "of_personalities");
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            var own = new HeadManners(folder);
            HeadManner mine = HeadManner.All[1].Copy();
            mine.Usual[0] = 44;
            own.Save(mine, "The Boss: 1/2");
            HeadManner back = new HeadManners(folder).Items.SingleOrDefault();
            bool kept = back != null && back.Name == "The Boss: 1/2" && back.Usual[0] == 44 && HeadManner.All[1].Usual[0] != 44 && back.Waits.SequenceEqual(mine.Waits);
            if (back != null) own.Delete(own.Items[0]);
            Check(kept && new HeadManners(folder).Items.Count() == 0, "Personalities: an own one is kept over a restart, changes no ready one, and can be deleted");
            Directory.Delete(folder, true);
        }

        private static string PoseText(HeadPose p)
        {
            return string.Join(",", p.Shapes.OrderBy(s => s.Key, StringComparer.Ordinal).Select(s => s.Key + s.Value.ToString("0.000"))
                .Concat(new[] { p.Aside, p.Down, p.Tilt, p.EyesAside, p.EyesDown }.Select(v => v.ToString("0.000"))));
        }

        /// <summary>The dots sit on the eyes of the people that come with the editor, without anybody moving them.</summary>
        private static void TestReadyEyes()
        {
            int read = 0;
            var off = new List<string>();
            for (int i = 0; i < ReadyPeople.Names.Length; i++)
            {
                ModelFile m = ModelMaker.Read(ReadyPeople.Model(i));
                HeadBuild b = HeadBuild.Make(HeadBuild.Face, m, null, null, false, null, "eyes" + i);
                if (EyeOpening.Dots(m, b.Place) == null || !EyeBalls.Find(m.Points, m.Triangles, out EyeBalls.Ball one, out EyeBalls.Ball two)) continue;
                read++;
                System.Numerics.Vector3 a = b.Place.In(one.At), c = b.Place.In(two.At);
                if (a.X < c.X) (a, c) = (c, a);
                foreach (var side in new[] { (At: a, From: 0), (At: c, From: HeadDots.Sides) })
                {
                    float x = (b.Dots[side.From + HeadDots.EyeIn].X + b.Dots[side.From + HeadDots.EyeOut].X) / 2,
                        y = (b.Dots[side.From + HeadDots.EyeTop].Y + b.Dots[side.From + HeadDots.EyeLow].Y) / 2;
                    if (Math.Abs(x - side.At.X) > 0.06f || Math.Abs(y - side.At.Y) > 0.06f) off.Add(ReadyPeople.Names[i] + " " + (x -
                        side.At.X).ToString("0.00") + ", " + (y - side.At.Y).ToString("0.00"));
                }
            }
            Check(read >= ReadyPeople.Names.Length - 1 && off.Count == 0, "Face dots: the eyes of " + read + " of " + ReadyPeople.Names.Length + " ready people are found by themselves " + string.Join("; ", off));
        }
    }
}
