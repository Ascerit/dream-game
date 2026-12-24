using Chronicle;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static Chronicle.SettlementId;

namespace Tests;

[TestClass]
public sealed class FirstContractTests
{
    [TestMethod]
    [DataRow(WhiteFord, AlderCourt, SealedCargo.Grain)]
    [DataRow(AlderCourt, WhiteFord, SealedCargo.Iron)]
    public void LastDepartureReservesOneLoadAndPaysExactlyOnce(
        SettlementId from, SettlementId to, SealedCargo cargo)
    {
        foreach (int initial in new[] { 0, 1, 2, 8 })
        {
            int marks = initial;
            var contract = new FirstContract();
            Assert.IsTrue(contract.TryAccept(from, 2000, 7, ref marks));
            Assert.IsFalse(contract.TryAccept(from, 4000, 7, ref marks));
            Assert.IsFalse(contract.Decline());
            Assert.IsFalse(contract.TryDeliver(from, ref marks));
            Assert.IsFalse(contract.TryDeliver((SettlementId)99, ref marks));
            Assert.AreEqual(ContractStage.InTransit, contract.Stage);
            Assert.IsFalse(contract.CanBuyMarketGoods);
            Assert.AreEqual(cargo, contract.Cargo);
            Assert.AreEqual(2000, contract.WeightGrams);
            Assert.AreEqual(Math.Min(initial, 2), contract.Deposit);
            Assert.AreEqual(initial - contract.Deposit, marks);
            Assert.AreEqual(contract.Deposit + 2, contract.Reserve);

            Assert.IsTrue(contract.TryDeliver(to, ref marks));
            Assert.IsFalse(contract.TryDeliver(to, ref marks));
            Assert.IsFalse(contract.TryAccept(to, 2000, 7, ref marks));
            Assert.AreEqual(initial + 2, marks);
            Assert.AreEqual(ContractStage.Paid, contract.Stage);
            Assert.AreEqual(SealedCargo.None, contract.Cargo);
            Assert.AreEqual(0, contract.WeightGrams);
            Assert.AreEqual(0, contract.Reserve);
            Assert.IsTrue(contract.CanBuyMarketGoods);
        }
    }

    [TestMethod]
    public void FailedChecksAndDeferralPreserveOfferUntilReturnJourney()
    {
        var game = new RegionalCampaign(42);
        var contract = new FirstContract();
        int marks = game.Hero.Inventory.Marks;
        Assert.IsFalse(contract.TryAccept(null, 2000, 7, ref marks));
        Assert.IsFalse(contract.TryAccept((SettlementId)99, 2000, 7, ref marks));
        Assert.IsFalse(contract.TryAccept(WhiteFord, 1999, 7, ref marks));
        Assert.IsFalse(contract.TryAccept(WhiteFord, 2000, 6, ref marks));
        Assert.AreEqual(game.Hero.Inventory.Marks, marks);
        Assert.AreEqual(0, contract.Reserve);
        Assert.AreEqual(0, contract.WeightGrams);

        game.EnterSettlement();
        Assert.IsTrue(game.AcceptDelivery());
        game.LeaveSettlement();
        game.TravelTo(AlderCourt);
        game.EnterSettlement();
        Assert.IsTrue(game.DeliverLetter());
        marks = game.Hero.Inventory.Marks;
        Assert.AreEqual(11, marks);
        Assert.AreEqual(ContractStage.Available, contract.Stage);
        Assert.IsFalse(contract.CanBuyMarketGoods);
        Assert.IsTrue(contract.TryAccept(game.Location, 2000, 7, ref marks));
        Assert.IsTrue(contract.TryDeliver(WhiteFord, ref marks));
        Assert.AreEqual(13, marks);
    }

    [TestMethod]
    public void ExplicitRefusalPermanentlyReleasesTheMarket()
    {
        var contract = new FirstContract();
        int marks = 8;
        Assert.IsTrue(contract.Decline());
        Assert.IsFalse(contract.Decline());
        Assert.IsFalse(contract.TryAccept(WhiteFord, 2000, 7, ref marks));
        Assert.IsFalse(contract.TryDeliver(AlderCourt, ref marks));
        Assert.AreEqual(ContractStage.Declined, contract.Stage);
        Assert.IsTrue(contract.CanBuyMarketGoods);
        Assert.AreEqual(8, marks);
    }

    [TestMethod]
    public void OverflowCannotConsumeTheShipment()
    {
        var contract = new FirstContract();
        int marks = 2;
        Assert.IsTrue(contract.TryAccept(WhiteFord, 2000, 7, ref marks));
        marks = int.MaxValue;
        Assert.IsFalse(contract.TryDeliver(AlderCourt, ref marks));
        Assert.AreEqual(int.MaxValue, marks);
        Assert.AreEqual(4, contract.Reserve);
        Assert.AreEqual(2000, contract.WeightGrams);
        marks -= 4;
        Assert.IsTrue(contract.TryDeliver(AlderCourt, ref marks));
        Assert.AreEqual(int.MaxValue, marks);
    }
}
