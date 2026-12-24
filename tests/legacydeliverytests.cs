using Chronicle;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Text.Json.Nodes;

namespace Tests;

[TestClass]
public sealed class LegacyDeliveryTests
{
    [TestMethod]
    [DataRow(1, "Эрик")]
    [DataRow(2, "Агата")]
    public void LetterAtAlderCourtSurvivesMigrationAndPaysOnlyOnce(int version, string name)
    {
        var directory = Directory.CreateTempSubdirectory("dream-game-legacy-");
        try
        {
            string path = Path.Combine(directory.FullName, "slot.json");
            var store = new CampaignSaveStore(path);
            var game = new RegionalCampaign(42);
            game.EnterSettlement();
            Assert.IsTrue(game.AcceptDelivery());
            game.LeaveSettlement();
            game.TravelTo(SettlementId.AlderCourt);
            game.EnterSettlement();
            store.Save(game);

            // The world schema is shared. v1 had no hero, v2 stored only identity and logistics.
            var slot = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            slot["version"] = version;
            if (version == 1)
                slot.Remove("hero");
            else
                slot["hero"] = JsonNode.Parse("""{"ageAtStart":25,"family":2,"logistics":15,"name":"Агата","sex":1,"training":0}""");
            File.WriteAllText(path, slot.ToJsonString());

            var migrated = store.Load(out bool backup);
            Assert.IsFalse(backup);
            Assert.AreEqual(name, migrated.Hero.Name);
            Assert.AreEqual(SettlementId.AlderCourt, migrated.Location);
            Assert.IsTrue(migrated.IsInsideSettlement);
            Assert.AreEqual(DeliveryStage.CarryingLetter, migrated.Delivery);
            Assert.AreEqual(1, migrated.Hero.Inventory.Count(ItemId.Letter));
            Assert.AreEqual(8, migrated.Hero.Inventory.Marks);
            Assert.AreEqual(0, migrated.Hero.Experience);
            Assert.AreEqual(15, migrated.Hero.Logistics);

            Assert.IsTrue(migrated.DeliverLetter());
            AssertPaid(migrated);
            store.Save(migrated);
            Assert.AreEqual(4, JsonNode.Parse(File.ReadAllText(path))!["version"]!.GetValue<int>());
            var restored = store.Load(out backup);
            Assert.IsFalse(backup);
            Assert.AreEqual(name, restored.Hero.Name);
            Assert.AreEqual(SettlementId.AlderCourt, restored.Location);
            Assert.IsTrue(restored.IsInsideSettlement);
            Assert.IsFalse(restored.DeliverLetter());
            AssertPaid(restored);
        }
        finally { directory.Delete(recursive: true); }
    }

    private static void AssertPaid(RegionalCampaign game)
    {
        Assert.AreEqual(DeliveryStage.Completed, game.Delivery);
        Assert.AreEqual(0, game.Hero.Inventory.Count(ItemId.Letter));
        Assert.AreEqual(11, game.Hero.Inventory.Marks);
        Assert.AreEqual(200, game.Hero.Experience);
        Assert.AreEqual(16, game.Hero.Logistics);
    }
}
