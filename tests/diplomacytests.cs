using Chronicle;
using Experiment;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Tests;

[TestClass]
public sealed class DiplomacyTests
{
    [TestMethod]
    [DataRow(4, 137)]
    [DataRow(12, 7919)]
    [DataRow(30, 42)]
    public void DiplomacyKeepsOriginalStartingConditions(int count, int seed)
    {
        var old = Simulation.CreateBaseline(count, seed);
        var current = Simulation.Create(count, seed);
        Assert.IsTrue(current.State.Diplomacy!.Opinions.All(value => value == 0));
        current.State.Diplomacy = null;
        CollectionAssert.AreEqual(Archive.Encode(old.State), Archive.Encode(current.State));
    }

    [TestMethod]
    public void MediationPreventsWarUntilTruceExpires()
    {
        var simulation = Simulation.Create();
        while (simulation.State.Year < 30 && simulation.State.Journal.All(e => e.Kind != EventKind.Mediation))
            simulation.Advance();
        var state = simulation.State;
        var first = state.Journal.First(e => e.Kind == EventKind.Mediation);
        var treaty = state.Pacts.Single(p => p.Connects(first.A, first.B));
        Assert.AreEqual(first.Year + first.Value, treaty.Until);
        Assert.IsFalse(treaty.Trade);
        Assert.IsNull(treaty.Alliance);
        Assert.HasCount(1, first.Others!);
        Assert.IsFalse(first.Includes(first.Others![0]));
        while (state.Year < treaty.Until)
        {
            Assert.IsFalse(state.Wars.Any(war => war.Connects(first.A, first.B)));
            simulation.Advance();
        }
        Assert.DoesNotContain(treaty, state.Pacts);
    }

    [TestMethod]
    public void CompensationStartsATruceAndLeavesDisputedLandInPlace()
    {
        var simulation = Simulation.Create(seed: 137);
        AdvanceTo(simulation, 18);
        var state = simulation.State;
        int[] previousOwners = state.Provinces.Select(p => p.Owner).ToArray();
        simulation.Advance();
        var settlement = state.Journal.Single(e => e.Year == 19 && e.Kind == EventKind.Compensation);
        Assert.AreEqual(35, settlement.Value);
        var treaty = state.Pacts.Single(p => p.Connects(settlement.A, settlement.B));
        Assert.AreEqual(25, treaty.Until);
        Assert.IsFalse(treaty.Trade || treaty.Alliance == true);
        Assert.IsFalse(state.Wars.Any(war => war.Connects(settlement.A, settlement.B)));
        var disputed = Enumerable.Range(0, previousOwners.Length)
            .Where(i => previousOwners[i] == settlement.B && state.Provinces[i].Home == settlement.A).ToArray();
        Assert.IsNotEmpty(disputed);
        Assert.IsTrue(disputed.All(i => state.Provinces[i].Owner == settlement.B));
    }

    [TestMethod]
    public void CoalitionAidCostsDonorsGoldAndDoesNotCreateAnotherWar()
    {
        var simulation = Simulation.Create();
        AdvanceTo(simulation, 45);
        var state = simulation.State;
        var control = Archive.Resume(Archive.Encode(state));
        var coalition = state.Diplomacy!.Coalitions.Single(c => c.Target == 13);
        CollectionAssert.AreEqual(new[] { 8, 12, 15 }, coalition.Members);
        control.State.Diplomacy!.Coalitions.RemoveAll(c => c.Target == coalition.Target);
        simulation.Advance();
        control.Advance();
        var aid = state.Journal.Where(e => e.Year == 46 && e.Kind == EventKind.CoalitionAid).ToArray();
        CollectionAssert.AreEqual(new[] { 8, 15 }, aid.Select(e => e.A).ToArray());
        foreach (var e in aid)
        {
            Assert.AreEqual(12, e.B);
            Assert.AreEqual(12, e.Value);
            Assert.AreEqual(coalition.Target, e.Others![0]);
            Assert.AreEqual(control.State.Realms[e.A].Gold - e.Value, state.Realms[e.A].Gold);
            Assert.IsFalse(state.Wars.Any(w => w.Connects(e.A, coalition.Target)));
        }
        AdvanceTo(simulation, coalition.Until);
        Assert.DoesNotContain(coalition, state.Diplomacy.Coalitions);
        Assert.IsTrue(state.Diplomacy.Opinion(12, 8) > 0);
    }

    [TestMethod]
    public void CheckpointRejectsCoalitionAgainstOneOfItsOwnMembers()
    {
        var state = Simulation.Create().State;
        state.Diplomacy!.Coalitions.Add(new Coalition { Members = new[] { 1, 2 }, Target = 1, Until = 7 });
        Assert.ThrowsExactly<InvalidOperationException>(() => Archive.Resume(Archive.Encode(state)));
    }

    private static void AdvanceTo(Simulation simulation, int year)
    {
        while (simulation.State.Year < year) simulation.Advance();
    }
}
