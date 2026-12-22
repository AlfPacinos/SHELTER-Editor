using System.IO;

namespace OFFalloutEditor
{
    /// <summary>The mark in a critter's prototype that lets the player trade with it.</summary>
    public static class TradeFlag
    {
        private const int At = 0x2F, Mark = 2;

        private static string FileOf(ProtoInfo p) { return "proto/critters/" + p.FileName; }

        public static bool Has(GameFileSystem fs, ProtoInfo p) { byte[] d = fs.ReadFile(FileOf(p)); return d != null && d.Length > At && (d[At] & Mark) != 0; }

        public static void Set(GameFileSystem fs, ProtoInfo p)
        {
            byte[] d = fs.ReadFile(FileOf(p));
            if (d == null || d.Length <= At) throw new InvalidDataException("The prototype " + FileOf(p) + " cannot be read.");
            d = (byte[])d.Clone();
            d[At] |= Mark;
            GameList.Write(fs, FileOf(p), d, true, GameList.MustBeReadOnly(FileOf(p)));
        }
    }
}
