using System.Collections.Generic;

namespace OFFalloutEditor
{
    public sealed partial class GameArt
    {
        /// <summary>Inventory pictures: small pictures that are not on maps, so nothing else needs them.</summary>
        public const int InventoryArt = 7;

        /// <summary>The names in an art list, by number. Empty for a type that is not loaded.</summary>
        public IList<string> ListOf(int type) { return type >= 0 && type < lists.Length ? lists[type] : new List<string>(); }

        /// <summary>The file name of a picture without folder and ending, or "" when there is none.</summary>
        public string NameOf(int fid)
        {
            string path = fid == -1 ? null : ResolveObjectArt(fid);
            return path == null || !vfs.FileExists(path) ? "" : System.IO.Path.GetFileNameWithoutExtension(path);
        }
    }
}
