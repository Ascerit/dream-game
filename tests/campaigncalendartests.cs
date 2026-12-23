using Chronicle;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Tests;

[TestClass]
public sealed class CampaignCalendarTests
{
    [TestMethod]
    public void ArrivalOnFinalDayIsAllowedButFurtherActionsCannotSpendResources()
    {
        var game = new RegionalCampaign(42);
        SettlementId Destination() => game.Location == SettlementId.WhiteFord
            ? SettlementId.AlderCourt : SettlementId.WhiteFord;

        // Align the weekly journeys with the last day using ordinary training days.
        int remaining = (100 - game.Year) * 365 + 365 - game.Day;
        game.EnterSettlement();
        for (int i = 0; i < remaining % RegionalCampaign.RoadDays; i++)
            Assert.IsTrue(game.Train(HeroSkill.Trading));
        game.LeaveSettlement();
        for (int i = 1; i < remaining / RegionalCampaign.RoadDays; i++)
            game.TravelTo(Destination());

        Assert.AreEqual(100, game.Year);
        Assert.AreEqual(358, game.Day);
        game.EnterSettlement();
        Assert.AreEqual(ItemIssue.None, game.CheckItem(ItemId.Iron, ItemAction.Forge));
        game.LeaveSettlement();
        var target = Destination();
        Assert.IsTrue(game.CanTravelTo(target));
        game.TravelTo(target);
        Assert.AreEqual(target, game.Location);
        Assert.AreEqual(100, game.Year);
        Assert.AreEqual(365, game.Day);

        var bag = game.Hero.Inventory;
        var counts = Item.Catalog.Select(item => bag.Count(item.Id)).ToArray();
        int marks = bag.Marks;
        int experience = game.Hero.Experience;
        void AssertUnchanged()
        {
            Assert.AreEqual(100, game.Year);
            Assert.AreEqual(365, game.Day);
            Assert.AreEqual(target, game.Location);
            Assert.AreEqual(experience, game.Hero.Experience);
            Assert.AreEqual(marks, bag.Marks);
            CollectionAssert.AreEqual(counts, Item.Catalog.Select(item => bag.Count(item.Id)).ToArray());
        }

        Assert.IsFalse(game.CanTravelTo(Destination()));
        Assert.ThrowsExactly<InvalidOperationException>(() => game.TravelTo(Destination()));
        AssertUnchanged();
        game.EnterSettlement();
        Assert.IsFalse(game.Train(HeroSkill.Smithing));
        AssertUnchanged();
        Assert.AreEqual(ItemIssue.CannotTrain, game.UseItem(ItemId.Iron, ItemAction.Forge));
        AssertUnchanged();
    }
}
