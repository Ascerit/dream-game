using Chronicle;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Tests;

[TestClass]
public sealed class ThirdWarCouncilTests
{
    [TestMethod]
    [DataRow(6, true, ThirdWarChoice.Envoy, 2, 2, 0, 4, ThirdWarVoteReason.GrainSecured)]
    [DataRow(6, true, ThirdWarChoice.FerryKeeper, 2, 0, 0, 6, ThirdWarVoteReason.GrainSecured)]
    [DataRow(6, false, ThirdWarChoice.FerryKeeper, 2, 0, 3, 3, ThirdWarVoteReason.GrainSecured)]
    [DataRow(6, true, ThirdWarChoice.DukeRichard, 3, 2, 0, 4, ThirdWarVoteReason.RepairFunded)]
    [DataRow(6, true, ThirdWarChoice.NoMeeting, 2, 0, 0, 6, ThirdWarVoteReason.RepairShortfall)]
    [DataRow(9, true, ThirdWarChoice.NoMeeting, 3, 5, 0, 4, ThirdWarVoteReason.RepairFunded)]
    [DataRow(8, true, ThirdWarChoice.NoMeeting, 2, 0, 0, 8, ThirdWarVoteReason.RepairShortfall)]
    [DataRow(5, true, ThirdWarChoice.DukeRichard, 2, 0, 0, 5, ThirdWarVoteReason.RepairShortfall)]
    [DataRow(3, false, ThirdWarChoice.FerryKeeper, 2, 0, 3, 0, ThirdWarVoteReason.GrainSecured)]
    [DataRow(2, true, ThirdWarChoice.Envoy, 2, 2, 0, 0, ThirdWarVoteReason.GrainSecured)]
    [DataRow(0, true, ThirdWarChoice.NoMeeting, 2, 0, 0, 0, ThirdWarVoteReason.RepairShortfall)]
    public void SpringVoteMatchesTheWhiteFordScenario(int treasury, bool trustsCrown, ThirdWarChoice choice,
        int votesFor, int spent, int pledged, int available, ThirdWarVoteReason edmundReason)
    {
        Guid id = Guid.NewGuid();
        var council = new ThirdWarCouncil(id, treasury, trustsCrown);
        Assert.IsNull(council.GetResult(id));
        Assert.AreEqual(treasury, council.TreasuryMarks);
        var offer = council.Offers.Single(option => option.Choice == choice);
        Assert.IsTrue(offer.IsAvailable);
        Assert.AreEqual(pledged, offer.PledgedMarks);

        var result = council.Resolve(id, choice);
        bool war = votesFor == 3;
        bool envoy = choice == ThirdWarChoice.Envoy;
        bool ferry = choice == ThirdWarChoice.FerryKeeper;
        bool dukeFundsWar = war && choice == ThirdWarChoice.DukeRichard;
        Assert.AreEqual(id, result.MeetingId);
        Assert.AreEqual(choice, result.Choice);
        Assert.AreEqual(votesFor, result.VotesFor);
        Assert.AreEqual(5 - votesFor, result.VotesAgainst);
        Assert.AreEqual(war, result.WarDeclared);
        Assert.AreEqual(war ? 3 : 2, result.ActiveWarsAfter);
        Assert.AreEqual(treasury, result.OpeningTreasuryMarks);
        Assert.AreEqual(spent, result.SpentMarks);
        Assert.AreEqual(envoy ? 2 : 0, result.MeetingPaymentMarks);
        Assert.AreEqual(war ? spent : 0, result.WarPaymentMarks);
        Assert.AreEqual(dukeFundsWar ? 3 : 0, result.RichardContributionMarks);
        Assert.AreEqual(pledged, result.PledgedMarks);
        Assert.AreEqual(treasury - spent, result.TreasuryMarks);
        Assert.AreEqual(result.TreasuryMarks, council.TreasuryMarks);
        Assert.AreEqual(available, result.AvailableMarks);
        Assert.AreEqual(available >= 4, result.CanRepairMill);
        Assert.AreEqual(envoy || ferry, result.GrainSecured);
        Assert.AreEqual(envoy, result.BridgeOpenForSeason);
        Assert.AreEqual(envoy, result.BridgeClaimRenounced);
        Assert.AreEqual(ferry, result.AutumnHearingPromised);
        Assert.AreEqual(dukeFundsWar, result.RichardTollRightOnVictory);
        AssertVote(result, ThirdWarMember.Richard, true, ThirdWarVoteReason.AncestralClaim);
        AssertVote(result, ThirdWarMember.Albert, false, ThirdWarVoteReason.WarExhaustion);
        AssertVote(result, ThirdWarMember.Henry, true, ThirdWarVoteReason.FutureDemands);
        AssertVote(result, ThirdWarMember.William, false, ThirdWarVoteReason.TradeAtRisk);
        AssertVote(result, ThirdWarMember.Edmund, war, edmundReason);
    }

    [TestMethod]
    [DataRow(1, ThirdWarChoice.Envoy)]
    [DataRow(2, ThirdWarChoice.FerryKeeper)]
    public void UnaffordableOffersLeaveTheMeetingOpen(int treasury, ThirdWarChoice choice)
    {
        Guid id = Guid.NewGuid();
        var council = new ThirdWarCouncil(id, treasury, ferryKeeperTrustsCrown: false);
        Assert.IsFalse(council.Offers.Single(offer => offer.Choice == choice).IsAvailable);
        Assert.ThrowsExactly<InvalidOperationException>(() => council.Resolve(id, choice));
        Assert.IsNull(council.GetResult(id));
        Assert.AreEqual(treasury, council.TreasuryMarks);
        Assert.IsFalse(council.Resolve(id, ThirdWarChoice.NoMeeting).WarDeclared);
    }

    [TestMethod]
    [DataRow(ThirdWarChoice.DukeRichard, 4, 0)]
    [DataRow(ThirdWarChoice.FerryKeeper, 6, 3)]
    public void ReopeningAndRetryingNeverChargeOrPledgeTwice(ThirdWarChoice choice, int treasury, int pledge)
    {
        Guid id = Guid.NewGuid();
        var council = new ThirdWarCouncil(id, ferryKeeperTrustsCrown: false);
        var first = council.Resolve(id, choice);
        Assert.AreSame(first, council.GetResult(id));
        Assert.AreSame(first, council.Resolve(id, choice));
        Assert.ThrowsExactly<InvalidOperationException>(() => council.Resolve(id, ThirdWarChoice.Envoy));
        Assert.AreEqual(treasury, council.TreasuryMarks);
        Assert.AreEqual(pledge, council.GetResult(id)!.PledgedMarks);
        Assert.AreEqual(treasury - pledge, council.GetResult(id)!.AvailableMarks);
    }

    [TestMethod]
    public void InvalidCommandsCannotChangeTheMeeting()
    {
        Guid id = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        Assert.ThrowsExactly<ArgumentException>(() => new ThirdWarCouncil(Guid.Empty));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new ThirdWarCouncil(id, -1));

        var council = new ThirdWarCouncil(id);
        Assert.HasCount(4, council.Offers);
        Assert.ThrowsExactly<ArgumentException>(() => council.Resolve(other, ThirdWarChoice.Envoy));
        Assert.ThrowsExactly<ArgumentException>(() => council.GetResult(other));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => council.Resolve(id, (ThirdWarChoice)99));
        Assert.AreEqual(6, council.TreasuryMarks);
        Assert.IsNull(council.GetResult(id));
    }

    private static void AssertVote(ThirdWarResult result, ThirdWarMember member, bool inFavor,
        ThirdWarVoteReason reason)
    {
        var vote = result.Votes.Single(vote => vote.Member == member);
        Assert.AreEqual(inFavor, vote.InFavor);
        Assert.AreEqual(reason, vote.Reason);
    }
}
