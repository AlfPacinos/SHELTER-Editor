using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>The order of a project's sources: a mod has to stand above the game it changes, or the lists of the game hide what the mod adds.</summary>
    public static class ProjectOrder
    {
        /// <summary>The place of the game that stands above the mod at this place and hides it; -1 when there is none.</summary>
        public static int GameAbove(IList<string> sources, int at)
        {
            string mod = sources[at];
            if (GameFolder.Holds(mod))
            {
                // A mod with a folder of its own that is started with the master.dat of its game.
                if (!GameFolder.IsModOfAnother(mod)) return -1;
                string game = Path.GetDirectoryName(GameFolder.MasterOf(mod));
                for (int i = 0; i < at; i++) if (GameFileSystem.SameFolder(sources[i], game)) return i;
                return -1;
            }
            if (!GameFolder.IsMod(mod)) return -1;
            for (int i = 0; i < at; i++) if (GameFolder.Holds(sources[i]) && !GameFolder.IsModOfAnother(sources[i])) return i;
            return -1;
        }

        /// <summary>The same sources with every mod above its game. The rest keeps its order.</summary>
        public static List<string> Repaired(IEnumerable<string> sources)
        {
            var all = sources.ToList();
            for (int i = 0; i < all.Count; i++)
            {
                int above = GameAbove(all, i);
                if (above < 0) continue;
                string mod = all[i];
                all.RemoveAt(i);
                all.Insert(above, mod);
            }
            return all;
        }
    }
}
