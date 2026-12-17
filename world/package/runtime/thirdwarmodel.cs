using System;
using System.Collections.Generic;
using System.Linq;

namespace Chronicle
{
    public enum ThirdWarChoice { NoMeeting, Envoy, FerryKeeper, DukeRichard }
    public enum ThirdWarMember { Richard, Albert, Henry, William, Edmund }
    public enum ThirdWarVoteReason
    {
        AncestralClaim, WarExhaustion, FutureDemands, TradeAtRisk, GrainSecured, RepairFunded, RepairShortfall
    }

    /// <summary>The proposed terms. The duke's contribution applies only if the war is approved.</summary>
    public sealed class ThirdWarOffer
    {
        internal ThirdWarOffer(ThirdWarChoice choice, int treasuryMarks, int meetingPaymentMarks = 0,
            int pledgedMarks = 0, int richardContributionMarks = 0)
        {
            Choice = choice;
            MeetingPaymentMarks = meetingPaymentMarks;
            PledgedMarks = pledgedMarks;
            RichardContributionMarks = richardContributionMarks;
            IsAvailable = meetingPaymentMarks + pledgedMarks <= treasuryMarks;
        }

        public ThirdWarChoice Choice { get; }
        public int MeetingPaymentMarks { get; }
        public int PledgedMarks { get; }
        public int RichardContributionMarks { get; }
        public bool IsAvailable { get; }
    }

    /// <summary>A council member's recorded vote and public explanation key.</summary>
    public sealed class ThirdWarVote
    {
        internal ThirdWarVote(ThirdWarMember member, bool inFavor, ThirdWarVoteReason reason)
        {
            Member = member;
            InFavor = inFavor;
            Reason = reason;
        }

        public ThirdWarMember Member { get; }
        public bool InFavor { get; }
        public ThirdWarVoteReason Reason { get; }
    }

    /// <summary>Immutable spring outcome. Treasury includes any funds held in pledge until autumn.</summary>
    public sealed class ThirdWarResult
    {
        private readonly ThirdWarOffer offer;

        internal ThirdWarResult(Guid meetingId, int openingTreasuryMarks, ThirdWarOffer offer, ThirdWarVote[] votes)
        {
            this.offer = offer;
            MeetingId = meetingId;
            OpeningTreasuryMarks = openingTreasuryMarks;
            Votes = Array.AsReadOnly(votes);
            VotesFor = votes.Count(vote => vote.InFavor);
        }

        public Guid MeetingId { get; }
        public ThirdWarChoice Choice => offer.Choice;
        public IReadOnlyList<ThirdWarVote> Votes { get; }
        public int VotesFor { get; }
        public int VotesAgainst => Votes.Count - VotesFor;
        public bool WarDeclared => VotesFor >= ThirdWarCouncil.VotesRequired;
        public int ActiveWarsAfter => ThirdWarCouncil.CurrentWars + (WarDeclared ? 1 : 0);

        public int OpeningTreasuryMarks { get; }
        public int MeetingPaymentMarks => offer.MeetingPaymentMarks;
        public int RichardContributionMarks => WarDeclared ? offer.RichardContributionMarks : 0;
        public int WarPaymentMarks => WarDeclared ? ThirdWarCouncil.WarCostMarks - RichardContributionMarks : 0;
        public int SpentMarks => MeetingPaymentMarks + WarPaymentMarks;
        public int PledgedMarks => offer.PledgedMarks;
        public int TreasuryMarks => OpeningTreasuryMarks - SpentMarks;
        public int AvailableMarks => TreasuryMarks - PledgedMarks;
        public bool CanRepairMill => AvailableMarks >= ThirdWarCouncil.MillRepairMarks;

        public bool BridgeOpenForSeason => Choice == ThirdWarChoice.Envoy;
        public bool GrainSecured => BridgeOpenForSeason || Choice == ThirdWarChoice.FerryKeeper;
        public bool BridgeClaimRenounced => Choice == ThirdWarChoice.Envoy;
        public bool AutumnHearingPromised => Choice == ThirdWarChoice.FerryKeeper;
        public bool RichardTollRightOnVictory => WarDeclared && Choice == ThirdWarChoice.DukeRichard;
    }
}
