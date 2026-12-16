using System;
using System.Linq;

namespace Chronicle
{
    /// <summary>Deterministic annual simulation. One owner advances the world at a time.</summary>
    public sealed partial class Simulation
    {
        public const int MaxYears = 100;
        public const int MinimumExile = 3;
        private readonly World w;
        private readonly Geography map;
        private readonly int[] area, people, fronts, partners;
        private readonly bool[,] border, claims, committed;
        private int Count => w.Realms.Length;

        /// <summary>Creates a new world with four, twelve or thirty houses and a positive seed.</summary>
        public static Simulation Create(int count = 30, int seed = 42)
        {
            var simulation = CreateBaseline(count, seed);
            simulation.w.Diplomacy = new Diplomacy
            {
                Opinions = new int[count * count], LastExpansion = new int[count]
            };
            return simulation;
        }

        /// <summary>Creates the same initial world under version 1 rules for paired comparisons.</summary>
        public static Simulation CreateBaseline(int count, int seed)
        {
            if (count is not (4 or 12 or 30)) throw new ArgumentOutOfRangeException(nameof(count));
            if (seed < 1) throw new ArgumentOutOfRangeException(nameof(seed));
            var state = new World
            {
                Seed = seed, RandomState = (uint)seed, Width = 3 * Geography.Columns(count),
                Realms = new Realm[count], Provinces = new Province[9 * count]
            };
            for (int i = 0; i < count; i++)
            {
                var realm = new Realm { Gold = 65 + state.Roll(75) };
                AddGeneration(state, realm, -25 - state.Roll(24));
                ContinueLine(state, realm);
                state.Realms[i] = realm;
            }
            Geography.Settle(state);
            state.Log(EventKind.Seal, state.SealHouse, value: state.SealGeneration);
            return new Simulation(state);
        }

        /// <summary>Resumes the supplied state in place. Invalid world invariants cause InvalidOperationException.</summary>
        public Simulation(World state)
        {
            Audit.Check(state);
            w = state;
            map = new Geography(w);
            area = new int[Count];
            people = new int[Count];
            fronts = new int[Count];
            partners = new int[Count];
            border = new bool[Count, Count];
            claims = new bool[Count, Count];
            committed = new bool[Count, Count];
        }

        /// <summary>Current state for display or saving at year boundaries. Treat as read-only.</summary>
        public World State => w;

        /// <summary>Advances one full year, including succession and treaties. The experiment ends in year 100.</summary>
        public void Advance()
        {
            if (w.Year >= MaxYears) throw new InvalidOperationException("The century is complete.");
            int oldHouse = w.SealHouse, oldGeneration = w.SealGeneration;
            w.Year++;
            w.Pacts.RemoveAll(p => p.Until <= w.Year);
            w.Diplomacy?.UpdateOpinions(w);
            Census();
            for (int i = 0; i < Count; i++)
            {
                var r = w.Realms[i];
                ContinueLine(w, r);
                if (r.Line[r.Ruler].Death == w.Year)
                {
                    r.Ruler++;
                    if (area[i] > 0) w.Log(EventKind.Succession, i, value: r.Ruler);
                }
                if (area[i] > 0) Collect(i);
            }
            ResolveWars();
            RestoreHouses();
            // Recompute the border and diplomatic graph only after all territorial changes.
            Census();
            if (w.Diplomacy == null) NegotiateBaseline();
            else
            {
                UpdateCoalitions();
                Negotiate();
            }
            if (w.SealHouse != oldHouse || w.SealGeneration != oldGeneration)
                w.Log(EventKind.Seal, w.SealHouse, value: w.SealGeneration);
            Audit.Check(w);
        }

        private static void AddGeneration(World state, Realm r, int birth)
        {
            // The first experiment models a single direct heir, guaranteed to outlive the parent.
            r.Line.Add(new Person
            {
                Born = birth, Death = birth + 52 + state.Roll(20),
                ChildYear = birth + 21 + state.Roll(12), Ambition = state.Roll(10)
            });
        }

        private static void ContinueLine(World state, Realm r)
        {
            while (r.Line[r.Line.Count - 1].ChildYear <= state.Year)
                AddGeneration(state, r, r.Line[r.Line.Count - 1].ChildYear);
        }

        private void Census()
        {
            Array.Clear(area, 0, Count);
            Array.Clear(people, 0, Count);
            Array.Clear(fronts, 0, Count);
            Array.Clear(partners, 0, Count);
            Array.Clear(border, 0, border.Length);
            Array.Clear(claims, 0, claims.Length);
            Array.Clear(committed, 0, committed.Length);
            for (int i = 0; i < w.Provinces.Length; i++)
            {
                var p = w.Provinces[i];
                int a = p.Owner;
                area[a]++;
                people[a] += p.People;
                foreach (int j in map.Neighbors[i])
                {
                    var neighbor = w.Provinces[j];
                    if (neighbor.Owner == a) continue;
                    border[a, neighbor.Owner] = true;
                    if (neighbor.Home == a) claims[a, neighbor.Owner] = true;
                }
            }
            foreach (var war in w.Wars)
            {
                fronts[war.A]++;
                fronts[war.B]++;
                committed[war.A, war.B] = committed[war.B, war.A] = true;
            }
            foreach (var pact in w.Pacts)
            {
                committed[pact.A, pact.B] = committed[pact.B, pact.A] = true;
                if (!pact.Trade) continue;
                partners[pact.A]++;
                partners[pact.B]++;
            }
        }

        private void Collect(int id)
        {
            var r = w.Realms[id];
            bool famine = w.Roll(100) < 6;
            int yield = 0;
            foreach (var p in w.Provinces)
            {
                if (p.Owner != id) continue;
                int growth = (1600 + 350 * p.Fertility - p.People) / 30;
                p.People = Math.Clamp(p.People + growth - 20 * fronts[id] -
                    (famine ? p.People / 12 : 0), 100, 4000);
                yield += p.Fertility + p.People / 500;
            }
            int upkeep = 4 * area[id] + 20 * fronts[id] + r.Gold / 18;
            int income = (famine ? yield / 3 : yield) + 4 * partners[id];
            r.Gold = Math.Clamp(r.Gold + income - upkeep, 0, 500);
            r.Strain = Math.Clamp(r.Strain + fronts[id] * 13 + (famine ? 18 : 0)
                + (r.Gold == 0 ? 6 : 0) - 8, 0, 100);
            if (famine) w.Log(EventKind.HarvestFailure, id);
        }

        private int Strength(int id)
        {
            Realm r = w.Realms[id];
            int basePower = 18 + Math.Min(people[id] / 600, 42) + Math.Min(r.Gold / 10, 20);
            return basePower * (150 - r.Strain) / (150 * Math.Max(1, fronts[id]));
        }

        private void ResolveWars()
        {
            // A stable order matters when two treaties touch the same province.
            foreach (var war in w.Wars.ToArray())
            {
                int a = war.A, b = war.B;
                if (area[a] == 0 || area[b] == 0) continue;
                int advantage = Strength(a) - Strength(b) + w.Roll(61) - 30;
                if (w.Diplomacy != null) advantage -= Support(a, b, deliver: true);
                war.Balance += Math.Sign(advantage);
                int years = w.Year - war.Start;
                if (years < 4 && Math.Abs(war.Balance) < 3 &&
                    w.Realms[a].Gold > 0 && w.Realms[b].Gold > 0) continue;

                int winner = war.Balance >= 0 ? a : b;
                int loser = winner == a ? b : a;
                int limit = Math.Abs(war.Balance);
                int moved = map.Transfer(w, winner, loser, limit, area[loser]);
                area[winner] += moved;
                area[loser] -= moved;
                if (w.Diplomacy != null && moved > 0)
                {
                    w.Diplomacy.Change(loser, winner, -5 * moved);
                    if (winner == a) w.Diplomacy.LastExpansion[winner] = w.Year;
                }
                w.Realms[winner].Strain = Math.Min(100, w.Realms[winner].Strain + moved * 6);
                w.Log(EventKind.Peace, winner, loser, moved);
                w.Wars.Remove(war);
                if (area[loser] == 0)
                {
                    w.Log(EventKind.Annexation, winner, loser);
                    w.Realms[loser].ExiledSince = w.Year;
                    foreach (var other in w.Wars)
                        if (other.Includes(loser)) w.Log(EventKind.WarLapsed, other.A, other.B);
                    w.Wars.RemoveAll(x => x.Includes(loser));
                    w.Pacts.RemoveAll(x => x.Includes(loser));
                }
                else w.Pacts.Add(new Pact { A = a, B = b, Until = w.Year + 5 + w.Roll(6) });
            }
        }

        private void RestoreHouses()
        {
            for (int id = 0; id < Count; id++)
            {
                if (area[id] > 0 || w.Year - w.Realms[id].ExiledSince < MinimumExile) continue;
                int ruler = w.Provinces[w.Realms[id].Capital].Owner;
                if (w.Realms[ruler].Strain < 45 || w.Roll(100) >= 12) continue;
                foreach (var p in w.Provinces)
                {
                    if (p.Home != id || p.Owner != ruler) continue;
                    p.Owner = id;
                    area[id]++;
                    area[ruler]--;
                }
                w.Realms[id].Strain = 20;
                w.Realms[id].ExiledSince = 0;
                w.Diplomacy?.Change(id, ruler, -15);
                w.Pacts.Add(new Pact { A = ruler, B = id, Until = w.Year + 5 });
                w.Log(EventKind.Independence, id, ruler, area[id]);
            }
        }

        /// <summary>A council vetoes additional fronts where the treasury or the population cannot sustain them.</summary>
        public static bool CanDeclare(int currentWars, int gold, int strain, bool claim) =>
            currentWars == 0 ? gold >= 45 && strain <= 45 :
            currentWars == 1 && claim && gold >= 150 && strain <= 15;

        private void NegotiateBaseline()
        {
            // Rotate initiative to avoid giving the first country permanent priority.
            int first = w.Roll(Count);
            for (int turn = 0; turn < Count; turn++)
            {
                int a = (first + turn) % Count;
                if (area[a] == 0) continue;
                var r = w.Realms[a];
                int ambition = r.Line[r.Ruler].Ambition;
                int target = -1, best = int.MinValue;
                for (int b = 0; b < Count; b++)
                {
                    if (!border[a, b] || committed[a, b]) continue;
                    int interest = (claims[a, b] ? 24 : 0) + ambition * 2 + Strength(a) -
                        Strength(b) - 3 * partners[a] + w.Roll(16);
                    if (interest > best) { target = b; best = interest; }
                }
                if (target < 0) continue;
                bool claim = claims[a, target];
                if (best >= 18 && w.Roll(100) < (claim ? 36 : 14 + ambition))
                {
                    if (!CanDeclare(fronts[a], r.Gold, r.Strain, claim))
                    {
                        if (fronts[a] >= 2) w.Log(EventKind.CouncilVeto, a, target, fronts[a]);
                        continue;
                    }
                    w.Wars.Add(new Conflict { A = a, B = target, Start = w.Year });
                    w.Log(claim ? EventKind.Claim : EventKind.Expansion, a, target, fronts[a]);
                    fronts[a]++;
                    fronts[target]++;
                }
                else if (!claim && !claims[target, a] && partners[a] < 2 && partners[target] < 2 &&
                         w.Roll(100) < 15 - ambition)
                {
                    int duration = 4 + w.Roll(6);
                    w.Pacts.Add(new Pact { A = a, B = target, Trade = true, Until = w.Year + duration });
                    w.Log(EventKind.Trade, a, target, duration);
                    partners[a]++;
                    partners[target]++;
                }
                else continue;
                committed[a, target] = committed[target, a] = true;
            }
        }
    }
}
