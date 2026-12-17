using System;
using System.Collections.Generic;

namespace Chronicle
{
    /// <summary>One spring council at White Ford. The game loop owns the session.</summary>
    public sealed class ThirdWarCouncil
    {
        public const int DefaultTreasuryMarks = 6;
        public const int MillRepairMarks = 4;
        public const int WarCostMarks = 5;
        public const int CurrentWars = 2;
        public const int VotesRequired = 3;

        private const int EnvoyPaymentMarks = 2;
        private const int FerryPledgeMarks = 3;
        private const int RichardOfferMarks = 3;
        private ThirdWarResult? result;

        /// <summary>Starts a meeting with the supplied scenario state and a unique nonempty ID.</summary>
        /// <exception cref="ArgumentException">The meeting ID is empty.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The treasury is negative.</exception>
        public ThirdWarCouncil(Guid meetingId, int treasuryMarks = DefaultTreasuryMarks, bool ferryKeeperTrustsCrown = true)
        {
            if (meetingId == Guid.Empty)
                throw new ArgumentException("The council meeting needs an ID.", nameof(meetingId));
            if (treasuryMarks < 0)
                throw new ArgumentOutOfRangeException(nameof(treasuryMarks));

            MeetingId = meetingId;
            OpeningTreasuryMarks = treasuryMarks;
            Offers = Array.AsReadOnly(new[]
            {
                new ThirdWarOffer(ThirdWarChoice.Envoy, treasuryMarks, meetingPaymentMarks: EnvoyPaymentMarks),
                new ThirdWarOffer(ThirdWarChoice.FerryKeeper, treasuryMarks,
                    pledgedMarks: ferryKeeperTrustsCrown ? 0 : FerryPledgeMarks),
                new ThirdWarOffer(ThirdWarChoice.DukeRichard, treasuryMarks, richardContributionMarks: RichardOfferMarks),
                new ThirdWarOffer(ThirdWarChoice.NoMeeting, treasuryMarks)
            });
        }

        public Guid MeetingId { get; }
        public int OpeningTreasuryMarks { get; }
        public int TreasuryMarks => result?.TreasuryMarks ?? OpeningTreasuryMarks;

        /// <summary>Terms and affordability before the vote. The view can use this list to present the choices.</summary>
        public IReadOnlyList<ThirdWarOffer> Offers { get; }

        /// <summary>Returns the recorded result, or null until the meeting is resolved.</summary>
        /// <exception cref="ArgumentException">The ID identifies a different meeting.</exception>
        public ThirdWarResult? GetResult(Guid meetingId)
        {
            CheckMeetingId(meetingId);
            return result;
        }

        /// <summary>Applies one meeting choice and records the vote and its consequences.</summary>
        /// <remarks>A retry of the same choice returns the original result. Voting uses the White Ford charter.</remarks>
        /// <exception cref="ArgumentException">The ID identifies a different meeting.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The choice is unknown.</exception>
        /// <exception cref="InvalidOperationException">The offer is unaffordable or a different choice is already recorded.</exception>
        public ThirdWarResult Resolve(Guid meetingId, ThirdWarChoice choice)
        {
            CheckMeetingId(meetingId);
            ThirdWarOffer offer = FindOffer(choice);
            if (result != null)
            {
                if (result.Choice == choice) return result;
                throw new InvalidOperationException("The meeting was already resolved with a different choice.");
            }
            if (!offer.IsAvailable)
                throw new InvalidOperationException("The treasury cannot cover the offer before the vote.");

            bool grainSecured = choice is ThirdWarChoice.Envoy or ThirdWarChoice.FerryKeeper;
            int crownWarCost = WarCostMarks - offer.RichardContributionMarks;
            int availableAfterWar = OpeningTreasuryMarks - offer.MeetingPaymentMarks - offer.PledgedMarks - crownWarCost;
            bool edmundSupportsWar = !grainSecured && availableAfterWar >= MillRepairMarks;
            var edmundReason = grainSecured ? ThirdWarVoteReason.GrainSecured :
                edmundSupportsWar ? ThirdWarVoteReason.RepairFunded : ThirdWarVoteReason.RepairShortfall;
            var votes = new[]
            {
                new ThirdWarVote(ThirdWarMember.Richard, true, ThirdWarVoteReason.AncestralClaim),
                new ThirdWarVote(ThirdWarMember.Albert, false, ThirdWarVoteReason.WarExhaustion),
                new ThirdWarVote(ThirdWarMember.Henry, true, ThirdWarVoteReason.FutureDemands),
                new ThirdWarVote(ThirdWarMember.William, false, ThirdWarVoteReason.TradeAtRisk),
                new ThirdWarVote(ThirdWarMember.Edmund, edmundSupportsWar, edmundReason)
            };

            result = new ThirdWarResult(MeetingId, OpeningTreasuryMarks, offer, votes);
            return result;
        }

        private ThirdWarOffer FindOffer(ThirdWarChoice choice)
        {
            foreach (var offer in Offers)
                if (offer.Choice == choice) return offer;
            throw new ArgumentOutOfRangeException(nameof(choice));
        }

        private void CheckMeetingId(Guid meetingId)
        {
            if (meetingId != MeetingId)
                throw new ArgumentException("The ID does not match this council meeting.", nameof(meetingId));
        }
    }
}
