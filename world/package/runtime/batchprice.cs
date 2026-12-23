using System;

namespace Chronicle
{
    public enum TradeSide { BuyFromShop, SellToShop }

    /// <summary>Quotes a batch in marks without moving goods or money.</summary>
    public static class BatchPrice
    {
        public const int Capacity = 12;

        /// <summary>Stock is the shop's quantity before the transaction.</summary>
        /// <exception cref="ArgumentOutOfRangeException">Unknown side, invalid stock or infeasible batch.</exception>
        public static int Calculate(int stock, TradeSide side, int quantity)
        {
            if (stock < 0 || stock > Capacity)
                throw new ArgumentOutOfRangeException(nameof(stock));
            int available = side switch
            {
                TradeSide.BuyFromShop => stock,
                TradeSide.SellToShop => Capacity - stock,
                _ => throw new ArgumentOutOfRangeException(nameof(side))
            };
            if (quantity <= 0 || quantity > available)
                throw new ArgumentOutOfRangeException(nameof(quantity));

            bool buying = side == TradeSide.BuyFromShop;
            int total = 0;
            for (int i = 0; i < quantity; i++)
            {
                // Slots are numbered from one. A purchase empties the highest occupied slot.
                int slot = buying ? stock - i : stock + i + 1;
                int value = 5 - (slot + 2) / 3;
                total += buying ? value + 1 : value;
            }
            return total;
        }
    }
}
