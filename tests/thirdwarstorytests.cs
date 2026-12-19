using Chronicle;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Tests;

[TestClass]
public sealed class ThirdWarStoryTests
{
    [TestMethod]
    [DataRow(true, ThirdWarAutumnChoice.HoldHearing, true, 0)]
    [DataRow(true, ThirdWarAutumnChoice.PostponeHearing, false, 3)]
    [DataRow(false, ThirdWarAutumnChoice.HoldHearing, false, 3)]
    [DataRow(false, ThirdWarAutumnChoice.PostponeHearing, false, 3)]
    public void AutumnChoiceChangesRichardAndTheNextFerryOffer(bool initialTrust, ThirdWarAutumnChoice choice,
        bool expectedTrust, int nextPledge)
    {
        var story = new ThirdWarStory(Guid.NewGuid(), ferryKeeperTrustsCrown: initialTrust);
        Guid springId = story.Spring.MeetingId;
        var spring = story.Spring.Resolve(springId, ThirdWarChoice.FerryKeeper);
        Assert.IsTrue(story.CanResolveAutumn);
        Assert.IsFalse(story.CanStartNextSpring);
        Assert.IsNull(story.AutumnResult);

        var autumn = story.ResolveAutumn(springId, choice);
        bool held = choice == ThirdWarAutumnChoice.HoldHearing;
        Assert.AreEqual(springId, autumn.SpringMeetingId);
        Assert.AreEqual(choice, autumn.Choice);
        Assert.AreEqual(held, autumn.PromiseKept);
        Assert.AreEqual(held, autumn.FerryRightConfirmed);
        Assert.AreEqual(!held, autumn.RichardSupportsReform);
        Assert.AreEqual(expectedTrust, autumn.FerryKeeperTrustsCrown);
        Assert.AreEqual(expectedTrust, story.FerryKeeperTrustsCrown);
        Assert.AreEqual(spring.PledgedMarks, autumn.ReleasedPledgeMarks);
        Assert.AreEqual(spring.AvailableMarks + spring.PledgedMarks, autumn.AvailableMarks);
        Assert.IsFalse(story.CanResolveAutumn);
        Assert.IsTrue(story.CanStartNextSpring);

        Guid nextId = Guid.NewGuid();
        var next = story.StartNextSpring(nextId, 6);
        Assert.AreSame(next, story.Spring);
        Assert.AreEqual(nextId, next.MeetingId);
        Assert.IsNull(story.AutumnResult);
        Assert.AreEqual(nextPledge, next.Offers.Single(offer => offer.Choice == ThirdWarChoice.FerryKeeper).PledgedMarks);
        var nextVote = next.Resolve(nextId, ThirdWarChoice.FerryKeeper);
        Assert.AreEqual(nextPledge, nextVote.PledgedMarks);
        Assert.AreEqual(6 - nextPledge, nextVote.AvailableMarks);
        Assert.IsTrue(nextVote.GrainSecured);
    }

    [TestMethod]
    public void ThereIsNoHearingBeforeSpringOrWithoutTheFerryPromise()
    {
        Guid id = Guid.NewGuid();
        var story = new ThirdWarStory(id, treasuryMarks: 9);
        Assert.IsFalse(story.CanResolveAutumn);
        Assert.IsFalse(story.CanStartNextSpring);
        Assert.ThrowsExactly<InvalidOperationException>(() => story.ResolveAutumn(id, ThirdWarAutumnChoice.HoldHearing));
        story.Spring.Resolve(id, ThirdWarChoice.NoMeeting);
        Assert.IsFalse(story.CanResolveAutumn);
        Assert.IsTrue(story.CanStartNextSpring);
        Assert.ThrowsExactly<InvalidOperationException>(() => story.ResolveAutumn(id, ThirdWarAutumnChoice.PostponeHearing));
        Assert.IsNull(story.AutumnResult);
        var next = story.StartNextSpring(Guid.NewGuid(), 8);
        Assert.AreEqual(8, next.OpeningTreasuryMarks);
        Assert.IsTrue(story.FerryKeeperTrustsCrown);
    }

    [TestMethod]
    public void TrustRemainsLostAcrossASpringWithoutAFerryPromise()
    {
        var story = new ThirdWarStory(Guid.NewGuid());
        var spring = story.Spring;
        spring.Resolve(spring.MeetingId, ThirdWarChoice.FerryKeeper);
        story.ResolveAutumn(spring.MeetingId, ThirdWarAutumnChoice.PostponeHearing);
        var second = story.StartNextSpring(Guid.NewGuid(), 6);
        second.Resolve(second.MeetingId, ThirdWarChoice.Envoy);
        var third = story.StartNextSpring(Guid.NewGuid(), 2);
        var ferry = third.Offers.Single(offer => offer.Choice == ThirdWarChoice.FerryKeeper);
        Assert.IsFalse(story.FerryKeeperTrustsCrown);
        Assert.AreEqual(3, ferry.PledgedMarks);
        Assert.IsFalse(ferry.IsAvailable);
        Assert.AreEqual(2, third.TreasuryMarks);
    }

    [TestMethod]
    public void ReopeningAutumnDoesNotReleaseThePledgeTwice()
    {
        var story = new ThirdWarStory(Guid.NewGuid(), ferryKeeperTrustsCrown: false);
        Guid id = story.Spring.MeetingId;
        var spring = story.Spring.Resolve(id, ThirdWarChoice.FerryKeeper);
        Assert.AreEqual(3, spring.AvailableMarks);
        var first = story.ResolveAutumn(id, ThirdWarAutumnChoice.PostponeHearing);
        Assert.AreSame(first, story.AutumnResult);
        Assert.AreSame(first, story.ResolveAutumn(id, ThirdWarAutumnChoice.PostponeHearing));
        Assert.ThrowsExactly<InvalidOperationException>(() => story.ResolveAutumn(id, ThirdWarAutumnChoice.HoldHearing));
        Assert.AreEqual(3, first.ReleasedPledgeMarks);
        Assert.AreEqual(6, first.AvailableMarks);
        Assert.AreEqual(3, spring.AvailableMarks);
    }

    [TestMethod]
    public void InvalidCommandsLeaveTheCurrentSeasonIntact()
    {
        Guid id = Guid.NewGuid();
        Guid nextId = Guid.NewGuid();
        var story = new ThirdWarStory(id);
        var first = story.Spring;
        Assert.ThrowsExactly<InvalidOperationException>(() => story.StartNextSpring(nextId, 6));
        first.Resolve(id, ThirdWarChoice.FerryKeeper);
        Assert.ThrowsExactly<InvalidOperationException>(() => story.StartNextSpring(nextId, 6));
        Assert.ThrowsExactly<ArgumentException>(() => story.ResolveAutumn(nextId, ThirdWarAutumnChoice.HoldHearing));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => story.ResolveAutumn(id, (ThirdWarAutumnChoice)0));
        Assert.AreSame(first, story.Spring);
        Assert.IsNull(story.AutumnResult);
        var autumn = story.ResolveAutumn(id, ThirdWarAutumnChoice.HoldHearing);
        Assert.ThrowsExactly<ArgumentException>(() => story.StartNextSpring(id, 6));
        Assert.ThrowsExactly<ArgumentException>(() => story.StartNextSpring(Guid.Empty, 6));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => story.StartNextSpring(nextId, -1));
        Assert.AreSame(autumn, story.AutumnResult);
        var next = story.StartNextSpring(nextId, 6);
        next.Resolve(nextId, ThirdWarChoice.Envoy);
        Assert.ThrowsExactly<ArgumentException>(() => story.ResolveAutumn(id, ThirdWarAutumnChoice.HoldHearing));
        Assert.ThrowsExactly<ArgumentException>(() => story.StartNextSpring(id, 6));
        Assert.AreSame(next, story.Spring);
    }
}
