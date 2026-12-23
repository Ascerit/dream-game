using System;

namespace Chronicle
{
    /// <summary>Allocation of one shift's wage in marks, before production.</summary>
    public readonly struct ShiftPay
    {
        public const int Wage = 4;
        public int EmployerBalance { get; }
        public int FamilyIncome { get; }
        public int Tax { get; }
        public int TaxRemainder { get; }
        public bool Worked => FamilyIncome > 0;

        private ShiftPay(int balance, int income, int tax, int remainder)
        {
            EmployerBalance = balance;
            FamilyIncome = income;
            Tax = tax;
            TaxRemainder = remainder;
        }

        /// <summary>Carry the household's untaxed wage remainder between paid shifts.</summary>
        public static ShiftPay Calculate(int employerFunds, int taxRemainder)
        {
            if (employerFunds < 0) throw new ArgumentOutOfRangeException(nameof(employerFunds));
            if (taxRemainder < 0 || taxRemainder >= 10)
                throw new ArgumentOutOfRangeException(nameof(taxRemainder));
            if (employerFunds < Wage) return new ShiftPay(employerFunds, 0, 0, taxRemainder);

            int taxable = taxRemainder + Wage;
            int tax = taxable / 10;
            return new ShiftPay(employerFunds - Wage, Wage - tax, tax, taxable % 10);
        }
    }
}
