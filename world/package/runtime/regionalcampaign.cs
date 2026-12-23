#nullable enable
using System;
using System.Collections.Generic;

namespace Chronicle
{
    public enum SettlementId { WhiteFord, AlderCourt }
    public enum DeliveryStage { Available, CarryingLetter, Completed }

    /// <summary>A playable journey through two settlements in the first border region.</summary>
    public sealed class RegionalCampaign
    {
        public const int DefaultSeed = 42;
        public const int RoadDays = 7;
        public const int DeliveryRewardMarks = 3;
        internal const int RealmCount = 30;
        private const int StartingYear = 50;
        private const int StartingDay = 362;
        private const int DaysPerYear = 365;

        private readonly Simulation simulation;

        /// <summary>Creates a world and advances its history to the start of the regional campaign.</summary>
        /// <param name="seed">Positive seed used by the world simulation.</param>
        /// <exception cref="ArgumentOutOfRangeException">The seed is not positive.</exception>
        public RegionalCampaign(int seed = DefaultSeed) : this(CreateHistory(seed), new CampaignHero())
        {
        }

        /// <summary>Starts the same seeded world with the chosen adult background.</summary>
        /// <param name="hero">Identity and background. No earned experience is copied.</param>
        /// <param name="seed">Positive world seed.</param>
        /// <param name="allocation">Optional complete manual allocation instead of the background preset.</param>
        /// <exception cref="InvalidOperationException">The manual budget is incomplete.</exception>
        public RegionalCampaign(CampaignHero hero, int seed = DefaultSeed, StartingAttributes? allocation = null)
            : this(CreateHistory(seed), hero.NewLife(allocation))
        {
        }

        private RegionalCampaign(Simulation simulation, CampaignHero hero)
        {
            Hero = hero;
            this.simulation = simulation;
            Journal = simulation.State.Journal.AsReadOnly();
        }

        private static Simulation CreateHistory(int seed)
        {
            var simulation = Simulation.Create(RealmCount, seed);
            while (simulation.State.Year < StartingYear) simulation.Advance();
            return simulation;
        }

        internal World World => simulation.State;
        public CampaignHero Hero { get; }
        // The first campaign day is the character's birthday until birth dates are selectable.
        public int HeroAge => Hero.AgeAtStart + Year - StartingYear - (Day < StartingDay ? 1 : 0);
        public int Year => simulation.State.Year;
        public int Day { get; private set; } = StartingDay;
        public SettlementId Location { get; private set; } = SettlementId.WhiteFord;
        public bool IsInsideSettlement { get; private set; }
        public DeliveryStage Delivery { get; private set; }
        public int DeliveryPayment => Delivery == DeliveryStage.Completed ? DeliveryRewardMarks : 0;
        public bool CanAcceptDelivery => IsInsideSettlement && Location == SettlementId.WhiteFord &&
            Delivery == DeliveryStage.Available && Hero.Inventory.Count(ItemId.Letter) == 0;
        public bool CanDeliverLetter => IsInsideSettlement && Location == SettlementId.AlderCourt &&
            Delivery == DeliveryStage.CarryingLetter && Hero.Inventory.Count(ItemId.Letter) == 1;
        public IReadOnlyList<Entry> Journal { get; }

        /// <summary>Enters the settlement at the campaign's current location.</summary>
        public void EnterSettlement() => IsInsideSettlement = true;

        /// <summary>Returns to the map at the campaign's current location.</summary>
        public void LeaveSettlement() => IsInsideSettlement = false;

        /// <summary>Accepts the letter in White Ford. Returns false if the offer is unavailable.</summary>
        public bool AcceptDelivery()
        {
            if (!CanAcceptDelivery) return false;
            Hero.Inventory.TakeLetter();
            Delivery = DeliveryStage.CarryingLetter;
            return true;
        }

        /// <summary>Hands in the letter at Alder Court. A repeated hand-in leaves the reward unchanged.</summary>
        public bool DeliverLetter()
        {
            if (!CanDeliverLetter) return false;
            Hero.Inventory.HandInLetter();
            Delivery = DeliveryStage.Completed;
            Hero.PracticeDelivery();
            return true;
        }

        internal static RegionalCampaign Restore(World world, int day, SettlementId location, bool inside,
            DeliveryStage delivery, CampaignHero hero)
        {
            if (!hero.IsValid(delivery) || world.Year < StartingYear || (world.Year == StartingYear && day < StartingDay) ||
                day is < 1 or > DaysPerYear ||
                location is not (SettlementId.WhiteFord or SettlementId.AlderCourt) ||
                delivery is not (DeliveryStage.Available or DeliveryStage.CarryingLetter or DeliveryStage.Completed))
                throw new InvalidOperationException("Invalid regional campaign state.");

            var simulation = new Simulation(world);
            // Geography.Settle places the first capital at the centre of the first 3x3 block.
            int capital = world.Realms[0].Capital;
            if (capital != world.Width + 1 || capital + 2 >= world.Provinces.Length ||
                world.Provinces[capital + 1].Home != 0 || world.Provinces[capital + 2].Home != 1)
                throw new InvalidOperationException("Invalid campaign settlement geometry.");

            return new RegionalCampaign(simulation, hero)
            {
                Day = day,
                Location = location,
                IsInsideSettlement = inside,
                Delivery = delivery
            };
        }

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
            return !IsInsideSettlement && (destination is SettlementId.WhiteFord or SettlementId.AlderCourt) &&
                destination != Location && (Day + RoadDays <= DaysPerYear || Year < Simulation.MaxYears);
        }

        /// <summary>Practice requires a full day in town and an unfinished skill.</summary>
        public bool CanTrain(HeroSkill skill) => IsInsideSettlement && (Day < DaysPerYear || Year < Simulation.MaxYears)
            && skill is >= HeroSkill.Athletics and <= HeroSkill.Logistics && Hero.Rank(skill) < CampaignHero.MaxSkill;

        /// <summary>Advances the calendar and grants one session. Invalid attempts cost nothing.</summary>
        public bool Train(HeroSkill skill)
        {
            if (!CanTrain(skill)) return false;
            AdvanceDays(1);
            Hero.Practice(skill);
            return true;
        }

        /// <summary>Returns the current reason an inventory action is unavailable, or None if allowed.</summary>
        public ItemIssue CheckItem(ItemId id, ItemAction action) => Hero.Inventory.Check(this, id, action);

        /// <summary>Practice gained by spending one iron billet and one training day.</summary>
        public int ForgingGain => Hero.PracticeGain(HeroSkill.Smithing, Item.Get(ItemId.Iron).PracticeBonus);

        /// <summary>Acts on one item. Rejected actions leave money, time and possessions untouched.</summary>
        public ItemIssue UseItem(ItemId id, ItemAction action)
        {
            var issue = CheckItem(id, action);
            if (issue != ItemIssue.None) return issue;
            if (action == ItemAction.Forge)
            {
                AdvanceDays(1);
                Hero.Practice(HeroSkill.Smithing, Item.Get(id).PracticeBonus);
            }
            Hero.Inventory.Apply(id, action);
            return ItemIssue.None;
        }

        /// <summary>Completes the journey and advances the world if the road crosses New Year.</summary>
        /// <exception cref="InvalidOperationException">The destination is unreachable from the current state.</exception>
        public void TravelTo(SettlementId destination)
        {
            if (!CanTravelTo(destination)) throw new InvalidOperationException("The destination is unreachable.");

            AdvanceDays(RoadDays);
            Location = destination;
            Hero.Practice(HeroSkill.Athletics);
        }

        private void AdvanceDays(int days)
        {
            var arrivalDay = Day + days;
            if (arrivalDay > DaysPerYear)
            {
                // The existing simulation resolves politics and succession at annual boundaries.
                simulation.Advance();
                arrivalDay -= DaysPerYear;
            }
            Day = arrivalDay;
        }
    }
}
