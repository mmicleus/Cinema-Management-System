namespace CinemaMS.Helper.Schedule
{
    /// <summary>
    /// Timetable rules shared by the automatic generator and the admin add/edit endpoints.
    /// </summary>
    public static class ScheduleRules
    {
        public static readonly TimeSpan EarliestStart = new(11, 0, 0);
        public static readonly TimeSpan LatestStart = new(22, 30, 0);
        public static readonly TimeSpan MinGap = TimeSpan.FromMinutes(20);

        public const double DefaultEconomyPrice = 4;
        public const double DefaultStandardPrice = 7;
        public const double DefaultPremiumPrice = 10;

        /// <summary>
        /// Checks a session against the rules: start between 11:00 and 22:30, and at least
        /// 20 minutes from every other session in the same venue (which also rules out overlaps).
        /// </summary>
        /// <returns>Null when the session is valid, otherwise a message for the admin.</returns>
        public static string? Validate(DateTime start, DateTime end, IEnumerable<(DateTime Start, DateTime End)> otherSessionsInVenue)
        {
            if (start.TimeOfDay < EarliestStart || start.TimeOfDay > LatestStart)
                return $"Start time must be between {EarliestStart:hh\\:mm} and {LatestStart:hh\\:mm}.";

            if (end <= start)
                return "Invalid movie duration.";

            foreach (var other in otherSessionsInVenue)
            {
                if (Conflicts(start, end, other.Start, other.End))
                {
                    return $"Sessions in the same venue can't overlap and need at least {MinGap.TotalMinutes:0} minutes between them " +
                           $"(conflicts with the session on {other.Start:dd MMM} {other.Start:HH:mm}-{other.End:HH:mm}).";
                }
            }

            return null;
        }

        /// <summary>True when two sessions overlap or are less than <see cref="MinGap"/> apart.</summary>
        public static bool Conflicts(DateTime startA, DateTime endA, DateTime startB, DateTime endB)
            => startA < endB + MinGap && startB < endA + MinGap;
    }
}
