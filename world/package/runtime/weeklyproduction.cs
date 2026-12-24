using System;

namespace Chronicle
{
    public sealed class WorkerFamily
    {
        public int Marks { get; internal set; } = 8;
        public int TaxRemainder { get; internal set; }
        public bool MissedMeal { get; internal set; }
    }

    /// <summary>Local balances and stocks. Payroll and meals are separate weekly phases.</summary>
    public sealed class SettlementEconomy
    {
        public SettlementId Site { get; }
        public int Grain { get; internal set; }
        public int Iron { get; internal set; }
        public int FarmMarks { get; internal set; } = 24;
        public int ForgeMarks { get; internal set; } = 24;
        public int Treasury { get; internal set; } = 8;
        public WorkerFamily Farmer { get; } = new();
        public WorkerFamily Smelter { get; } = new();
        public WorkerFamily Smith { get; } = new();

        public SettlementEconomy(SettlementId site)
        {
            if (site is not (SettlementId.WhiteFord or SettlementId.AlderCourt))
                throw new ArgumentOutOfRangeException(nameof(site));
            Site = site;
            Grain = site == SettlementId.WhiteFord ? 10 : 6;
            Iron = site == SettlementId.WhiteFord ? 5 : 10;
        }

        public WeeklyProduction Produce(bool farmerPaid, bool smelterPaid, bool smithPaid)
        {
            var output = new WeeklyProduction(Site, Grain, Iron,
                new ProductionShift(farmerPaid, Farmer.MissedMeal),
                new ProductionShift(smelterPaid, Smelter.MissedMeal),
                new ProductionShift(smithPaid, Smith.MissedMeal));
            ForgeMarks = checked(ForgeMarks + output.ToolIncome);
            Iron += output.IronMade - output.ToolsSold;
            Grain += output.GrainMade;
            return output;
        }
    }

    public readonly struct ProductionShift
    {
        private readonly bool paid;
        private readonly bool missedMeal;

        public ProductionShift(bool paid, bool missedMeal)
        {
            this.paid = paid;
            this.missedMeal = missedMeal;
        }

        internal int Output(int normal) => !paid ? 0 : missedMeal ? Math.Max(1, normal - 1) : normal;
    }

    /// <summary>Actual flows during production, excluding the later household purchases.</summary>
    public readonly struct WeeklyProduction
    {
        public const int Capacity = 12;
        public int ToolsSold { get; }
        public int ToolIncome => ToolsSold * 5;
        public int IronMade { get; }
        public int GrainMade { get; }

        public WeeklyProduction(SettlementId site, int grain, int iron,
            ProductionShift farmer, ProductionShift smelter, ProductionShift smith)
        {
            if (site is not (SettlementId.WhiteFord or SettlementId.AlderCourt))
                throw new ArgumentOutOfRangeException(nameof(site));
            if (grain < 0 || grain > Capacity) throw new ArgumentOutOfRangeException(nameof(grain));
            if (iron < 0 || iron > Capacity) throw new ArgumentOutOfRangeException(nameof(iron));

            bool ford = site == SettlementId.WhiteFord;
            ToolsSold = Math.Min(iron, smith.Output(ford ? 2 : 1));
            int remaining = iron - ToolsSold;
            IronMade = Math.Min(Capacity - remaining, smelter.Output(ford ? 1 : 3));
            GrainMade = Math.Min(Capacity - grain, farmer.Output(ford ? 5 : 2));
        }
    }
}
