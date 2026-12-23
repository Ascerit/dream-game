using Chronicle;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static Chronicle.TradeSide;

namespace Tests;

[TestClass]
public sealed class BatchPriceTests
{
    [TestMethod]
    public void EveryBatchMatchesThePriceTableAndLosesOneMarkPerUnitOnReversal()
    {
        int[] payouts = { 4, 4, 4, 3, 3, 3, 2, 2, 2, 1, 1, 1 };
        int cases = 0;
        for (int low = 0; low < payouts.Length; low++)
        for (int high = low + 1; high <= payouts.Length; high++)
        {
            int quantity = high - low;
            int sale = BatchPrice.Calculate(low, SellToShop, quantity);
            int purchase = BatchPrice.Calculate(high, BuyFromShop, quantity);
            Assert.AreEqual(payouts[low..high].Sum(), sale);
            Assert.AreEqual(quantity, purchase - sale);
            cases += 2;

            for (int split = low + 1; split < high; split++)
            {
                Assert.AreEqual(sale, BatchPrice.Calculate(low, SellToShop, split - low)
                    + BatchPrice.Calculate(split, SellToShop, high - split));
                Assert.AreEqual(purchase, BatchPrice.Calculate(high, BuyFromShop, high - split)
                    + BatchPrice.Calculate(split, BuyFromShop, split - low));
            }
        }
        Assert.AreEqual(156, cases);
    }

    [TestMethod]
    public void InvalidBatchesAreRejectedBeforeStockArithmetic()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => BatchPrice.Calculate(6, (TradeSide)99, 1));
        foreach (var side in new[] { BuyFromShop, SellToShop })
        {
            foreach (int stock in new[] { int.MinValue, -1, 13, int.MaxValue })
                Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => BatchPrice.Calculate(stock, side, 1));
            for (int stock = 0; stock <= 12; stock++)
            {
                int limit = side == BuyFromShop ? stock : 12 - stock;
                foreach (int quantity in new[] { int.MinValue, -1, 0, limit + 1, int.MaxValue })
                    Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => BatchPrice.Calculate(stock, side, quantity));
            }
        }
    }
}
