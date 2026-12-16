using System;
using System.Collections.Generic;
using System.Linq;

namespace Chronicle
{
    /// <summary>A personal priority, independent of how ambitious the ruler is.</summary>
    public enum Motive { Prosperity, Security, Patrimony, Expansion }

    /// <summary>A temporary defensive agreement against one specific power.</summary>
    public sealed class Coalition
    {
        public int Target { get; set; }
        public int Until { get; set; }
        public int[] Members { get; set; } = Array.Empty<int>();
    }

    /// <summary>Persistent diplomatic memory shared by successive rulers of each house.</summary>
    public sealed class Diplomacy
    {
        public int[] Opinions { get; set; } = Array.Empty<int>();
        public int[] LastExpansion { get; set; } = Array.Empty<int>();
        public List<Coalition> Coalitions { get; set; } = new();

        /// <summary>Returns the current ruler's lifelong priority without drawing from the world generator.</summary>
        public static Motive Priority(World world, int house)
        {
            var realm = world.Realms[house];
            // Birth year, realm and seed are immutable. Mix them separately to preserve the original starts.
            uint key = unchecked((uint)(world.Seed * 31 + house * 101 + realm.Line[realm.Ruler].Born));
            return (Motive)(unchecked(key * 2654435761u) >> 30);
        }

        /// <summary>How the first house regards the second, from -100 to 100. The reverse can differ.</summary>
        public int Opinion(int from, int to) => Opinions[from * LastExpansion.Length + to];

        internal void Change(int from, int to, int amount)
        {
            Opinions[from * LastExpansion.Length + to] = Math.Clamp(Opinion(from, to) + amount, -100, 100);
        }

        internal void UpdateOpinions(World w)
        {
            if (w.Year % 4 == 0)
                for (int i = 0; i < Opinions.Length; i++) Opinions[i] -= Math.Sign(Opinions[i]);
            foreach (var pact in w.Pacts)
            {
                if (!pact.Trade && pact.Alliance != true) continue;
                Change(pact.A, pact.B, 2);
                Change(pact.B, pact.A, 2);
            }
        }

        internal void Check(World w, bool[] active)
        {
            int n = active.Length;
            if (Opinions == null || LastExpansion == null || Coalitions == null ||
                Opinions.Length != n * n || LastExpansion.Length != n)
                throw new InvalidOperationException("Invalid diplomatic memory.");
            for (int i = 0; i < n; i++)
                if (LastExpansion[i] < 0 || LastExpansion[i] > w.Year || Opinion(i, i) != 0)
                    throw new InvalidOperationException("Invalid house history.");
            foreach (int opinion in Opinions)
                if (opinion is < -100 or > 100) throw new InvalidOperationException("Invalid opinion.");
            bool Exists(int id) => id >= 0 && id < n && active[id];
            var targets = new HashSet<int>();
            foreach (var group in Coalitions)
            {
                if (group == null || !Exists(group.Target) || !targets.Add(group.Target) ||
                    group.Until <= w.Year || group.Members == null || group.Members.Length < 2 ||
                    group.Members.Length >= n || group.Members.Distinct().Count() != group.Members.Length ||
                    group.Members.Any(id => !Exists(id) || id == group.Target) ||
                    w.Wars.Any(war => group.Members.Contains(war.A) && group.Members.Contains(war.B)) ||
                    w.Pacts.Any(p => (p.Trade || p.Alliance == true) && p.Includes(group.Target) &&
                        group.Members.Contains(p.A == group.Target ? p.B : p.A)))
                    throw new InvalidOperationException("Inconsistent defensive coalition.");
            }
        }
    }
}
