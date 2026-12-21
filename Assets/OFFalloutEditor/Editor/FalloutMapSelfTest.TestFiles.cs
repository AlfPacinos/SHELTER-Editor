using System.IO;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>Writes the small game files the self tests use.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void WriteTestDat(string path, params string[] namesAndText)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (var ms = new MemoryStream())
            {
                using (var w = new BinaryWriter(ms, Encoding.ASCII, true))
                {
                    int count = namesAndText.Length / 2;
                    var offsets = new int[count];
                    var sizes = new int[count];
                    for (int i = 0; i < count; i++)
                    {
                        byte[] data = Encoding.ASCII.GetBytes(namesAndText[i * 2 + 1]);
                        offsets[i] = (int)ms.Position;
                        sizes[i] = data.Length;
                        w.Write(data);
                    }
                    int treeStart = (int)ms.Position;
                    w.Write(count);
                    for (int i = 0; i < count; i++)
                    {
                        byte[] name = Encoding.ASCII.GetBytes(namesAndText[i * 2].ToLowerInvariant());
                        w.Write(name.Length);
                        w.Write(name);
                        w.Write((byte)0);
                        w.Write(sizes[i]);
                        w.Write(sizes[i]);
                        w.Write(offsets[i]);
                    }
                    int treeSize = (int)ms.Position - treeStart;
                    int archiveSize = (int)ms.Position + 8; // archive size includes the 8-byte footer
                    w.Write(treeSize);
                    w.Write(archiveSize);
                }
                File.WriteAllBytes(path, ms.ToArray());
            }
        }

        private static void WriteTestText(string path, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, text, Encoding.ASCII);
        }
    }
}
