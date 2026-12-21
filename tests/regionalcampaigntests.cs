using Chronicle;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Tests;

[TestClass]
public sealed class RegionalCampaignTests
{
    [TestMethod]
    public void TheFirstRoadCrossesNewYearAndAdvancesTheSameWorldJournal()
    {
        var campaign = new RegionalCampaign();
        var journal = campaign.Journal;
        int historyCount = journal.Count;
        Assert.AreEqual(SettlementId.WhiteFord, campaign.Location);
        Assert.AreEqual(50, campaign.Year);
        Assert.AreEqual(362, campaign.Day);
        Assert.IsTrue(historyCount > 0);
        Assert.IsTrue(journal.All(entry => entry.Year <= campaign.Year));
        Assert.IsFalse(campaign.CanTravelTo(SettlementId.WhiteFord));
        Assert.IsFalse(campaign.CanTravelTo((SettlementId)10));
        Assert.ThrowsExactly<InvalidOperationException>(() => campaign.TravelTo(SettlementId.WhiteFord));
        Assert.AreEqual(362, campaign.Day);

        campaign.TravelTo(SettlementId.AlderCourt);
        Assert.AreEqual(SettlementId.AlderCourt, campaign.Location);
        Assert.AreEqual(51, campaign.Year);
        Assert.AreEqual(4, campaign.Day);
        Assert.AreSame(journal, campaign.Journal);
        Assert.IsTrue(journal.Count > historyCount);
        Assert.IsTrue(journal.Skip(historyCount).All(entry => entry.Year == 51));

        int arrivalCount = journal.Count;
        campaign.TravelTo(SettlementId.WhiteFord);
        Assert.AreEqual(SettlementId.WhiteFord, campaign.Location);
        Assert.AreEqual(51, campaign.Year);
        Assert.AreEqual(11, campaign.Day);
        Assert.AreEqual(arrivalCount, journal.Count);
    }
}
