using Chronicle;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static Chronicle.SettlementId;

namespace Tests;

[TestClass]
public sealed class WeeklyProductionTests
{
    private static readonly ProductionShift Paid = new(true, false);
    private static readonly ProductionShift Hungry = new(true, true);

    [TestMethod]
    [DataRow(WhiteFord, 10, 5, 12, 4, 2)]
    [DataRow(AlderCourt, 6, 10, 8, 12, 1)]
    public void InitialStocksAndFirstProductionBeforeMeals(SettlementId site,
        int grain, int iron, int finalGrain, int finalIron, int tools)
    {
        var town = new SettlementEconomy(site);
        Assert.AreEqual((grain, iron), (town.Grain, town.Iron));
        Assert.AreEqual((24, 24, 8), (town.FarmMarks, town.ForgeMarks, town.Treasury));
        var families = new[] { town.Farmer, town.Smelter, town.Smith };
        Assert.AreEqual(3, families.Distinct().Count());
        foreach (var family in families)
            Assert.AreEqual((8, 0, false), (family.Marks, family.TaxRemainder, family.MissedMeal));

        var output = town.Produce(true, true, true);
        Assert.AreEqual((finalGrain, finalIron), (town.Grain, town.Iron));
        Assert.AreEqual(tools, output.ToolsSold);
        Assert.AreEqual(tools, iron + output.IronMade - town.Iron);
        Assert.AreEqual(tools * 5, output.ToolIncome);
        Assert.AreEqual(24 + output.ToolIncome, town.ForgeMarks);
        Assert.AreEqual((24, 8), (town.FarmMarks, town.Treasury));
    }

    [TestMethod]
    public void OnlyOldIronCanBeSoldAndFreedSlotsCanBeRefilled()
    {
        foreach (var site in new[] { WhiteFord, AlderCourt })
        for (int stock = 0; stock <= 12; stock++)
        {
            var result = new WeeklyProduction(site, stock, stock, Paid, Paid, Paid);
            int tools = Math.Min(stock, site == WhiteFord ? 2 : 1);
            Assert.AreEqual(tools, result.ToolsSold);
            Assert.AreEqual(5 * tools, result.ToolIncome);
            Assert.AreEqual(Math.Min(12, stock - tools + (site == WhiteFord ? 1 : 3)),
                stock - result.ToolsSold + result.IronMade);
            Assert.AreEqual(Math.Min(12, stock + (site == WhiteFord ? 5 : 2)), stock + result.GrainMade);
        }
    }

    [TestMethod]
    public void HungerReducesOnlyPaidWorkAndKeepsOneUnitOfCapacity()
    {
        var ford = new WeeklyProduction(WhiteFord, 0, 5, Hungry, Hungry, Hungry);
        Assert.AreEqual((4, 1, 1), (ford.GrainMade, ford.IronMade, ford.ToolsSold));
        var court = new WeeklyProduction(AlderCourt, 0, 5, Hungry, Hungry, Hungry);
        Assert.AreEqual((1, 2, 1), (court.GrainMade, court.IronMade, court.ToolsSold));
        var unpaid = new ProductionShift(false, true);
        var idle = new WeeklyProduction(WhiteFord, 0, 5, unpaid, unpaid, unpaid);
        Assert.AreEqual((0, 0, 0, 0), (idle.GrainMade, idle.IronMade, idle.ToolsSold, idle.ToolIncome));
        var full = new WeeklyProduction(AlderCourt, 12, 12, Paid, Paid, unpaid);
        Assert.AreEqual((0, 0, 0), (full.GrainMade, full.IronMade, full.ToolsSold));
    }

    [TestMethod]
    public void UnpaidSmelterDoesNotPreventSmithFromUsingExistingIron()
    {
        var town = new SettlementEconomy(new RegionalCampaign(42).Location);
        for (int i = 0; i < 4; i++) town.Produce(false, false, true);
        Assert.AreEqual((10, 0, 49), (town.Grain, town.Iron, town.ForgeMarks));
    }
}
