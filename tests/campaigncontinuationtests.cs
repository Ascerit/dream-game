using Chronicle;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Tests;

[TestClass]
public sealed class CampaignContinuationTests
{
    [TestMethod]
    public void EquippedCourierResumesAcrossNewYearWithoutDuplicateRewards()
    {
        var directory = Directory.CreateTempSubdirectory("dream-game-courier-");
        try
        {
            var path = Path.Combine(directory.FullName, "slot.json");
            var store = new CampaignSaveStore(path);
            var original = new RegionalCampaign(42);
            original.EnterSettlement();
            Assert.AreEqual(ItemIssue.None, original.UseItem(ItemId.Pack, ItemAction.Buy));
            Assert.AreEqual(ItemIssue.None, original.UseItem(ItemId.Pack, ItemAction.Equip));
            Assert.AreEqual(ItemIssue.None, original.UseItem(ItemId.Iron, ItemAction.Buy));
            Assert.IsTrue(original.Train(HeroSkill.Trading));
            Assert.IsTrue(original.Train(HeroSkill.Trading));
            Assert.IsTrue(original.Hero.InvestFocus(HeroSkill.Smithing));
            Assert.IsTrue(original.AcceptDelivery());
            store.Save(original);
            var resumed = store.Load(out bool fromBackup);
            Assert.IsFalse(fromBackup);

            foreach (var game in new[] { original, resumed })
            {
                var bag = game.Hero.Inventory;
                Assert.IsTrue(bag.IsEquipped(ItemId.Pack));
                Assert.AreEqual(2, bag.Count(ItemId.Iron));
                Assert.AreEqual(1, bag.Count(ItemId.Letter));
                Assert.AreEqual(1, game.Hero.Focus(HeroSkill.Smithing));
                Assert.AreEqual(ItemIssue.None, game.UseItem(ItemId.Iron, ItemAction.Forge));
                game.LeaveSettlement();
                game.TravelTo(SettlementId.AlderCourt);
                Assert.AreEqual(51, game.Year);
                Assert.AreEqual(7, game.Day);
                game.EnterSettlement();
                int marks = bag.Marks;
                Assert.IsTrue(game.DeliverLetter());
                Assert.AreEqual(0, bag.Count(ItemId.Letter));
                Assert.AreEqual(marks + RegionalCampaign.DeliveryRewardMarks, bag.Marks);
                int experience = game.Hero.Experience;
                Assert.IsFalse(game.DeliverLetter());
                Assert.AreEqual(marks + RegionalCampaign.DeliveryRewardMarks, bag.Marks);
                Assert.AreEqual(experience, game.Hero.Experience);
            }

            foreach (var site in new[] { SettlementId.WhiteFord, SettlementId.AlderCourt })
                Assert.AreEqual(original.OwnerOf(site), resumed.OwnerOf(site));

            // Compare the complete hero, wallet and ordered world journal, including every entry.
            store.Save(original);
            var expected = File.ReadAllText(path);
            store.Save(resumed);
            Assert.AreEqual(expected, File.ReadAllText(path));
        }
        finally { directory.Delete(recursive: true); }
    }
}
