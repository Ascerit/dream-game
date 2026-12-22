using Chronicle;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Tests;

[TestClass]
public sealed class RegionalCampaignTests
{
    [TestMethod]
    public void ManualAllocationUsesTheSameBudgetWithoutSharingMutableState()
    {
        var choices = new StartingAttributes(FamilyOrigin.Smiths, Apprenticeship.Caravan);
        Assert.IsFalse(choices.Change(HeroAttribute.Strength, 1));
        Assert.IsFalse(choices.Change(HeroAttribute.Strength, -2));
        for (int i = 0; i < 4; i++) Assert.IsTrue(choices.Change(HeroAttribute.Strength, -1));
        Assert.IsFalse(choices.Change(HeroAttribute.Strength, -1));
        Assert.AreEqual(4, choices.Remaining);
        Assert.ThrowsExactly<InvalidOperationException>(() => new RegionalCampaign(new CampaignHero(), allocation: choices));
        for (int i = 0; i < 3; i++) Assert.IsTrue(choices.Change(HeroAttribute.Perception, 1));
        Assert.IsFalse(choices.Change(HeroAttribute.Perception, 1));
        Assert.IsTrue(choices.Change(HeroAttribute.Intelligence, 1));
        var campaign = new RegionalCampaign(new CampaignHero(), allocation: choices);
        choices.Change(HeroAttribute.Perception, -1);
        Assert.AreEqual(7, campaign.Hero.Strength);
        Assert.AreEqual(14, campaign.Hero.Perception);
        Assert.AreEqual(10, campaign.Hero.Intelligence);
        Assert.AreEqual(15, campaign.Hero.Logistics);
        Assert.AreEqual(0, campaign.Hero.Experience);
    }

    [TestMethod]
    public void TrainingUsesWholeDaysAndFocusBoostsOnlyFuturePractice()
    {
        var game = new RegionalCampaign();
        var hero = game.Hero;
        const HeroSkill trade = HeroSkill.Trading;
        Assert.AreEqual(1, hero.Level);
        Assert.IsFalse(game.Train(trade));
        Assert.IsFalse(hero.InvestFocus(trade));
        Assert.IsFalse(hero.Raise(HeroAttribute.Strength));
        game.EnterSettlement();
        Assert.IsFalse(game.Train((HeroSkill)99));
        Assert.AreEqual(362, game.Day);
        Assert.AreEqual(60, hero.PracticeGain(trade));
        game.Train(trade);
        Assert.AreEqual(60, hero.RankProgress(trade));
        game.Train(trade);
        Assert.AreEqual(2, hero.Level);
        Assert.AreEqual(20, hero.LevelProgress);
        Assert.AreEqual(300, hero.LevelCost);
        Assert.AreEqual(1, hero.FreeFocus);
        Assert.IsTrue(hero.InvestFocus(trade));
        Assert.IsFalse(hero.InvestFocus(trade));
        Assert.AreEqual(120, hero.Experience);
        Assert.AreEqual(20, hero.RankProgress(trade));
        Assert.AreEqual(72, hero.PracticeGain(trade));
        Assert.AreEqual(55, hero.PracticeGain(HeroSkill.Athletics));
        game.Train(trade);
        Assert.AreEqual(365, game.Day);
        game.Train(trade);
        Assert.AreEqual(51, game.Year);
        Assert.AreEqual(1, game.Day);
        Assert.AreEqual(264, hero.Experience);
        Assert.AreEqual(2, hero.Trading);
        Assert.AreEqual(64, hero.RankProgress(trade));
        Assert.AreEqual(0, hero.FreeAttributes);
        while (hero.Level < 4) Assert.IsTrue(game.Train(trade));
        Assert.AreEqual(1, hero.FreeAttributes);
        int before = hero.PracticeGain(trade);
        Assert.IsTrue(hero.Raise(HeroAttribute.Charisma));
        Assert.AreEqual(before + 6, hero.PracticeGain(trade));
        Assert.IsFalse(hero.Raise(HeroAttribute.Charisma));
    }

    [TestMethod]
    public void ACompletedRoadAndLetterGrantExperienceOnceAndCarryTheRemainder()
    {
        var game = new RegionalCampaign();
        game.EnterSettlement();
        game.AcceptDelivery();
        game.LeaveSettlement();
        Assert.AreEqual(0, game.Hero.Experience);
        game.TravelTo(SettlementId.AlderCourt);
        Assert.AreEqual(55, game.Hero.Experience);
        game.EnterSettlement();
        Assert.IsTrue(game.DeliverLetter());
        Assert.IsFalse(game.DeliverLetter());
        Assert.AreEqual(255, game.Hero.Experience);
        Assert.AreEqual(155, game.Hero.LevelProgress);
        Assert.AreEqual(1, game.Hero.FreeFocus);
        Assert.AreEqual(16, game.Hero.Logistics);
        Assert.AreEqual(3, game.DeliveryPayment);
    }

    [TestMethod]
    public void PracticeCanReachMasteryWithoutFocusAndAFullSkillNeverConsumesPoints()
    {
        var game = new RegionalCampaign();
        game.EnterSettlement();
        while (game.Train(HeroSkill.Logistics)) { }
        Assert.AreEqual(100, game.Hero.Logistics);
        Assert.AreEqual(8500, game.Hero.Experience);
        Assert.AreEqual(0, game.Hero.Focus(HeroSkill.Logistics));
        Assert.IsFalse(game.Hero.InvestFocus(HeroSkill.Logistics));
        Assert.IsTrue(game.AcceptDelivery());
        game.LeaveSettlement();
        game.TravelTo(SettlementId.AlderCourt);
        game.EnterSettlement();
        int xp = game.Hero.Experience;
        game.DeliverLetter();
        Assert.AreEqual(xp + CampaignHero.DeliveryExperience, game.Hero.Experience);
        Assert.AreEqual(100, game.Hero.Logistics);
        Assert.AreEqual(0, game.Hero.RankProgress(HeroSkill.Logistics));
    }

    [TestMethod]
    public void FocusAndSkillCapsStopSpendingDaysAndPoints()
    {
        var game = new RegionalCampaign();
        game.EnterSettlement();
        const HeroSkill skill = HeroSkill.Athletics;
        while (game.Hero.Level < 7) Assert.IsTrue(game.Train(skill));
        int baseGain = game.Hero.PracticeGain(skill);
        for (int i = 0; i < 5; i++) Assert.IsTrue(game.Hero.InvestFocus(skill));
        Assert.AreEqual(2 * baseGain, game.Hero.PracticeGain(skill));
        Assert.IsFalse(game.Hero.InvestFocus(skill));
        Assert.AreEqual(1, game.Hero.FreeFocus);
        while (game.Train(skill)) { }
        Assert.AreEqual(100, game.Hero.Athletics);
        Assert.AreEqual(0, game.Hero.PracticeGain(skill));
        Assert.AreEqual(10000, game.Hero.Experience);
        Assert.AreEqual(11, game.Hero.Level);
        Assert.AreEqual(2, game.Hero.FreeAttributes);
        int day = game.Day;
        Assert.IsFalse(game.Train(skill));
        Assert.AreEqual(day, game.Day);
    }

    [TestMethod]
    public void EveryBackgroundHasTheSameBudgetAndTrainingIsIndependentOfFamily()
    {
        foreach (var family in Enum.GetValues<FamilyOrigin>())
        foreach (var training in Enum.GetValues<Apprenticeship>())
        {
            var hero = new CampaignHero(family: family, training: training);
            Assert.AreEqual(77, hero.Strength + hero.Agility + hero.Endurance + hero.Intelligence +
                hero.Perception + hero.Charisma + hero.Willpower + hero.Constitution);
            Assert.AreEqual(25, hero.Athletics + hero.Smithing + hero.Trading + hero.Logistics);
        }
        Assert.AreEqual(25, new CampaignHero(training: Apprenticeship.Forge).Smithing);
        Assert.AreEqual(15, new CampaignHero(family: FamilyOrigin.Farmers).Logistics);
        Assert.ThrowsExactly<ArgumentException>(() => new CampaignHero(" "));
        Assert.ThrowsExactly<ArgumentException>(() => new CampaignHero("<b>Имя</b>"));
        Assert.ThrowsExactly<ArgumentException>(() => new CampaignHero(age: 17));
        Assert.ThrowsExactly<ArgumentException>(() => new CampaignHero(family: (FamilyOrigin)9));
    }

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
