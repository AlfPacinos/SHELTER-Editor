using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Opens 3D models of every kind the editor knows as .glb, and finds the pictures that belong to them.</summary>
    public sealed class ModelFiles
    {
        /// <summary>The kinds of files, for the list of a folder.</summary>
        public const string Kinds = ".GLB|.FBX|.OBJ";
        private const int MostFiles = 4000;
        private static readonly string[] Clear = { "opacity", "hair", "lash", "alpha", "transp", "beard", "glass", "fringe" };
        private readonly string folder;
        private Dictionary<string, string> around;
        /// <summary>Pictures the model asks for that are not there.</summary>
        public readonly List<string> Missing = new List<string>();

        public ModelFiles(string folder) { this.folder = folder; }

        /// <summary>The model as .glb bytes. "missing" names the pictures that were not found.</summary>
        public static byte[] Open(string path, out List<string> missing)
        {
            missing = new List<string>();
            var info = new FileInfo(path);
            if (info.Length > ModelFile.MaxBytes * 2L) throw new InvalidDataException("This model is too large: more than 128 MB.");
            byte[] data = File.ReadAllBytes(path);
            var files = new ModelFiles(info.DirectoryName);
            string kind = info.Extension.ToUpperInvariant();
            byte[] glb = kind == ".FBX" ? FbxModel.ToGlb(data, files) : kind == ".OBJ" ? ObjModel.ToGlb(data, files) : data;
            missing = files.Missing.Distinct().ToList();
            return glb;
        }

        /// <summary>Names that artists give to materials with see-through parts.</summary>
        public static bool LooksClear(string name) { return Clear.Any(c => (name ?? "").IndexOf(c, StringComparison.OrdinalIgnoreCase) >= 0); }

        /// <summary>
        /// A file the model names. The path in the model is mostly that of the artist's own computer, so only its name counts: it is
        /// looked for beside the model, in the folders there, and in the folders beside those.
        /// </summary>
        public byte[] Find(string name)
        {
            name = (name ?? "").Trim().Trim('"').Replace('\\', '/');
            name = name.Substring(name.LastIndexOf('/') + 1);
            if (name.Length == 0) return null;
            if (around == null) Look();
            string bare = Path.GetFileNameWithoutExtension(name);
            string found = new[] { name, bare + ".png", bare + ".jpg", bare + ".jpeg", bare + ".tga", bare + ".bmp" }.FirstOrDefault(around.ContainsKey);
            if (found == null) { Missing.Add(name); return null; }
            string path = around[found];
            return new FileInfo(path).Length > ModelFile.MaxBytes ? null : File.ReadAllBytes(path);
        }

        private void Look()
        {
            around = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var places = new List<string> { folder };
            void Inside(string of) { try { places.AddRange(Directory.GetDirectories(of).Take(40)); } catch (Exception ex) when (ex is IOException
                || ex is UnauthorizedAccessException) { } }
            Inside(folder);
            string above = Path.GetDirectoryName(folder);
            // Beside the folder only those that sound like pictures: above can be anything, such as Downloads.
            if (!string.IsNullOrEmpty(above))
            {
                int before = places.Count;
                Inside(above);
                places.RemoveAll(p => places.IndexOf(p) >= before && Path.GetFileName(p).IndexOf("tex", StringComparison.OrdinalIgnoreCase) < 0
                    && Path.GetFileName(p).IndexOf("image", StringComparison.OrdinalIgnoreCase) < 0);
            }
            foreach (string p in places)
            {
                try { foreach (string f in Directory.EnumerateFiles(p)
                    .Take(MostFiles)) if (!around.ContainsKey(Path.GetFileName(f))) around[Path.GetFileName(f)] = f; }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }
            }
        }
    }
}
