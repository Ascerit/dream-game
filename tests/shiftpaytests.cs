using Chronicle;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Tests;

[TestClass]
public sealed class ShiftPayTests
{
    [TestMethod]
    public void FivePaidShiftsTransferEighteenMarksToFamilyAndTwoToTreasury()
    {
        int funds = 20, family = 0, treasury = 0, remainder = 0;
        foreach (int expected in new[] { 4, 4, 3, 4, 3 })
        {
            var pay = ShiftPay.Calculate(funds, remainder);
            Assert.IsTrue(pay.Worked);
            Assert.AreEqual(expected, pay.FamilyIncome);
            funds = pay.EmployerBalance;
            family += pay.FamilyIncome;
            treasury += pay.Tax;
            remainder = pay.TaxRemainder;
            Assert.AreEqual(20, funds + family + treasury);
        }
        Assert.AreEqual(0, funds);
        Assert.AreEqual(18, family);
        Assert.AreEqual(2, treasury);
        Assert.AreEqual(0, remainder);
    }

    [TestMethod]
    public void SkippedShiftsPreserveAllFundsAndEveryValidRemainder()
    {
        for (int funds = 0; funds < 4; funds++)
        for (int remainder = 0; remainder < 10; remainder++)
        {
            var skipped = ShiftPay.Calculate(funds, remainder);
            Assert.IsFalse(skipped.Worked);
            Assert.AreEqual(funds, skipped.EmployerBalance);
            Assert.AreEqual(0, skipped.FamilyIncome);
            Assert.AreEqual(0, skipped.Tax);
            Assert.AreEqual(remainder, skipped.TaxRemainder);

            var paid = ShiftPay.Calculate(int.MaxValue, skipped.TaxRemainder);
            Assert.AreEqual(int.MaxValue - 4, paid.EmployerBalance);
            Assert.AreEqual(remainder >= 6 ? 1 : 0, paid.Tax);
            Assert.AreEqual(remainder + 4, paid.Tax * 10 + paid.TaxRemainder);
            Assert.AreEqual(4, paid.FamilyIncome + paid.Tax);
        }
    }

    [TestMethod]
    public void InvalidInputsAreRejectedEvenWhenNoShiftCanBePaid()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ShiftPay.Calculate(-1, 0));
        foreach (int remainder in new[] { -1, 10, int.MaxValue })
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ShiftPay.Calculate(0, remainder));
    }
}
