using System;
using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The people that come with the editor: whole bodies with a skeleton and a face that moves, for critters and talking heads.</summary>
    public static class ReadyPeople
    {
        public static readonly string[] Names =
        {
            "Man with a beanie", "Man with a grey beard", "Old man", "Worker with a cap", "Man with a hood", "Young man",
            "Woman with short hair", "Woman with dark hair", "Woman with glasses"
        };

        private static readonly string[] Files = { "beani", "greyb", "oldmn", "workr", "hoodm", "yngmn", "shorw", "darkw", "glasw" };

        /// <summary>A short file name of its own for each of them, and for any other name what the caller makes of it.</summary>
        public static string FileOf(string name, Func<string, string> other)
        {
            int i = Array.IndexOf(Names, name);
            return i < 0 ? other(name) : Files[i];
        }

        public static bool IsWoman(int i) { return Names[i].StartsWith("Woman", StringComparison.Ordinal); }

        /// <summary>The model as .glb bytes.</summary>
        public static byte[] Model(int i)
        {
            using (var packed = new GZipStream(new MemoryStream(Resources.Load<TextAsset>("ReadyPerson" + (i + 1)).bytes), CompressionMode.Decompress))
            using (var all = new MemoryStream())
            {
                packed.CopyTo(all);
                return all.ToArray();
            }
        }

        /// <summary>Writes all people as .glb files into a folder of their own, with their licence. A file that is there stays as it is.</summary>
        public static string SaveAll(string folder, out int written)
        {
            string at = Path.Combine(folder, "SHELTER practice models");
            Directory.CreateDirectory(at);
            written = 0;
            for (int i = 0; i < Names.Length; i++)
            {
                string file = Path.Combine(at, Names[i] + ".glb");
                if (File.Exists(file)) continue;
                File.WriteAllBytes(file, Model(i));
                written++;
            }
            File.WriteAllText(Path.Combine(at, "Licence.txt"), Resources.Load<TextAsset>("ReadyPeopleLicence").text);
            return at;
        }

        /// <summary>The faces of all, one beside the other.</summary>
        public static Texture2D Faces()
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            t.LoadImage(Resources.Load<TextAsset>("ReadyFaces").bytes);
            return t;
        }
    }
}
