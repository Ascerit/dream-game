using System;

namespace Chronicle
{
    public enum ContractStage { Available, InTransit, Paid, Declined }
    public enum SealedCargo { None, Grain, Iron }

    /// <summary>One guaranteed shipment per campaign, separate from inventory and shop stock.</summary>
    public sealed class FirstContract
    {
        private const int LoadGrams = 2000;
        private const int Bonus = 2;
        public ContractStage Stage { get; private set; }
        public SettlementId? Origin { get; private set; }
        public SettlementId? Destination => Origin switch
        {
            SettlementId.WhiteFord => SettlementId.AlderCourt,
            SettlementId.AlderCourt => SettlementId.WhiteFord,
            _ => null
        };
        public int Deposit { get; private set; }
        public int Reserve => Stage == ContractStage.InTransit ? Deposit + Bonus : 0;
        public int WeightGrams => Stage == ContractStage.InTransit ? LoadGrams : 0;
        public SealedCargo Cargo => Stage != ContractStage.InTransit ? SealedCargo.None :
            Origin == SettlementId.WhiteFord ? SealedCargo.Grain : SealedCargo.Iron;
        public bool CanBuyMarketGoods => Stage is ContractStage.Paid or ContractStage.Declined;

        /// <summary>Deferring leaves the offer open. Only an explicit refusal releases the market.</summary>
        public bool Decline()
        {
            if (Stage != ContractStage.Available) return false;
            Stage = ContractStage.Declined;
            return true;
        }

        /// <summary>Pass null outside a settlement and the number of travel days left until campaign end.</summary>
        public bool TryAccept(SettlementId? inside, int freeGrams, int daysLeft, ref int marks)
        {
            if (Stage != ContractStage.Available ||
                inside is not (SettlementId.WhiteFord or SettlementId.AlderCourt) ||
                freeGrams < LoadGrams || daysLeft < RegionalCampaign.RoadDays || marks < 0)
                return false;

            Deposit = Math.Min(2, marks);
            marks -= Deposit;
            Origin = inside;
            Stage = ContractStage.InTransit;
            return true;
        }

        /// <summary>Settle the entire reserve on first entry, leaving the shipment intact on overflow.</summary>
        public bool TryDeliver(SettlementId entered, ref int marks)
        {
            if (Stage != ContractStage.InTransit || entered != Destination ||
                marks < 0 || marks > int.MaxValue - Reserve)
                return false;

            marks += Reserve;
            Stage = ContractStage.Paid;
            return true;
        }
    }
}
