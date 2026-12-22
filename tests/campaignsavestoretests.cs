using Chronicle;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Tests;

[TestClass]
public sealed class CampaignSaveStoreTests
{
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

            File.WriteAllText(path, "{\"version\":3}");
            Assert.ThrowsExactly<CampaignSaveVersionException>(() => store.Load(out _));
            Assert.ThrowsExactly<CampaignSaveVersionException>(() => store.Save(campaign));
            Assert.AreEqual("{\"version\":3}", File.ReadAllText(path));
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
            Assert.AreEqual(16, migrated.Hero.Logistics);
            Assert.IsFalse(migrated.DeliverLetter());
            Assert.AreEqual(3, migrated.DeliveryPayment);
            store.Save(migrated);
            var updated = JsonNode.Parse(File.ReadAllText(path))!;
            Assert.AreEqual(2, updated["version"]!.GetValue<int>());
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
