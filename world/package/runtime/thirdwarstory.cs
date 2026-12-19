using System;
using System.Collections.Generic;

namespace Chronicle
{
    public enum ThirdWarAutumnChoice { HoldHearing = 1, PostponeHearing = 2 }

    /// <summary>Public consequences of the autumn decision. The upcoming reform is still pending.</summary>
    public sealed class ThirdWarAutumnResult
    {
        internal ThirdWarAutumnResult(ThirdWarResult spring, ThirdWarAutumnChoice choice,
            bool previousTrust)
        {
            SpringMeetingId = spring.MeetingId;
            Choice = choice;
            FerryKeeperTrustsCrown = previousTrust && PromiseKept;
            ReleasedPledgeMarks = spring.PledgedMarks;
            AvailableMarks = spring.TreasuryMarks;
        }

        public Guid SpringMeetingId { get; }
        public ThirdWarAutumnChoice Choice { get; }
        public bool PromiseKept => Choice == ThirdWarAutumnChoice.HoldHearing;
        public bool FerryRightConfirmed => PromiseKept;
        public bool RichardSupportsReform => Choice == ThirdWarAutumnChoice.PostponeHearing;
        public bool FerryKeeperTrustsCrown { get; }
        public int ReleasedPledgeMarks { get; }
        public int AvailableMarks { get; }
    }

    /// <summary>In-memory sequence of White Ford meetings owned by the game loop.</summary>
    public sealed class ThirdWarStory
    {
        private readonly HashSet<Guid> meetingIds = new HashSet<Guid>();

        /// <summary>Starts the first spring with the supplied budget and the ferry keeper's current trust.</summary>
        /// <exception cref="ArgumentException">The meeting ID is empty.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The treasury is negative.</exception>
        public ThirdWarStory(Guid meetingId, int treasuryMarks = ThirdWarCouncil.DefaultTreasuryMarks,
            bool ferryKeeperTrustsCrown = true)
        {
            Spring = new ThirdWarCouncil(meetingId, treasuryMarks, ferryKeeperTrustsCrown);
            meetingIds.Add(meetingId);
            FerryKeeperTrustsCrown = ferryKeeperTrustsCrown;
        }

        public ThirdWarCouncil Spring { get; private set; }
        public ThirdWarAutumnResult? AutumnResult { get; private set; }
        public bool FerryKeeperTrustsCrown { get; private set; }
        public bool CanResolveAutumn => AutumnResult == null && SpringResult?.AutumnHearingPromised == true;
        public bool CanStartNextSpring =>
            SpringResult is ThirdWarResult spring && (!spring.AutumnHearingPromised || AutumnResult != null);

        /// <summary>Records the autumn choice once for the current spring meeting.</summary>
        /// <remarks>A retry of the same choice returns the same result. At the end of autumn the pledge is released.</remarks>
        /// <exception cref="ArgumentException">The ID identifies a different spring.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The choice is unknown.</exception>
        /// <exception cref="InvalidOperationException">There is no promised hearing or a different choice is already recorded.</exception>
        public ThirdWarAutumnResult ResolveAutumn(Guid springMeetingId, ThirdWarAutumnChoice choice)
        {
            if (springMeetingId != Spring.MeetingId)
                throw new ArgumentException("The ID does not match the current spring.", nameof(springMeetingId));
            if (choice is not (ThirdWarAutumnChoice.HoldHearing or ThirdWarAutumnChoice.PostponeHearing))
                throw new ArgumentOutOfRangeException(nameof(choice));
            if (AutumnResult is ThirdWarAutumnResult recorded)
            {
                if (recorded.Choice == choice) return recorded;
                throw new InvalidOperationException("Autumn has already been resolved with a different choice.");
            }
            if (SpringResult is not ThirdWarResult spring || !spring.AutumnHearingPromised)
                throw new InvalidOperationException("There is no promised hearing for this spring.");

            var result = new ThirdWarAutumnResult(spring, choice, FerryKeeperTrustsCrown);
            AutumnResult = result;
            FerryKeeperTrustsCrown = result.FerryKeeperTrustsCrown;
            return result;
        }

        /// <summary>Opens another spring with an explicit seasonal budget and the trust earned so far.</summary>
        /// <exception cref="ArgumentException">The new ID is empty or has already been used.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The opening treasury is negative.</exception>
        /// <exception cref="InvalidOperationException">The current spring or its promised hearing is unfinished.</exception>
        public ThirdWarCouncil StartNextSpring(Guid meetingId, int openingTreasuryMarks)
        {
            if (!CanStartNextSpring)
                throw new InvalidOperationException("Resolve the current spring and its promised hearing first.");
            if (meetingIds.Contains(meetingId))
                throw new ArgumentException("That meeting ID has already been used.", nameof(meetingId));

            var next = new ThirdWarCouncil(meetingId, openingTreasuryMarks, FerryKeeperTrustsCrown);
            meetingIds.Add(meetingId);
            Spring = next;
            AutumnResult = null;
            return next;
        }

        private ThirdWarResult? SpringResult => Spring.GetResult(Spring.MeetingId);
    }
}
