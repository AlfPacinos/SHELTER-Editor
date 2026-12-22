using System;
using System.Collections.Generic;
using System.IO;

namespace OFFalloutEditor
{
    public sealed class FrmFrame
    {
        public int Width;
        public int Height;
        public byte[] Pixels;
        public int OffsetX;
        public int OffsetY;
        public int ArtOffsetX;
        public int ArtOffsetY;
        public string Path = "";
        public int Direction;
    }

    /// <summary>
    /// Reads Fallout palettes and FRM art without using Unity APIs, so the same code runs in the editor and in standalone builds.
    /// </summary>
    public sealed partial class GameArt
    {
        private readonly GameFileSystem vfs;
        private readonly List<string>[] lists = new List<string>[8];
        private readonly Dictionary<int, string> tilePathCache = new Dictionary<int, string>();
        private readonly Dictionary<int, string> objectPathCache = new Dictionary<int, string>();
        private readonly Dictionary<string, FrmFrame> frameCache = new Dictionary<string, FrmFrame>(StringComparer.OrdinalIgnoreCase);
        private readonly Queue<string> frameCacheOrder = new Queue<string>();
        private const long FrameCacheByteLimit = 64L * 1024 * 1024;
        private long frameCacheBytes;

        public bool Ready { get; private set; }
        public uint[] PaletteArgb { get; private set; }

        public GameArt(GameFileSystem vfs)
        {
            this.vfs = vfs;
            for (int i = 0; i < lists.Length; i++) lists[i] = new List<string>();
            LoadPalette();
            LoadLists();
            Ready = lists[4].Count > 0 || lists[1].Count > 0 || lists[2].Count > 0;
        }

        public void Dispose() { }

        /// <summary>Reads the tile and object art a map uses, so the first draw is fast.</summary>
        public void Preload(FalloutMap map)
        {
            if (!Ready || map == null) return;
            for (int elevation = 0; elevation < MapConstants.ElevationCount; elevation++)
            {
                uint[] tiles = map.Tiles[elevation];
                if (tiles == null) continue;
                foreach (uint value in tiles)
                {
                    int floorId = (int)(value & 0x0FFF);
                    if (floorId != 0 && floorId != MapConstants.NoTile) GetTileFrame(floorId);
                    int roofId = (int)((value >> 16) & 0x0FFF);
                    if (roofId != 0 && roofId != MapConstants.NoTile) GetTileFrame(roofId);
                }
                foreach (MapObject obj in map.Objects[elevation])
                {
                    if (obj != null) GetObjectFrame(obj.Fid, obj.Rotation, obj.Frame);
                }
            }
        }

        public string ResolveTileArt(int tileId)
        {
            if (tileId <= 0) return null;
            string cached;
            if (tilePathCache.TryGetValue(tileId, out cached)) return string.IsNullOrEmpty(cached) ? null : cached;
            var list = lists[4];
            if (tileId >= list.Count) { tilePathCache[tileId] = ""; return null; }
            string token = CleanToken(list[tileId]);
            if (string.IsNullOrEmpty(token) || token.StartsWith("reserved", StringComparison.OrdinalIgnoreCase))
            {
                tilePathCache[tileId] = "";
                return null;
            }
            if (!token.EndsWith(".frm", StringComparison.OrdinalIgnoreCase)) token += ".frm";
            string path = "art/tiles/" + token.ToLowerInvariant();
            tilePathCache[tileId] = path;
            return path;
        }

        public string ResolveObjectArt(int fid)
        {
            string cached;
            if (objectPathCache.TryGetValue(fid, out cached)) return string.IsNullOrEmpty(cached) ? null : cached;
            int type = (fid >> 24) & 0x0F;
            int index = fid & 0x0FFF;
            if (type < 0 || type > 5 && type != InventoryArt || index < 0)
            {
                objectPathCache[fid] = "";
                return null;
            }
            var list = lists[type];
            if (index >= list.Count)
            {
                objectPathCache[fid] = "";
                return null;
            }
            string token = CleanToken(list[index]);
            if (string.IsNullOrEmpty(token) || token.StartsWith("reserved", StringComparison.OrdinalIgnoreCase))
            {
                objectPathCache[fid] = "";
                return null;
            }

            string folder = ArtFolder(type);
            string fileName;
            if (type == 1)
            {
                int comma = token.IndexOf(',');
                if (comma >= 0) token = token.Substring(0, comma).Trim();
                int anim = (fid >> 16) & 0xFF;
                int weapon = (fid >> 12) & 0x0F;
                char primaryWeapon;
                char primaryAnim;
                if (anim == 0) { primaryWeapon = weapon == 0 ? 'a' : (char)('d' + Math.Min(10, weapon) - 1); primaryAnim = 'a'; }
                else if (anim == 1) { primaryWeapon = weapon == 0 ? 'a' : (char)('d' + Math.Min(10, weapon) - 1); primaryAnim = 'b'; }
                else if (anim >= 20 && anim <= 35) { primaryWeapon = 'b'; primaryAnim = (char)('a' + anim - 20); }
                else if (anim >= 48 && anim <= 63) { primaryWeapon = 'r'; primaryAnim = (char)('a' + anim - 48); }
                else { primaryWeapon = 'a'; primaryAnim = 'a'; }

                string[] candidates = new string[]
                {
                    token + primaryWeapon + primaryAnim + ".frm",
                    token + 'a' + primaryAnim + ".frm",
                    token + "aa.frm"
                };
                fileName = null;
                foreach (string candidate in candidates)
                {
                    if (vfs.FileExists("art/" + folder + "/" + candidate.ToLowerInvariant()))
                    {
                        fileName = candidate;
                        break;
                    }
                }
                if (fileName == null) fileName = token + primaryWeapon + primaryAnim + ".frm";
            }
            else
            {
                fileName = token;
                if (!fileName.EndsWith(".frm", StringComparison.OrdinalIgnoreCase)) fileName += ".frm";
            }

            string path = "art/" + folder + "/" + fileName.ToLowerInvariant();
            objectPathCache[fid] = path;
            return path;
        }

        public FrmFrame GetTileFrame(int tileId)
        {
            string path = ResolveTileArt(tileId);
            return path == null ? null : GetFrame(path, 0, 0);
        }

        public FrmFrame GetObjectFrame(int fid, int rotation, int frameIndex)
        {
            string path = ResolveObjectArt(fid);
            return path == null ? null : GetFrame(path, rotation, frameIndex);
        }

    }
}