using System.Text;
using Chronicle;
using Experiment;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Tests;

[TestClass]
public sealed class CampaignTests
{
    [TestMethod]
    [DataRow(4, 137)]
    [DataRow(12, 7919)]
    [DataRow(30, 42)]
    [DataRow(30, 2026)]
    public void CenturyHasConsistentLandDiplomacyAndInheritance(int count, int seed)
    {
        var sim = Simulation.Create(count, seed);
        var w = sim.State;
        var exiles = new Dictionary<int, int>();
        Assert.AreEqual(count, w.Provinces.Select(p => p.Owner).Distinct().Count());
        for (int year = 1; year <= 100; year++)
        {
            int offset = w.Journal.Count;
            sim.Advance();
            Assert.AreEqual(year, w.Year);
            Assert.AreEqual(9 * count, w.Provinces.Length);
            var seal = w.Journal.Last(e => e.Kind == EventKind.Seal);
            Assert.AreEqual(w.Provinces[w.Realms[0].Capital].Owner, seal.A);
            var holder = w.Realms[seal.A].Line[seal.Value];
            Assert.IsTrue(holder.Born <= year && holder.Death > year);
            foreach (var e in w.Journal.Skip(offset))
            {
                Assert.AreEqual(year, e.Year);
                if (e.Kind == EventKind.Annexation) exiles.Add(e.B, year);
                if (e.Kind == EventKind.Independence)
                {
                    Assert.IsTrue(year - exiles[e.A] >= Simulation.MinimumExile);
                    exiles.Remove(e.A);
                }
                if (e.Kind is EventKind.Claim or EventKind.Expansion) Assert.IsTrue(e.Value < 2);
            }
            Assert.AreEqual(count - exiles.Count, w.Provinces.Select(p => p.Owner).Distinct().Count());
        }
        Assert.IsTrue(w.Realms.All(r => r.Ruler > 0));
        Assert.AreEqual(w.Wars.Count, w.Journal.Count(e => e.Kind is EventKind.Claim or EventKind.Expansion)
            - w.Journal.Count(e => e.Kind is EventKind.Peace or EventKind.WarLapsed));
        Assert.ThrowsExactly<InvalidOperationException>(sim.Advance);
    }

    [TestMethod]
    public void CouncilRefusesUnfundedOrThirdOffensiveWar()
    {
        Assert.IsFalse(Simulation.CanDeclare(2, 500, 0, true));
        Assert.IsFalse(Simulation.CanDeclare(1, 150, 0, false));
        Assert.IsFalse(Simulation.CanDeclare(1, 149, 0, true));
        Assert.IsFalse(Simulation.CanDeclare(0, 0, 0, true));
        Assert.IsFalse(Simulation.CanDeclare(0, 500, 60, true));
        Assert.IsTrue(Simulation.CanDeclare(1, 150, 15, true));
    }

    [TestMethod]
    public void RepeatedAndResumedCampaignsMatchExactly()
    {
        var a = Simulation.Create();
        var b = Simulation.Create();
        for (int i = 0; i < 50; i++) a.Advance();
        var c = Archive.Resume(Archive.Encode(a.State));
        while (a.State.Year < 100) { a.Advance(); c.Advance(); }
        while (b.State.Year < 100) b.Advance();
        CollectionAssert.AreEqual(Archive.Encode(a.State), Archive.Encode(b.State));
        CollectionAssert.AreEqual(Archive.Encode(a.State), Archive.Encode(c.State));
    }

    [TestMethod]
    public void InvalidInputsAndInconsistentSavesAreRejected()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Simulation.Create(31));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Simulation.Create(30, 0));
        var w = Simulation.Create().State;
        var future = Encoding.UTF8.GetString(Archive.Encode(w)).Replace("\"format\":1", "\"format\":2");
        Assert.ThrowsExactly<InvalidDataException>(() => Archive.Resume(Encoding.UTF8.GetBytes(future)));
        w.Provinces[0].Owner = 100;
        Assert.ThrowsExactly<InvalidOperationException>(() => Archive.Resume(Archive.Encode(w)));
    }

    [TestMethod]
    public void DiplomaticContradictionAndLostSealAreRejected()
    {
        var w = Simulation.Create().State;
        w.Pacts.Add(new Pact { A = 0, B = 2, Until = 4, Trade = true });
        w.Pacts.Add(new Pact { A = 2, B = 0, Until = 4 });
        Assert.ThrowsExactly<InvalidOperationException>(() => Audit.Check(w));
        w.Pacts.Clear();
        w.Journal.Clear();
        Assert.ThrowsExactly<InvalidOperationException>(() => Audit.Check(w));
    }
}
