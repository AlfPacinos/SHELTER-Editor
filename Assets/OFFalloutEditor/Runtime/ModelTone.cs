using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// How light, how rough and how colourful a figure is. The people of the game are the measure: a model gets the brightness,
    /// contrast and colour that bring its pictures to the same numbers.
    /// </summary>
    public struct ModelTone
    {
        /// <summary>Different clothes and both sexes, so that no single jumpsuit decides.</summary>
        public static readonly string[] People = { "hmjmps", "hfjmps", "hmmaxx", "hmlthr", "nmwarr", "nfpeas" };
        public float Light, Rough, Colour;
        public bool Known;

        public static ModelTone Of(IEnumerable<FrmFrame> frames, uint[] palette)
        {
            double sum = 0, square = 0, colour = 0;
            int n = 0;
            foreach (FrmFrame f in frames)
                foreach (byte p in f.Pixels)
                {
                    if (p == 0) continue;
                    uint c = palette[p];
                    float r = (c >> 16 & 255) / 255f, g = (c >> 8 & 255) / 255f, b = (c & 255) / 255f, light = r * 0.3f + g * 0.59f + b * 0.11f;
                    // The shadow on the ground is as dark as this.
                    if (light < 0.06f) continue;
                    sum += light;
                    square += light * light;
                    colour += Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b));
                    n++;
                }
            if (n < 50) return default;
            double middle = sum / n;
            return new ModelTone { Known = true, Light = (float)middle, Rough = (float)Math.Sqrt(Math.Max(0, square / n - middle * middle)),
                Colour = (float)(colour / n) };
        }

        /// <summary>The people of the open game while they stand.</summary>
        public static ModelTone OfGame(GameFileSystem fs, uint[] palette)
        {
            var frames = People.Select(p => CritterPlace.ReadPlaced(fs, p, "aa")).Where(a => a != null).SelectMany(a => a.Dirs
                .Where(d => d != null).Select(d => d[0]));
            return Of(frames, palette);
        }

        /// <summary>Sets the three sliders. "stand" draws the model with the setup it is given.</summary>
        public static void Match(ModelSetup m, ModelTone game, Func<ModelSetup, FrmAnimation> stand, uint[] palette)
        {
            if (!game.Known) return;
            var t = new ModelSetup { Height = m.Height, Form = m.Form, Shadow = false, Brightness = 120, Contrast = 110, Colour = 100 };
            float light = t.Brightness, rough = t.Contrast, colour = t.Colour;
            for (int i = 0; i < 14; i++)
            {
                ModelTone now = Of(stand(t).Dirs.Select(d => d[0]), palette);
                if (!now.Known) { light = Math.Min(250, light * 1.5f); t.Brightness = (int)light; continue; }
                light = Step(light, game.Light / now.Light, 50, 250);
                rough = Step(rough, game.Rough / Math.Max(0.01f, now.Rough), 60, 170);
                colour = Step(colour, game.Colour / Math.Max(0.01f, now.Colour), 40, 170);
                t.Brightness = (int)Math.Round(light);
                t.Contrast = (int)Math.Round(rough);
                t.Colour = (int)Math.Round(colour);
            }
            m.Brightness = t.Brightness;
            m.Contrast = t.Contrast;
            m.Colour = t.Colour;
        }

        private static float Step(float was, float much, float low, float high) { return Math.Clamp(was * MathF.Pow(much, 0.7f), low, high); }
    }
}
