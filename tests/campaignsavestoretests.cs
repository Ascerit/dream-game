using Chronicle;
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

            File.WriteAllText(path, "{\"version\":2}");
            Assert.ThrowsExactly<CampaignSaveVersionException>(() => store.Load(out _));
            Assert.ThrowsExactly<CampaignSaveVersionException>(() => store.Save(campaign));
            Assert.AreEqual("{\"version\":2}", File.ReadAllText(path));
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
