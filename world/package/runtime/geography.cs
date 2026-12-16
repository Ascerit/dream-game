using System;
using System.Collections.Generic;

namespace Chronicle
{
    // The atlas uses the same odd-row hex grid as the campaign.
    internal sealed class Geography
    {
        internal static int Columns(int count) => count == 30 ? 6 : count == 12 ? 4 : 2;
        internal readonly int[][] Neighbors;

        internal Geography(World world)
        {
            int width = world.Width;
            int height = world.Provinces.Length / width;
            Neighbors = new int[world.Provinces.Length][];
            for (int i = 0; i < Neighbors.Length; i++)
            {
                var cells = new List<int>(6);
                int x = i % width, y = i / width;
                void Add(int col, int row)
                {
                    if (col >= 0 && col < width && row >= 0 && row < height)
                        cells.Add(row * width + col);
                }
                Add(x - 1, y);
                Add(x + 1, y);
                int left = x + (y & 1) - 1;
                Add(left, y - 1);
                Add(left + 1, y - 1);
                Add(left, y + 1);
                Add(left + 1, y + 1);
                Neighbors[i] = cells.ToArray();
            }
        }

        internal static void Settle(World w)
        {
            int width = w.Width;
            for (int i = 0; i < w.Provinces.Length; i++)
            {
                int x = i % width, y = i / width;
                int house = y / 3 * (width / 3) + x / 3;
                if (y % 3 == 1 && x % 3 == 1)
                    w.Realms[house].Capital = i;
                w.Provinces[i] = new Province
                {
                    Home = house, Owner = house, Fertility = 1 + w.Roll(3), People = 850 + w.Roll(800)
                };
            }
        }

        // A peace settlement can transfer only neighboring land. Prefer lost home provinces.
        internal int Transfer(World w, int winner, int loser, int limit, int area)
        {
            int taken = 0;
            while (taken < limit && taken < area)
            {
                int best = -1, priority = -1;
                for (int i = 0; i < w.Provinces.Length; i++)
                {
                    var p = w.Provinces[i];
                    if (p.Owner != loser || (i == w.Realms[loser].Capital && area - taken > 1))
                        continue;
                    int shared = 0;
                    foreach (int j in Neighbors[i])
                        if (w.Provinces[j].Owner == winner) shared++;
                    if (shared == 0) continue;
                    int score = shared * 10 + p.Fertility + (p.Home == winner ? 100 : 0);
                    if (score > priority) { best = i; priority = score; }
                }
                if (best < 0) break;
                w.Provinces[best].Owner = winner;
                taken++;
            }
            return taken;
        }
    }
}
