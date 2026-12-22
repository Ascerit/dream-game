using Chronicle;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Tests;

[TestClass]
public sealed class InventoryTests
{
    [TestMethod]
    public void EquipmentUsesRealStrengthAndOneSlotWithoutChangingTheBaseHero()
    {
        var game = new RegionalCampaign();
        var hero = game.Hero;
        var bag = hero.Inventory;
        int originalWeight = bag.WeightGrams;
        int smithing = hero.PracticeGain(HeroSkill.Smithing);
        int logistics = hero.PracticeGain(HeroSkill.Logistics);
        Assert.AreEqual(10000, hero.CapacityGrams);
        Assert.AreEqual(8, bag.Marks);
        Assert.AreEqual(ItemId.Shirt, bag.Worn(GearSlot.Body));
        Assert.AreEqual(ItemIssue.None, game.UseItem(ItemId.Hammer, ItemAction.Equip));
        Assert.AreEqual(smithing + 10, hero.PracticeGain(HeroSkill.Smithing));
        Assert.AreEqual(ItemIssue.Equipped, game.UseItem(ItemId.Hammer, ItemAction.Equip));
        Assert.AreEqual(ItemIssue.None, game.UseItem(ItemId.Knife, ItemAction.Equip));
        Assert.AreEqual(ItemId.Knife, bag.Worn(GearSlot.Hand));
        Assert.AreEqual(1, bag.Count(ItemId.Hammer));
        Assert.AreEqual(smithing, hero.PracticeGain(HeroSkill.Smithing));
        Assert.AreEqual(logistics + 5, hero.PracticeGain(HeroSkill.Logistics));
        Assert.AreEqual(ItemIssue.None, game.UseItem(ItemId.Knife, ItemAction.Remove));
        Assert.AreEqual(logistics, hero.PracticeGain(HeroSkill.Logistics));
        Assert.AreEqual(originalWeight, bag.WeightGrams);
        Assert.AreEqual(0, hero.Experience);
        Assert.AreEqual(11, hero.Strength);
    }

    [TestMethod]
    public void UnavailableActionsSpendNothingAndRaisingStrengthUnlocksTheHammer()
    {
        var game = new RegionalCampaign(new CampaignHero(family: FamilyOrigin.Merchants));
        var bag = game.Hero.Inventory;
        Assert.AreEqual(1, bag.Count(ItemId.Scales));
        Assert.AreEqual(ItemIssue.NeedSettlement, game.UseItem(ItemId.Hammer, ItemAction.Buy));
        Assert.AreEqual(ItemIssue.Missing, game.UseItem(ItemId.Hammer, ItemAction.Equip));
        Assert.AreEqual(ItemIssue.Invalid, game.UseItem((ItemId)100, ItemAction.Sell));
        game.EnterSettlement();
        Assert.AreEqual(ItemIssue.None, game.UseItem(ItemId.Hammer, ItemAction.Buy));
        Assert.AreEqual(ItemIssue.None, game.UseItem(ItemId.Scales, ItemAction.Equip));
        Assert.AreEqual(ItemIssue.NeedStrength, game.UseItem(ItemId.Hammer, ItemAction.Equip));
        Assert.AreEqual(ItemId.Scales, bag.Worn(GearSlot.Hand));
        Assert.AreEqual(ItemIssue.Equipped, game.UseItem(ItemId.Scales, ItemAction.Sell));
        Assert.AreEqual(ItemIssue.InsufficientFunds, game.UseItem(ItemId.Doublet, ItemAction.Buy));
        Assert.AreEqual(ItemIssue.AlreadyOwned, game.UseItem(ItemId.Hammer, ItemAction.Buy));
        Assert.AreEqual(4, bag.Marks);
        Assert.AreEqual(362, game.Day);
        int capacity = game.Hero.CapacityGrams;
        while (game.Hero.Level < 4) Assert.IsTrue(game.Train(HeroSkill.Trading));
        Assert.IsTrue(game.Hero.Raise(HeroAttribute.Strength));
        Assert.AreEqual(capacity + 500, game.Hero.CapacityGrams);
        Assert.AreEqual(ItemIssue.None, game.UseItem(ItemId.Hammer, ItemAction.Equip));
        Assert.AreEqual(ItemIssue.None, game.UseItem(ItemId.Scales, ItemAction.Sell));
        Assert.AreEqual(6, bag.Marks);
        Assert.AreEqual(0, bag.Count(ItemId.Scales));
        Assert.AreEqual(ItemIssue.Missing, game.UseItem(ItemId.Scales, ItemAction.Sell));
        Assert.AreEqual(6, bag.Marks);
    }

    [TestMethod]
    public void PackCapacityAndStackedIronAreCheckedBeforeEveryTransaction()
    {
        var game = new RegionalCampaign();
        var bag = game.Hero.Inventory;
        game.EnterSettlement();
        Assert.AreEqual(ItemIssue.None, game.UseItem(ItemId.Pack, ItemAction.Buy));
        Assert.AreEqual(ItemIssue.None, game.UseItem(ItemId.Iron, ItemAction.Buy));
        Assert.AreEqual(ItemIssue.TooHeavy, game.UseItem(ItemId.Iron, ItemAction.Buy));
        Assert.AreEqual(2, bag.Marks);
        Assert.AreEqual(2, bag.Count(ItemId.Iron));
        Assert.AreEqual(ItemIssue.None, game.UseItem(ItemId.Pack, ItemAction.Equip));
        Assert.AreEqual(15000, game.Hero.CapacityGrams);
        Assert.AreEqual(ItemIssue.None, game.UseItem(ItemId.Iron, ItemAction.Buy));
        Assert.AreEqual(0, bag.Marks);
        Assert.AreEqual(3, bag.Count(ItemId.Iron));
        Assert.AreEqual(ItemIssue.TooHeavy, game.UseItem(ItemId.Pack, ItemAction.Remove));
        Assert.AreEqual(ItemIssue.None, game.UseItem(ItemId.Hammer, ItemAction.Equip));
        int preview = game.ForgingGain;
        Assert.AreEqual(game.Hero.PracticeGain(HeroSkill.Smithing) + 25, preview);
        Assert.AreEqual(ItemIssue.None, game.UseItem(ItemId.Iron, ItemAction.Forge));
        Assert.AreEqual(363, game.Day);
        Assert.AreEqual(preview, game.Hero.Experience);
        Assert.AreEqual(2, bag.Count(ItemId.Iron));
        Assert.AreEqual(ItemIssue.None, game.UseItem(ItemId.Pack, ItemAction.Remove));
        Assert.AreEqual(10000, game.Hero.CapacityGrams);
        Assert.AreEqual(ItemIssue.None, game.UseItem(ItemId.Iron, ItemAction.Sell));
        Assert.AreEqual(1, bag.Count(ItemId.Iron));
        Assert.AreEqual(1, bag.Marks);
        game.LeaveSettlement();
        Assert.AreEqual(ItemIssue.NeedSettlement, game.UseItem(ItemId.Iron, ItemAction.Forge));
        Assert.AreEqual(363, game.Day);
    }

    [TestMethod]
    public void LetterIsProtectedAndPaymentIsSeparateFromAvailableMoney()
    {
        var game = new RegionalCampaign(new CampaignHero(family: FamilyOrigin.Farmers));
        var bag = game.Hero.Inventory;
        Assert.AreEqual(1, bag.Count(ItemId.Boots));
        game.EnterSettlement();
        Assert.IsTrue(game.AcceptDelivery());
        Assert.IsFalse(game.AcceptDelivery());
        foreach (var action in Enum.GetValues<ItemAction>())
            Assert.AreEqual(ItemIssue.QuestItem, game.UseItem(ItemId.Letter, action));
        Assert.AreEqual(1, bag.Count(ItemId.Letter));
        Assert.IsFalse(game.DeliverLetter());
        Assert.AreEqual(8, bag.Marks);
        game.LeaveSettlement();
        game.TravelTo(SettlementId.AlderCourt);
        game.EnterSettlement();
        Assert.IsTrue(game.DeliverLetter());
        Assert.AreEqual(0, bag.Count(ItemId.Letter));
        Assert.AreEqual(11, bag.Marks);
        Assert.AreEqual(ItemIssue.None, game.UseItem(ItemId.Doublet, ItemAction.Buy));
        Assert.AreEqual(ItemIssue.None, game.UseItem(ItemId.Doublet, ItemAction.Equip));
        Assert.AreEqual(ItemId.Doublet, bag.Worn(GearSlot.Body));
        Assert.AreEqual(1, bag.Count(ItemId.Shirt));
        Assert.IsFalse(game.DeliverLetter());
        Assert.AreEqual(5, bag.Marks);
        Assert.AreEqual(3, game.DeliveryPayment);
    }
}
