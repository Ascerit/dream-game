using Chronicle;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Tests;

[TestClass]
public sealed class CampaignSaveStoreTests
{
    [TestMethod]
    [DataRow(269)]
    [DataRow(268)]
    [DataRow(18)]
    public void DisplacedCapitalRequiresAValidBackup(int capital)
    {
        var (directory, path) = CreateSlot();
        try
        {
            var store = new CampaignSaveStore(path);
            var game = new RegionalCampaign();
            game.EnterSettlement();
            game.AcceptDelivery();
            game.LeaveSettlement();
            game.TravelTo(SettlementId.AlderCourt);
            game.EnterSettlement();
            Assert.IsTrue(game.DeliverLetter());
            store.Save(game);
            store.Save(game);

            var save = JsonNode.Parse(File.ReadAllText(path))!;
            var world = save["world"]!;
            var provinces = world["Provinces"]!;
            world["Realms"]![0]!["Capital"] = capital;
            provinces[capital]!["Home"] = 0;
            provinces[capital]!["Owner"] = provinces[19]!["Owner"]!.GetValue<int>();
            File.WriteAllText(path, save.ToJsonString());

            var restored = store.Load(out bool fromBackup);
            Assert.IsTrue(fromBackup);
            Assert.AreEqual(DeliveryStage.Completed, restored.Delivery);
            foreach (var site in new[] { SettlementId.WhiteFord, SettlementId.AlderCourt })
                Assert.AreEqual(game.OwnerOf(site), restored.OwnerOf(site));

            File.Delete(path + ".bak");
            Assert.ThrowsExactly<InvalidDataException>(() => store.Load(out _));
        }
        finally { DeleteSlot(directory, path); }
    }

    [TestMethod]
    public void EquipmentAndPurchasesSurviveAndMalformedInventoryIsRejected()
    {
        var (directory, path) = CreateSlot();
        try
        {
            var store = new CampaignSaveStore(path);
            var game = new RegionalCampaign();
            game.EnterSettlement();
            game.AcceptDelivery();
            game.UseItem(ItemId.Hammer, ItemAction.Equip);
            game.UseItem(ItemId.Iron, ItemAction.Buy);
            store.Save(game);
            var saved = File.ReadAllText(path);
            var bag = store.Load(out _).Hero.Inventory;
            Assert.AreEqual(6, bag.Marks);
            Assert.AreEqual(ItemId.Hammer, bag.Worn(GearSlot.Hand));
            Assert.AreEqual(2, bag.Count(ItemId.Iron));
            Assert.AreEqual(1, bag.Count(ItemId.Letter));
            foreach (var edit in new Action<JsonNode>[]
            {
                b => b["marks"] = -1,
                b => b["marks"] = int.MaxValue,
                b => b["counts"]![(int)ItemId.Letter - 1] = 0,
                b => b["counts"]![(int)ItemId.Iron - 1] = int.MaxValue,
                b => b["counts"]![(int)ItemId.Hammer - 1] = 0,
                b => b["slots"]![(int)GearSlot.Body] = (int)ItemId.Hammer,
                b => b["slots"]![(int)GearSlot.Hand] = 99
            })
            {
                var invalid = JsonNode.Parse(saved)!;
                edit(invalid["hero"]!["inventory"]!);
                File.WriteAllText(path, invalid.ToJsonString());
                Assert.ThrowsExactly<InvalidDataException>(() => store.Load(out _));
            }
        }
        finally { DeleteSlot(directory, path); }
    }

    [TestMethod]
    public void VersionThreeRestoresTheLetterAndOnlyPaysOnceAfterMigration()
    {
        var (directory, path) = CreateSlot();
        try
        {
            var store = new CampaignSaveStore(path);
            var game = new RegionalCampaign();
            game.EnterSettlement();
            game.AcceptDelivery();
            store.Save(game);
            var old = JsonNode.Parse(File.ReadAllText(path))!;
            old["hero"]!.AsObject().Remove("inventory");
            File.WriteAllText(path, old.ToJsonString());
            Assert.ThrowsExactly<InvalidDataException>(() => store.Load(out _));
            old["version"] = 3;
            File.WriteAllText(path, old.ToJsonString());
            var loaded = store.Load(out _);
            Assert.AreEqual(8, loaded.Hero.Inventory.Marks);
            Assert.AreEqual(1, loaded.Hero.Inventory.Count(ItemId.Letter));
            loaded.LeaveSettlement();
            loaded.TravelTo(SettlementId.AlderCourt);
            loaded.EnterSettlement();
            Assert.IsTrue(loaded.DeliverLetter());
            loaded.UseItem(ItemId.Boots, ItemAction.Buy);
            store.Save(loaded);
            var restored = store.Load(out _);
            Assert.IsFalse(restored.DeliverLetter());
            Assert.AreEqual(7, restored.Hero.Inventory.Marks);
            Assert.AreEqual(0, restored.Hero.Inventory.Count(ItemId.Letter));
            Assert.AreEqual(1, restored.Hero.Inventory.Count(ItemId.Boots));
        }
        finally { DeleteSlot(directory, path); }
    }

    [TestMethod]
    public void ManualAttributesFocusAndPartialPracticeRoundTripAndInvalidSpendingIsRefused()
    {
        var (directory, path) = CreateSlot();
        try
        {
            var store = new CampaignSaveStore(path);
            var draft = new StartingAttributes(FamilyOrigin.Smiths, Apprenticeship.Caravan);
            draft.Change(HeroAttribute.Strength, -1);
            draft.Change(HeroAttribute.Endurance, 1);
            var game = new RegionalCampaign(new CampaignHero(), allocation: draft);
            game.EnterSettlement();
            while (game.Hero.Level < 4) Assert.IsTrue(game.Train(HeroSkill.Smithing));
            Assert.IsTrue(game.Hero.InvestFocus(HeroSkill.Smithing));
            Assert.IsTrue(game.Hero.Raise(HeroAttribute.Intelligence));
            game.Train(HeroSkill.Smithing);
            store.Save(game);
            string original = File.ReadAllText(path);
            var loaded = store.Load(out _);
            Assert.AreEqual(10, loaded.Hero.Strength);
            Assert.AreEqual(10, loaded.Hero.Intelligence);
            Assert.AreEqual(0, loaded.Hero.FreeAttributes);
            Assert.AreEqual(2, loaded.Hero.FreeFocus);
            Assert.AreEqual(120, loaded.Hero.LearningPercent(HeroSkill.Smithing));
            Assert.AreEqual(game.Hero.Experience, loaded.Hero.Experience);
            game.Train(HeroSkill.Smithing);
            loaded.Train(HeroSkill.Smithing);
            Assert.AreEqual(game.Hero.Smithing, loaded.Hero.Smithing);
            Assert.AreEqual(game.Hero.RankProgress(HeroSkill.Smithing), loaded.Hero.RankProgress(HeroSkill.Smithing));
            foreach (var (key, value) in new[] { ("attributes", 11), ("focus", 4), ("practice", -1), ("practice", int.MaxValue) })
            {
                var invalid = JsonNode.Parse(original)!;
                invalid["hero"]![key]![0] = value;
                File.WriteAllText(path, invalid.ToJsonString());
                Assert.ThrowsExactly<InvalidDataException>(() => store.Load(out _));
            }
        }
        finally { DeleteSlot(directory, path); }
    }

    [TestMethod]
    public void VersionTwoKeepsTheOldHeroAndCreditsOnlyTheCompletedLetter()
    {
        var (directory, path) = CreateSlot();
        try
        {
            var store = new CampaignSaveStore(path);
            store.Save(new RegionalCampaign());
            var old = JsonNode.Parse(File.ReadAllText(path))!;
            old["version"] = 2;
            old["hero"] = JsonNode.Parse("""{"ageAtStart":25,"family":2,"logistics":16,"name":"Агата","sex":1,"training":0}""");
            old["delivery"] = (int)DeliveryStage.Completed;
            File.WriteAllText(path, old.ToJsonString());
            var loaded = store.Load(out _);
            Assert.AreEqual("Агата", loaded.Hero.Name);
            Assert.AreEqual(11, loaded.Hero.Inventory.Marks);
            Assert.AreEqual(1, loaded.Hero.Inventory.Count(ItemId.Scales));
            Assert.AreEqual(16, loaded.Hero.Logistics);
            Assert.AreEqual(10, loaded.Hero.Trading);
            Assert.AreEqual(200, loaded.Hero.Experience);
            Assert.AreEqual(1, loaded.Hero.FreeFocus);
            Assert.IsFalse(loaded.DeliverLetter());
            store.Save(loaded);
            Assert.AreEqual(200, store.Load(out _).Hero.Experience);
        }
        finally { DeleteSlot(directory, path); }
    }

    [TestMethod]
    public void DeliverySurvivesLoadingAndTheRestoredWorldAdvancesIdentically()
    {
        var (directory, path) = CreateSlot();
        try
        {
            var store = new CampaignSaveStore(path);
            var original = new RegionalCampaign();
            Assert.IsFalse(store.HasSave);
            Assert.IsFalse(original.AcceptDelivery());
            original.EnterSettlement();
            Assert.IsFalse(original.CanTravelTo(SettlementId.AlderCourt));
            Assert.IsTrue(original.AcceptDelivery());
            Assert.IsFalse(original.AcceptDelivery());
            Assert.IsFalse(original.DeliverLetter());
            original.LeaveSettlement();
            original.TravelTo(SettlementId.AlderCourt);
            Assert.IsFalse(original.DeliverLetter());
            original.EnterSettlement();
            store.Save(original);
            string saved = File.ReadAllText(path);

            var loaded = store.Load(out bool fromBackup);
            Assert.IsFalse(fromBackup);
            Assert.IsTrue(loaded.IsInsideSettlement);
            Assert.AreEqual(SettlementId.AlderCourt, loaded.Location);
            Assert.AreEqual(51, loaded.Year);
            Assert.AreEqual(4, loaded.Day);
            Assert.AreEqual(original.Journal.Count, loaded.Journal.Count);
            Assert.AreEqual(DeliveryStage.CarryingLetter, loaded.Delivery);
            Assert.AreEqual(0, loaded.DeliveryPayment);
            store.Save(loaded);
            Assert.AreEqual(saved, File.ReadAllText(path));

            Assert.IsTrue(loaded.DeliverLetter());
            Assert.IsFalse(loaded.DeliverLetter());
            store.Save(loaded);
            loaded = store.Load(out _);
            Assert.AreEqual(DeliveryStage.Completed, loaded.Delivery);
            Assert.AreEqual(RegionalCampaign.DeliveryRewardMarks, loaded.DeliveryPayment);
            Assert.IsFalse(loaded.DeliverLetter());

            Assert.IsTrue(original.DeliverLetter());
            TravelToNextYear(original);
            TravelToNextYear(loaded);
            store.Save(original);
            string nextYear = File.ReadAllText(path);
            store.Save(loaded);
            Assert.AreEqual(nextYear, File.ReadAllText(path));
        }
        finally { DeleteSlot(directory, path); }
    }

    [TestMethod]
    public void DamagedPrimaryUsesBackupAndANewerVersionIsRefused()
    {
        var (directory, path) = CreateSlot();
        try
        {
            var campaign = new RegionalCampaign();
            var store = new CampaignSaveStore(path);
            store.Save(campaign);
            campaign.TravelTo(SettlementId.AlderCourt);
            store.Save(campaign);
            Assert.IsTrue(File.Exists(path + ".bak"));

            File.WriteAllText(path, "{\"version\":1,");
            var fallback = store.Load(out bool fromBackup);
            Assert.IsTrue(fromBackup);
            Assert.AreEqual(SettlementId.WhiteFord, fallback.Location);
            Assert.AreEqual(362, fallback.Day);
            store.Save(campaign);
            File.WriteAllText(path, "{\"version\":1,");
            Assert.AreEqual(362, store.Load(out _).Day);

            File.WriteAllText(path, "{\"version\":5}");
            Assert.ThrowsExactly<CampaignSaveVersionException>(() => store.Load(out _));
            Assert.ThrowsExactly<CampaignSaveVersionException>(() => store.Save(campaign));
            Assert.AreEqual("{\"version\":5}", File.ReadAllText(path));
        }
        finally { DeleteSlot(directory, path); }
    }

    [TestMethod]
    public void BackgroundAndPracticeSurviveSavingAndOldCampaignsKeepTheirReward()
    {
        var (directory, path) = CreateSlot();
        try
        {
            var store = new CampaignSaveStore(path);
            var hero = new CampaignHero(" Анна-Мария ", HeroSex.Female, 26, FamilyOrigin.Merchants, Apprenticeship.Market);
            var game = new RegionalCampaign(hero);
            game.EnterSettlement();
            game.AcceptDelivery();
            game.LeaveSettlement();
            game.TravelTo(SettlementId.AlderCourt);
            game.EnterSettlement();
            Assert.IsTrue(game.DeliverLetter());
            store.Save(game);
            var saved = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            var loaded = store.Load(out _);
            Assert.AreEqual("Анна-Мария", loaded.Hero.Name);
            Assert.AreEqual(HeroSex.Female, loaded.Hero.Sex);
            Assert.AreEqual(26, loaded.HeroAge);
            Assert.AreEqual(25, loaded.Hero.Trading);
            Assert.AreEqual(1, loaded.Hero.Logistics);
            Assert.AreEqual(0, hero.Logistics);
            Assert.IsFalse(loaded.DeliverLetter());
            Assert.AreEqual(1, loaded.Hero.Logistics);
            TravelToNextYear(loaded);
            Assert.AreEqual(27, loaded.HeroAge);

            saved.Remove("hero");
            File.WriteAllText(path, saved.ToJsonString());
            Assert.ThrowsExactly<InvalidDataException>(() => store.Load(out _));
            saved["version"] = 1;
            File.WriteAllText(path, saved.ToJsonString());
            var migrated = store.Load(out bool backup);
            Assert.IsFalse(backup);
            Assert.AreEqual("Эрик", migrated.Hero.Name);
            Assert.AreEqual(11, migrated.Hero.Inventory.Marks);
            Assert.AreEqual(16, migrated.Hero.Logistics);
            Assert.IsFalse(migrated.DeliverLetter());
            Assert.AreEqual(3, migrated.DeliveryPayment);
            store.Save(migrated);
            var updated = JsonNode.Parse(File.ReadAllText(path))!;
            Assert.AreEqual(4, updated["version"]!.GetValue<int>());
            Assert.IsTrue(JsonNode.DeepEquals(saved["world"], updated["world"]));
            Assert.AreEqual(16, store.Load(out _).Hero.Logistics);
        }
        finally { DeleteSlot(directory, path); }
    }

    [TestMethod]
    public void CorruptHeroRecoversFromPreviousSlot()
    {
        var (directory, path) = CreateSlot();
        try
        {
            var store = new CampaignSaveStore(path);
            var game = new RegionalCampaign();
            store.Save(game);
            game.EnterSettlement();
            store.Save(game);
            var data = JsonNode.Parse(File.ReadAllText(path))!;
            data["hero"]!["family"] = 100;
            File.WriteAllText(path, data.ToJsonString());
            Assert.IsFalse(store.Load(out bool backup).IsInsideSettlement);
            Assert.IsTrue(backup);
        }
        finally { DeleteSlot(directory, path); }
    }

    private static void TravelToNextYear(RegionalCampaign campaign)
    {
        campaign.LeaveSettlement();
        int year = campaign.Year;
        while (campaign.Year == year)
            campaign.TravelTo(campaign.Location == SettlementId.WhiteFord ? SettlementId.AlderCourt : SettlementId.WhiteFord);
    }

    private static (string Directory, string Path) CreateSlot()
    {
        string directory = Path.Combine(Path.GetTempPath(), "dream-game-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return (directory, Path.Combine(directory, "campaign-slot.json"));
    }

    private static void DeleteSlot(string directory, string path)
    {
        File.Delete(path);
        File.Delete(path + ".bak");
        Directory.Delete(directory);
    }
}
