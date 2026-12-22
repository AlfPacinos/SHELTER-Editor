using System;
using System.Collections.Generic;

namespace OFFalloutEditor
{
    public sealed partial class GameArt
    {
        private const long AnimationCacheByteLimit = 24L * 1024 * 1024;
        private readonly Dictionary<string, FrmAnimation> animationCache = new Dictionary<string, FrmAnimation>(StringComparer.OrdinalIgnoreCase);
        private long animationCacheBytes;

        /// <summary>All frames of an object's art, or null when the file cannot be read. Read once and kept.</summary>
        public FrmAnimation GetObjectAnimation(int fid)
        {
            string path = ResolveObjectArt(fid);
            if (path == null) return null;
            if (animationCache.TryGetValue(path, out FrmAnimation cached)) return cached;
            byte[] data = vfs.ReadFile(path);
            FrmAnimation animation = FrmAnimation.Read(data);
            if (animationCacheBytes > AnimationCacheByteLimit) { animationCache.Clear(); animationCacheBytes = 0; }
            animationCacheBytes += data == null ? 0 : data.Length;
            return animationCache[path] = animation;
        }
    }
}
