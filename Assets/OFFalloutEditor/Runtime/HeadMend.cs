using System;
using System.Collections.Generic;
using System.Numerics;

namespace OFFalloutEditor
{
    /// <summary>
    /// The last word on a picture of a head: the inside of the mouth shows in one opening. Any spot of it beside that opening is a
    /// hole in the model or a point that went astray, and gets the colour of the skin around it.
    /// </summary>
    public sealed class HeadMend
    {
        private readonly int wide;
        private readonly List<int> todo = new List<int>(), ring = new List<int>();
        private readonly int[] group;

        public HeadMend(int wide, int size) { this.wide = wide; group = new int[size]; }

        /// <summary>"inside": 1 where the inside of the mouth was drawn. Works on the picture before it is made smaller.</summary>
        public void Run(byte[] inside, Vector3[] colour, float[] depth)
        {
            Array.Clear(group, 0, group.Length);
            var found = new List<(int size, int left, int right, int first)>();
            for (int i = 0; i < inside.Length; i++) if (inside[i] == 1 && group[i] == 0) found.Add(Spread(i, found.Count + 1, inside));
            int main = -1;
            for (int g = 0; g < found.Count; g++) if (main < 0 || found[g].size > found[main].size) main = g;
            for (int g = 0; g < found.Count; g++)
            {
                if (g == main || found[g].right >= found[main].left && found[g].left <= found[main].right) continue;
                Spread(found[g].first, -1, inside, g + 1);
                Cover(inside, colour, depth);
            }
        }

        /// <summary>Gives a connected spot a number, and leaves its places in "todo".</summary>
        private (int, int, int, int) Spread(int first, int number, byte[] inside, int was = 0)
        {
            todo.Clear();
            todo.Add(first);
            group[first] = number;
            int left = first % wide, right = left;
            for (int n = 0; n < todo.Count; n++)
            {
                int i = todo[n], x = i % wide;
                left = Math.Min(left, x);
                right = Math.Max(right, x);
                for (int k = 0; k < 4; k++)
                {
                    int to = Beside(i, k);
                    if (to < 0 || to >= inside.Length || inside[to] != 1 || group[to] != was) continue;
                    group[to] = number;
                    todo.Add(to);
                }
            }
            return (todo.Count, left, right, first);
        }

        private int Beside(int i, int k)
        {
            return k == 0 ? i % wide == 0 ? -1 : i - 1 : k == 1 ? i % wide == wide - 1 ? -1 : i + 1 : k == 2 ? i - wide : i + wide;
        }

        /// <summary>From the edge inwards, each place becomes the middle of its neighbours that are skin.</summary>
        private void Cover(byte[] inside, Vector3[] colour, float[] depth)
        {
            while (todo.Count > 0)
            {
                ring.Clear();
                foreach (int i in todo)
                {
                    int n = 0;
                    Vector3 sum = Vector3.Zero;
                    float near = 0;
                    for (int k = 0; k < 4; k++)
                    {
                        int to = Beside(i, k);
                        if (to < 0 || to >= inside.Length || inside[to] == 1 || depth[to] <= 0) continue;
                        n++;
                        sum += colour[to];
                        near = Math.Max(near, depth[to]);
                    }
                    if (n == 0) continue;
                    colour[i] = sum / n;
                    depth[i] = near;
                    ring.Add(i);
                }
                if (ring.Count == 0) return;
                foreach (int i in ring) inside[i] = 0;
                todo.RemoveAll(i => inside[i] == 0);
            }
        }
    }
}
