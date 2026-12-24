using Chronicle;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Tests;

[TestClass]
public sealed class MissingPrimaryTests
{
    [TestMethod]
    public void SavingAfterBackupOnlyRecoveryPreservesBothGenerations()
    {
        var directory = Directory.CreateTempSubdirectory("dream-game-recovery-");
        try
        {
            string path = Path.Combine(directory.FullName, "slot.json");
            var store = new CampaignSaveStore(path);
            var game = new RegionalCampaign(42);
            game.EnterSettlement();
            Assert.IsTrue(game.AcceptDelivery());
            store.Save(game);
            game.LeaveSettlement();
            store.Save(game);
            File.Delete(path);

            Assert.IsTrue(store.HasSave);
            var recovered = store.Load(out bool usedBackup);
            Assert.IsTrue(usedBackup);
            Assert.IsTrue(recovered.IsInsideSettlement);
            Assert.AreEqual(DeliveryStage.CarryingLetter, recovered.Delivery);

            recovered.LeaveSettlement();
            recovered.TravelTo(SettlementId.AlderCourt);
            recovered.EnterSettlement();
            Assert.IsTrue(recovered.DeliverLetter());
            store.Save(recovered);

            var primary = store.Load(out usedBackup);
            Assert.IsFalse(usedBackup);
            Assert.AreEqual(SettlementId.AlderCourt, primary.Location);
            Assert.AreEqual(DeliveryStage.Completed, primary.Delivery);
            Assert.AreEqual(11, primary.Hero.Inventory.Marks);

            File.Delete(path);
            var previous = store.Load(out usedBackup);
            Assert.IsTrue(usedBackup);
            Assert.AreEqual(SettlementId.WhiteFord, previous.Location);
            Assert.IsTrue(previous.IsInsideSettlement);
            Assert.AreEqual(DeliveryStage.CarryingLetter, previous.Delivery);
            Assert.AreEqual(8, previous.Hero.Inventory.Marks);

            File.WriteAllText(path + ".bak", "{}");
            Assert.ThrowsExactly<InvalidDataException>(() => store.Load(out _));
        }
        finally { directory.Delete(recursive: true); }
    }
}
