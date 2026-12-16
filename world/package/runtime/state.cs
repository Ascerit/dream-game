using System;
using System.Collections.Generic;
using System.Linq;

namespace Chronicle
{
    /// <summary>State at a completed year. All identifiers are stable zero-based indices.</summary>
    public sealed class World
    {
        public const int Rules = 2;
        public int Seed { get; set; }
        public uint RandomState { get; set; }
        public int Year { get; set; }
        public int Width { get; set; }
        public Realm[] Realms { get; set; } = Array.Empty<Realm>();
        public Province[] Provinces { get; set; } = Array.Empty<Province>();
        public List<Conflict> Wars { get; set; } = new();
        public List<Pact> Pacts { get; set; } = new();
        public List<Entry> Journal { get; set; } = new();
        /// <summary>Absent only for the original control model and its checkpoints.</summary>
        public Diplomacy? Diplomacy { get; set; }

        /// <summary>The seal belongs to the reigning person at the founding seat, even after annexation.</summary>
        public int SealHouse => Provinces[Realms[0].Capital].Owner;
        public int SealGeneration => Realms[SealHouse].Ruler;

        // Explicit xorshift32 state keeps saves independent of the runtime's System.Random implementation.
        internal int Roll(int limit)
        {
            uint x = RandomState;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            RandomState = x;
            return (int)(x % (uint)limit);
        }

        internal void Log(EventKind kind, int a, int b = -1, int value = 0, int[]? others = null)
        {
            Journal.Add(new Entry { Year = Year, Kind = kind, A = a, B = b, Value = value, Others = others });
        }
    }

    /// <summary>A house survives in exile when it holds no land. Its seat is the last province it can lose.</summary>
    public sealed class Realm
    {
        public int Capital { get; set; }
        public int Gold { get; set; }
        public int Strain { get; set; }
        public int ExiledSince { get; set; }
        public int Ruler { get; set; }
        public List<Person> Line { get; set; } = new();
    }

    /// <summary>One direct line of descent. Generation zero is the founder.</summary>
    public sealed class Person
    {
        public int Born { get; set; }
        public int Death { get; set; }
        public int ChildYear { get; set; }
        public int Ambition { get; set; }
    }

    public sealed class Province
    {
        public int Home { get; set; }
        public int Owner { get; set; }
        public int Fertility { get; set; }
        public int People { get; set; }
    }

    public class Pair
    {
        public int A { get; set; }
        public int B { get; set; }
        public bool Includes(int id) => A == id || B == id;
        public bool Connects(int a, int b) => a != b && Includes(a) && Includes(b);
    }

    public sealed class Conflict : Pair
    {
        public int Start { get; set; }
        public int Balance { get; set; }
    }

    public sealed class Pact : Pair
    {
        public bool Trade { get; set; }
        public bool? Alliance { get; set; }
        public int Until { get; set; }
    }

    public enum EventKind
    {
        Succession, HarvestFailure, Trade, Claim, Expansion, Peace, Annexation,
        Independence, Seal, CouncilVeto, WarLapsed, Alliance, Coalition, CoalitionEnd,
        AlliedAid, CoalitionAid, Compensation, Mediation
    }

    /// <summary>Chronicle fact. Value stores generation, duration, land, cost or previous front count.
    /// Others identifies the mediator, the aggressor receiving opposition, or the coalition members.</summary>
    public sealed class Entry : Pair
    {
        public int Year { get; set; }
        public EventKind Kind { get; set; }
        public int Value { get; set; }
        public int[]? Others { get; set; }
    }

    /// <summary>Checks campaign invariants at a year boundary. Throws on an inconsistent state.</summary>
    public static class Audit
    {
        public static void Check(World w)
        {
            int n = w.Realms.Length;
            bool Valid(int id) => id >= 0 && id < n;
            if (n is not (4 or 12 or 30) || w.Width != Geography.Columns(n) * 3 ||
                w.Provinces.Length != 9 * n || w.RandomState == 0 || w.Year < 0 ||
                w.Year > Simulation.MaxYears || w.Seed <= 0)
                throw new InvalidOperationException("Invalid world dimensions, seed or date.");

            var active = new bool[n];
            foreach (var p in w.Provinces)
            {
                if (!Valid(p.Owner) || !Valid(p.Home) || p.People is < 100 or > 4000 ||
                    p.Fertility is < 1 or > 3)
                    throw new InvalidOperationException("Invalid province.");
                active[p.Owner] = true;
            }
            for (int id = 0; id < n; id++)
            {
                var r = w.Realms[id];
                if (r.Capital < 0 || r.Capital >= w.Provinces.Length ||
                    w.Provinces[r.Capital].Home != id || active[id] != (w.Provinces[r.Capital].Owner == id) ||
                    r.Gold is < 0 or > 500 || r.Strain is < 0 or > 100 ||
                    r.ExiledSince < 0 || r.ExiledSince > w.Year || active[id] != (r.ExiledSince == 0))
                    throw new InvalidOperationException($"Inconsistent realm {id}.");
                if (r.Ruler < 0 || r.Ruler >= r.Line.Count || r.Line[r.Ruler].Death <= w.Year ||
                    r.Line[r.Line.Count - 1].ChildYear <= w.Year)
                    throw new InvalidOperationException($"Missing ruler or heir for house {id}.");
                for (int j = 0; j < r.Line.Count; j++)
                {
                    var person = r.Line[j];
                    if (person.Born < -60 || person.Born > w.Year || person.Ambition is < 0 or > 9 ||
                        person.Death - person.Born is < 52 or > 71 ||
                        person.ChildYear - person.Born is < 21 or > 32 ||
                        (j > 0 && person.Born != r.Line[j - 1].ChildYear) ||
                        (j < r.Ruler && person.Death > w.Year))
                        throw new InvalidOperationException($"Broken lineage of house {id}.");
                }
            }
            var pairs = new HashSet<int>();
            foreach (Pair p in w.Wars.Cast<Pair>().Concat(w.Pacts))
            {
                if (!Valid(p.A) || !Valid(p.B) || !active[p.A] || !active[p.B] || p.A == p.B ||
                    !pairs.Add(Math.Min(p.A, p.B) * n + Math.Max(p.A, p.B)) ||
                    (p is Pact deal && (deal.Until <= w.Year ||
                     (deal.Alliance.HasValue && (deal.Trade || deal.Alliance != true || w.Diplomacy == null)))) ||
                    (p is Conflict war && (war.Start < 1 || war.Start > w.Year || Math.Abs((long)war.Balance) >= 3)))
                    throw new InvalidOperationException("Contradictory diplomatic commitments.");
            }
            w.Diplomacy?.Check(w, active);
            var seal = w.Journal.LastOrDefault(e => e.Kind == EventKind.Seal);
            if (seal == null || seal.A != w.SealHouse || seal.Value != w.SealGeneration)
                throw new InvalidOperationException("Missing seal holder.");
        }
    }
}
