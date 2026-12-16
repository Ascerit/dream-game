using System;
using System.Collections.Generic;
using System.Linq;

namespace Chronicle
{
    public sealed partial class Simulation
    {
        private const int ThreatSize = 15;
        private const int AidCost = 12;
        private const int SettlementYears = 6;
        private Diplomacy Courts => w.Diplomacy!;
        private Motive Goal(int id) => Diplomacy.Priority(w, id);

        private bool Friendly(int a, int b)
        {
            foreach (var pact in w.Pacts)
                if (pact.Connects(a, b) && (pact.Trade || pact.Alliance == true)) return true;
            return false;
        }

        private void UpdateCoalitions()
        {
            for (int i = Courts.Coalitions.Count - 1; i >= 0; i--)
            {
                var group = Courts.Coalitions[i];
                if (group.Until > w.Year && area[group.Target] >= ThreatSize &&
                    group.Members.All(id => area[id] > 0)) continue;
                w.Log(EventKind.CoalitionEnd, group.Target, others: group.Members);
                Courts.Coalitions.RemoveAt(i);
            }
            for (int target = 0; target < Count; target++)
            {
                int gain = Courts.LastExpansion[target];
                if (area[target] < ThreatSize || gain == 0 || w.Year - gain >= 5 ||
                    Courts.Coalitions.Any(g => g.Target == target)) continue;
                var members = new List<int>();
                for (int id = 0; id < Count; id++)
                {
                    if (!border[id, target] || Friendly(id, target) || Courts.Opinion(id, target) > 20) continue;
                    if (area[id] >= area[target] && !claims[id, target] && Goal(id) != Motive.Security) continue;
                    if (members.Any(m => Courts.Opinion(id, m) < -40 || Courts.Opinion(m, id) < -40 ||
                        w.Wars.Any(war => war.Connects(id, m)))) continue;
                    members.Add(id);
                }
                if (members.Count < 2) continue;
                var bloc = new Coalition { Target = target, Members = members.ToArray(), Until = w.Year + 7 };
                Courts.Coalitions.Add(bloc);
                w.Log(EventKind.Coalition, target, value: bloc.Until - w.Year, others: bloc.Members);
            }
        }

        private bool InSameCoalition(int a, int b)
        {
            foreach (var group in Courts.Coalitions)
                if (group.Members.Contains(a) && group.Members.Contains(b)) return true;
            return false;
        }

        private bool Opposed(int a, int b)
        {
            foreach (var group in Courts.Coalitions)
                if ((group.Target == a && group.Members.Contains(b)) ||
                    (group.Target == b && group.Members.Contains(a))) return true;
            return false;
        }

        // Use the same eligibility and strength for deterrence and actual aid. A donor pays once
        // per conflict per year even if there is both a bilateral and a collective obligation.
        private int Support(int attacker, int defender, bool deliver)
        {
            uint donors = 0;
            int total = 0;
            void Offer(int donor, EventKind kind)
            {
                uint bit = 1u << donor; // At most 30 houses in this experiment.
                var realm = w.Realms[donor];
                if ((donors & bit) != 0 || donor == attacker || donor == defender || area[donor] == 0 ||
                    realm.Gold < AidCost + 45 || realm.Strain > 45 || fronts[donor] >= 2 ||
                    Friendly(donor, attacker) || w.Wars.Any(war => war.Connects(donor, defender))) return;
                donors |= bit;
                total += Math.Max(1, Strength(donor) / 5);
                if (!deliver) return;
                realm.Gold -= AidCost;
                Courts.Change(defender, donor, 5);
                Courts.Change(attacker, donor, -3);
                w.Log(kind, donor, defender, AidCost, new[] { attacker });
            }
            foreach (var pact in w.Pacts)
                if (pact.Alliance == true && pact.Includes(defender))
                    Offer(pact.A == defender ? pact.B : pact.A, EventKind.AlliedAid);
            foreach (var bloc in Courts.Coalitions)
                if (bloc.Target == attacker && bloc.Until > w.Year && bloc.Members.Contains(defender))
                    foreach (int donor in bloc.Members) Offer(donor, EventKind.CoalitionAid);
            return total;
        }

        private void Negotiate()
        {
            int first = w.Roll(Count);
            for (int turn = 0; turn < Count; turn++)
            {
                int a = (first + turn) % Count;
                if (area[a] == 0) continue;
                var realm = w.Realms[a];
                int ambition = realm.Line[realm.Ruler].Ambition;
                int target = -1, best = int.MinValue;
                for (int b = 0; b < Count; b++)
                {
                    if (!border[a, b] || committed[a, b] || InSameCoalition(a, b)) continue;
                    int motive = Goal(a) switch
                    {
                        Motive.Prosperity => -9,
                        Motive.Security => -6,
                        Motive.Patrimony => claims[a, b] ? 12 : -5,
                        _ => 7
                    };
                    int interest = (claims[a, b] ? 24 : 0) + ambition * 2 + Strength(a) - Strength(b)
                        - Support(a, b, deliver: false) - 3 * partners[a] - 8 * fronts[a]
                        - Courts.Opinion(a, b) / 4 + motive + w.Roll(16);
                    if (interest > best) { target = b; best = interest; }
                }
                bool claim = target >= 0 && claims[a, target];
                if (best < 18 || w.Roll(100) >= (claim ? 36 : 14 + ambition))
                {
                    SeekPartner(a);
                    continue;
                }
                if (!CanDeclare(fronts[a], realm.Gold, realm.Strain, claim))
                {
                    if (fronts[a] >= 2) w.Log(EventKind.CouncilVeto, a, target, fronts[a]);
                    SeekPartner(a);
                    continue;
                }
                if (TrySettlement(a, target, claim)) continue;
                w.Wars.Add(new Conflict { A = a, B = target, Start = w.Year });
                w.Log(claim ? EventKind.Claim : EventKind.Expansion, a, target, fronts[a]);
                Courts.Change(a, target, -12);
                Courts.Change(target, a, -28);
                fronts[a]++;
                fronts[target]++;
                committed[a, target] = committed[target, a] = true;
            }
        }

        private void SeekPartner(int a)
        {
            int partner = -1, best = int.MinValue;
            for (int b = 0; b < Count; b++)
            {
                if (!border[a, b] || committed[a, b] || claims[a, b] || claims[b, a] || Opposed(a, b)) continue;
                int trust = Math.Min(Courts.Opinion(a, b), Courts.Opinion(b, a));
                if (trust < -10) continue;
                int score = trust + (InSameCoalition(a, b) ? 10 : 0) + w.Roll(12);
                if (score > best) { best = score; partner = b; }
            }
            if (partner < 0) return;
            int id = partner;
            bool secure = Goal(a) == Motive.Security || Goal(id) == Motive.Security;
            bool alliance = Courts.Opinion(a, id) >= 12 && Courts.Opinion(id, a) >= 12 &&
                w.Pacts.Count(p => p.Alliance == true && p.Includes(a)) < 2 &&
                w.Pacts.Count(p => p.Alliance == true && p.Includes(id)) < 2;
            if (alliance && w.Roll(100) < (secure ? 44 : 22))
            {
                Sign(a, id, EventKind.Alliance, 10);
                return;
            }
            bool merchants = Goal(a) == Motive.Prosperity || Goal(id) == Motive.Prosperity;
            if (partners[a] < 2 && partners[id] < 2 && w.Roll(100) < (merchants ? 20 : 10))
            {
                Sign(a, id, EventKind.Trade, 4 + w.Roll(6));
                partners[a]++;
                partners[id]++;
            }
        }

        // Both options replace a declaration that has already passed the council.
        private bool TrySettlement(int a, int b, bool claim)
        {
            var claimant = w.Realms[a];
            var holder = w.Realms[b];
            const int price = 35;
            bool vulnerable = fronts[b] > 0 || Strength(b) < Strength(a) || Goal(b) == Motive.Security;
            if (claim && vulnerable && holder.Gold >= price + 45 && claimant.Gold <= 500 - price &&
                Goal(a) != Motive.Patrimony && w.Roll(100) < (Goal(a) == Motive.Prosperity ? 80 : 40))
            {
                holder.Gold -= price;
                claimant.Gold += price;
                Sign(a, b, EventKind.Compensation, SettlementYears, price);
                return true;
            }
            if (Goal(a) == Motive.Expansion && !claim) return false;
            int mediator = -1, best = -1;
            for (int m = 0; m < Count; m++)
            {
                if (!border[a, m] || !border[b, m] || fronts[m] != 0 || Opposed(a, m) || Opposed(b, m)) continue;
                int trust = Math.Min(Courts.Opinion(a, m), Courts.Opinion(b, m));
                if (trust < 0 || Courts.Opinion(m, a) < 0 || Courts.Opinion(m, b) < 0) continue;
                int score = trust + (Goal(m) == Motive.Security ? 15 : 0);
                if (score > best) { best = score; mediator = m; }
            }
            if (mediator < 0 || w.Roll(100) >= Math.Min(75, 20 + best + Courts.Opinion(a, b) / 5 +
                (Goal(b) == Motive.Security ? 15 : 0))) return false;
            Sign(a, b, EventKind.Mediation, SettlementYears, others: new[] { mediator });
            Courts.Change(a, mediator, 6);
            Courts.Change(b, mediator, 6);
            return true;
        }

        private void Sign(int a, int b, EventKind kind, int years, int? amount = null, int[]? others = null)
        {
            w.Pacts.Add(new Pact
            {
                A = a, B = b, Until = w.Year + years, Trade = kind == EventKind.Trade,
                Alliance = kind == EventKind.Alliance ? true : null
            });
            committed[a, b] = committed[b, a] = true;
            int improvement = kind == EventKind.Trade ? 4 : 10;
            Courts.Change(a, b, improvement);
            Courts.Change(b, a, improvement);
            w.Log(kind, a, b, amount ?? years, others);
        }
    }
}
