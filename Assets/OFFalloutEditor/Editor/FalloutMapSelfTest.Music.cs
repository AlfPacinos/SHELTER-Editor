using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>Self tests for the music of a map, in a copy of the text of maps.txt: the game's own file is never written.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestMapMusic(GameFileSystem vfs)
        {
            string text = Encoding.GetEncoding(28591).GetString(vfs.ReadFile(MapMusic.ListPath));
            var list = new MapMusic(text);
            Check(list.Text == text && list.Of("DESERT1.MAP") == "07desert" && list.IndexOf("desert1") == 0 && list.IndexOf("NOTHERE.MAP") == -1, "The music of a map is read from maps.txt, and the file stays the same when nothing changes");
            string[] before = text.Split('\n');
            list.Set("DESERT1.MAP", "17arroyo");
            string[] after = list.Text.Split('\n');
            int changed = before.Length != after.Length ? -1 : Enumerable.Range(0, before.Length).Count(i => before[i] != after[i]);
            Check(changed == 1 && new MapMusic(list.Text).Of("DESERT1.MAP") == "17arroyo" && list.Of("DESERT2.MAP") == "07desert", "Setting the music changes one line and no other map (" + changed + " lines)");
            list.Set("DESERT1.MAP", "");
            bool none = list.Of("DESERT1.MAP") == "";
            list.Set("DESERT1.MAP", "07desert");
            Check(none && list.Text.Split('\n').Length == before.Length && list.Of("DESERT1.MAP") == "07desert", "Music can be taken away and set again");
            int count = 0;
            while (text.Contains("[Map " + count.ToString("000") + "]")) count++;
            int index = list.Add("NEWCAVE.MAP");
            list.Set("NEWCAVE.MAP", "14necro");
            var again = new MapMusic(list.Text);
            var world = new WorldMapEntryProbe(list.Text);
            Check(index == count && again.IndexOf("NEWCAVE.MAP") == count && again.Of("NEWCAVE.MAP") == "14necro" && again.Of("DESERT2.MAP") == "07desert" && world.Numbers == count + 1, "A new map goes to the end of the list, with the next number (" + index + ")");
            const string odd = "[Map 000]\nlookup_name=A\nmap_name=a\nmusic=one ; note\nmusic=two\n[Map 002]\nlookup_name=C\nmap_name=c\n";
            var small = new MapMusic(odd);
            Check(small.Of("a.map") == "two" && small.IndexOf("C.MAP") == -1 && small.Add("C.MAP") == 1, "The last of two music lines counts, and a map after a gap in the numbers is not known to the game");
        }

        /// <summary>Counts the numbered entries the way the game does.</summary>
        private sealed class WorldMapEntryProbe
        {
            public readonly int Numbers;
            public WorldMapEntryProbe(string text) { while (text.Contains("[Map " + Numbers.ToString("000") + "]")) Numbers++; }
        }
    }
}
