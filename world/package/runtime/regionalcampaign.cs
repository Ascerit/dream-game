using System;
using System.Collections.Generic;

namespace Chronicle
{
    public enum SettlementId { WhiteFord, AlderCourt }

    /// <summary>A playable journey through two settlements in the first border region.</summary>
    public sealed class RegionalCampaign
    {
        public const int DefaultSeed = 42;
        public const int RoadDays = 7;
        private const int StartingYear = 50;
        private const int StartingDay = 362;
        private const int DaysPerYear = 365;

        private readonly Simulation simulation;

        /// <summary>Creates a world and advances its history to the start of the regional campaign.</summary>
        /// <param name="seed">Positive seed used by the world simulation.</param>
        /// <exception cref="ArgumentOutOfRangeException">The seed is not positive.</exception>
        public RegionalCampaign(int seed = DefaultSeed)
        {
            simulation = Simulation.Create(seed: seed);
            while (simulation.State.Year < StartingYear) simulation.Advance();
            Journal = simulation.State.Journal.AsReadOnly();
        }

        public int Year => simulation.State.Year;
        public int Day { get; private set; } = StartingDay;
        public SettlementId Location { get; private set; } = SettlementId.WhiteFord;
        public IReadOnlyList<Entry> Journal { get; }

        /// <summary>Returns the current ruling house of the province containing the settlement.</summary>
        /// <exception cref="ArgumentOutOfRangeException">The settlement is outside the region.</exception>
        public int OwnerOf(SettlementId settlement)
        {
            var world = simulation.State;
            // These sites occupy adjacent provinces on either side of the first founding house's border.
            int province = settlement switch
            {
                SettlementId.WhiteFord => world.Realms[0].Capital + 1,
                SettlementId.AlderCourt => world.Realms[0].Capital + 2,
                _ => throw new ArgumentOutOfRangeException(nameof(settlement))
            };
            return world.Provinces[province].Owner;
        }

        /// <summary>Checks the connection and whether the simulation calendar can accommodate the journey.</summary>
        public bool CanTravelTo(SettlementId destination)
        {
            return (destination is SettlementId.WhiteFord or SettlementId.AlderCourt) &&
                destination != Location && (Day + RoadDays <= DaysPerYear || Year < Simulation.MaxYears);
        }

        /// <summary>Completes the journey and advances the world if the road crosses New Year.</summary>
        /// <exception cref="InvalidOperationException">The destination is unreachable from the current state.</exception>
        public void TravelTo(SettlementId destination)
        {
            if (!CanTravelTo(destination)) throw new InvalidOperationException("The destination is unreachable.");

            var arrivalDay = Day + RoadDays;
            if (arrivalDay > DaysPerYear)
            {
                // The existing simulation resolves politics and succession at annual boundaries.
                simulation.Advance();
                arrivalDay -= DaysPerYear;
            }
            Day = arrivalDay;
            Location = destination;
        }
    }
}
