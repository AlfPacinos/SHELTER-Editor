using System;
using System.Collections.Generic;
using System.Linq;
using V3 = System.Numerics.Vector3;

namespace OFFalloutEditor
{
    /// <summary>Self tests for the build and the colours of a person made from a 3D model.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestModelForms(byte[] glb, GameFileSystem vfs, GameArt art)
        {
            ModelBody b = new ModelSetup().Body(ModelMaker.Read(glb));
            bool same = new ModelForm().Shape(b).Points.SequenceEqual(b.Points);
            ModelForm strong = ModelForm.Strong(0);
            ModelBody s = strong.Shape(b);
            float off = 0;
            foreach (int d in ModelBones.Dots) off = Math.Max(off, (strong.Bare(s.Joints[d], d, b.Joints) - b.Joints[d]).Length());
            float Span(ModelBody m) { return m.Points.Max(p => p.X) - m.Points.Min(p => p.X); }
            float tall = Math.Abs(s.Points.Max(p => p.Y) - b.Points.Max(p => p.Y));
            bool sound = s.Points.All(p => Math.Abs(p.X) < 2 && !float.IsNaN(p.X + p.Y + p.Z)) && s.Normals.All(n => Math.Abs(n.Length() - 1) < 0.01f);
            Check(ReadyPeople.Names.Select(n => CharacterProject.ArtNameFor(0, ReadyPeople.FileOf(n, x => x)))
                .Distinct().Count() == ReadyPeople.Names.Length, "Ready people: each has a file name of its own");
            Check(same && Span(s) > Span(b) && tall < 0.02f && sound && off < 0.001f, "3D models: a strong build is broader and as tall, and a dot on it goes back to its joint ("
                + Span(b).ToString("0.00") + " to " + Span(s).ToString("0.00") + ", " + off.ToString("0.0000") + " off)");

            uint[] palette = art.PaletteArgb;
            ModelTone game = ModelTone.OfGame(vfs, palette);
            var setup = new ModelSetup { Brightness = 60, Contrast = 200, Colour = 10 };
            var actor = new ModelActor(b, ModelMaker.Moves, setup.Style);
            FrmAnimation Stand(ModelSetup t) { return ModelMaker.Make(actor, ModelMaker.Render(t.Look(), palette), "aa"); }
            ModelTone.Match(setup, game, Stand, palette);
            setup.Shadow = false;
            ModelTone now = ModelTone.Of(Stand(setup).Dirs.Select(d => d[0]), palette);
            Check(game.Known && Math.Abs(now.Light / game.Light - 1) < 0.12f, "3D models: the colours are matched to the people of the game (light " + now.Light.ToString("0.00") + " and "
                + game.Light.ToString("0.00") + ", contrast " + now.Rough.ToString("0.00") + " and " + game.Rough.ToString("0.00") + ")");
        }
    }
}
