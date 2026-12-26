using Chronicle;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Tests;

[TestClass]
public sealed class AllianceTests
{
    [TestMethod]
    [DataRow(12, 12, EventKind.Alliance)]
    [DataRow(12, 11, EventKind.Trade)]
    [DataRow(11, 12, EventKind.Trade)]
    public void AllianceRequiresTwelveTrustInBothDirections(int forward, int reverse, EventKind expected)
    {
        const int houses = 30, proposer = 23, partner = 17;
        var simulation = Simulation.Create(houses, 42);
        var world = simulation.State;
        var opinions = world.Diplomacy!.Opinions;
        opinions[proposer * houses + partner] = forward;
        opinions[partner * houses + proposer] = reverse;

        simulation.Advance();

        var decision = world.Journal.Single(e => e.A == proposer && e.B == partner &&
            e.Kind is EventKind.Trade or EventKind.Alliance);
        Assert.AreEqual(expected, decision.Kind);
        var pact = world.Pacts.Single(p => p.Connects(proposer, partner));
        Assert.AreEqual(expected == EventKind.Alliance, pact.Alliance == true);
        Assert.AreEqual(expected == EventKind.Trade, pact.Trade);
    }
}
