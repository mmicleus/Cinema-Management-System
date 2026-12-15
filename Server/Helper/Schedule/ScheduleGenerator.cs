using CinemaMS.Data;
using CinemaMS.Models;
using Microsoft.EntityFrameworkCore;

namespace CinemaMS.Helper.Schedule
{
    public record ScheduleResult(int Created, int Removed, int KeptBooked);

    /// <summary>
    /// Builds the timetable: for each venue and day, sessions from 11:00 (last start 22:30),
    /// each followed by at least 20 minutes, with movies rotating between venues and days.
    /// </summary>
    public class ScheduleGenerator
    {
        public const int DefaultDays = 14;

        private const int SlotMinutes = 15;
        private const int FallbackDurationMinutes = 120;

        private readonly AppDbContext _context;

        public ScheduleGenerator(AppDbContext context)
        {
            _context = context;
        }

        /// <summary>The first day the generator schedules: tomorrow.</summary>
        public static DateTime FirstDay => DateTime.Today.AddDays(1);

        /// <summary>
        /// Overrides the timetable for <paramref name="days"/> days from <paramref name="from"/>:
        /// removes sessions without bookings and refills each day around the booked ones.
        /// </summary>
        public async Task<ScheduleResult> RegenerateAsync(DateTime from, int days, IReadOnlyCollection<int>? venueIds = null, CancellationToken ct = default)
        {
            var (movies, venues) = await LoadMoviesAndVenuesAsync(venueIds, ct);
            if (movies.Count == 0 || venues.Count == 0 || days <= 0)
                return new ScheduleResult(0, 0, 0);

            DateTime start = from.Date;
            DateTime end = start.AddDays(days);
            var targetVenueIds = venues.Select(v => v.Id).ToList();

            var sessions = await _context.Sessions
                .Where(s => targetVenueIds.Contains(s.VenueId) && s.StartTime >= start && s.StartTime < end)
                .Select(s => new { s.Id, s.VenueId, s.StartTime, s.EndTime, HasBookings = s.Bookings.Any() })
                .ToListAsync(ct);

            var toRemoveIds = sessions.Where(s => !s.HasBookings).Select(s => s.Id).ToList();
            if (toRemoveIds.Count > 0)
            {
                var toRemove = await _context.Sessions
                    .Include(s => s.Pricing)
                    .Where(s => toRemoveIds.Contains(s.Id))
                    .ToListAsync(ct);
                _context.Sessions.RemoveRange(toRemove);
            }

            var booked = sessions.Where(s => s.HasBookings).ToList();
            var newSessions = new List<Session>();

            for (int day = 0; day < days; day++)
            {
                DateTime date = start.AddDays(day);
                foreach (var venue in venues)
                {
                    var kept = booked
                        .Where(s => s.VenueId == venue.Id && s.StartTime.Date == date)
                        .Select(s => (s.StartTime, s.EndTime))
                        .ToList();
                    newSessions.AddRange(FillVenueDay(venue.Id, venue.Index, date, movies, kept));
                }
            }

            _context.Sessions.AddRange(newSessions);
            await _context.SaveChangesAsync(ct);

            return new ScheduleResult(newSessions.Count, toRemoveIds.Count, booked.Count);
        }

        /// <summary>
        /// Fills only the venue-days in the window that have no sessions at all. Never deletes anything.
        /// </summary>
        public async Task<int> FillMissingAsync(DateTime from, int days, CancellationToken ct = default)
        {
            var (movies, venues) = await LoadMoviesAndVenuesAsync(null, ct);
            if (movies.Count == 0 || venues.Count == 0 || days <= 0)
                return 0;

            DateTime start = from.Date;
            DateTime end = start.AddDays(days);

            var existing = await _context.Sessions
                .Where(s => s.StartTime >= start && s.StartTime < end)
                .Select(s => new { s.VenueId, s.StartTime })
                .ToListAsync(ct);
            var scheduled = existing.Select(s => (s.VenueId, s.StartTime.Date)).ToHashSet();

            var newSessions = new List<Session>();
            for (int day = 0; day < days; day++)
            {
                DateTime date = start.AddDays(day);
                foreach (var venue in venues)
                {
                    if (scheduled.Contains((venue.Id, date)))
                        continue;
                    newSessions.AddRange(FillVenueDay(venue.Id, venue.Index, date, movies, new List<(DateTime, DateTime)>()));
                }
            }

            if (newSessions.Count == 0)
                return 0;

            _context.Sessions.AddRange(newSessions);
            await _context.SaveChangesAsync(ct);
            return newSessions.Count;
        }

        private async Task<(List<(int Id, int Duration)> Movies, List<(int Id, int Index)> Venues)> LoadMoviesAndVenuesAsync(
            IReadOnlyCollection<int>? venueIds, CancellationToken ct)
        {
            var movies = (await _context.Movies
                    .OrderBy(m => m.Id)
                    .Select(m => new { m.Id, m.Duration })
                    .ToListAsync(ct))
                .Select(m => (m.Id, m.Duration))
                .ToList();

            // The index (position among all venues) varies the movie rotation between venues.
            var allVenueIds = await _context.Venues.OrderBy(v => v.Id).Select(v => v.Id).ToListAsync(ct);
            var venues = allVenueIds
                .Select((id, index) => (Id: id, Index: index))
                .Where(v => venueIds == null || venueIds.Contains(v.Id))
                .ToList();

            return (movies, venues);
        }

        private static List<Session> FillVenueDay(
            int venueId, int venueIndex, DateTime date,
            List<(int Id, int Duration)> movies,
            List<(DateTime Start, DateTime End)> kept)
        {
            var result = new List<Session>();
            var taken = new List<(DateTime Start, DateTime End)>(kept);

            // Day number since a fixed date, so the rotation keeps moving from day to day.
            int dayNumber = (int)(date - DateTime.UnixEpoch).TotalDays;
            DateTime cursor = date + ScheduleRules.EarliestStart;
            DateTime latest = date + ScheduleRules.LatestStart;
            int slot = 0;

            while (cursor <= latest)
            {
                var movie = movies[(slot + venueIndex + dayNumber) % movies.Count];
                int duration = movie.Duration > 0 ? movie.Duration : FallbackDurationMinutes;
                DateTime end = cursor.AddMinutes(duration);

                var conflict = taken.FirstOrDefault(t => ScheduleRules.Conflicts(cursor, end, t.Start, t.End));
                if (conflict != default)
                {
                    // Skip past the booked session that's in the way and try again.
                    cursor = RoundUpToSlot(conflict.End + ScheduleRules.MinGap);
                    continue;
                }

                result.Add(new Session
                {
                    StartTime = cursor,
                    EndTime = end,
                    VenueId = venueId,
                    MovieId = movie.Id,
                    Pricing = new Pricing
                    {
                        Economy = ScheduleRules.DefaultEconomyPrice,
                        Standard = ScheduleRules.DefaultStandardPrice,
                        Premium = ScheduleRules.DefaultPremiumPrice
                    },
                    Bookings = new List<Booking>()
                });
                taken.Add((cursor, end));

                cursor = RoundUpToSlot(end + ScheduleRules.MinGap);
                slot++;
            }

            return result;
        }

        private static DateTime RoundUpToSlot(DateTime time)
        {
            long slotTicks = TimeSpan.FromMinutes(SlotMinutes).Ticks;
            long remainder = time.Ticks % slotTicks;
            return remainder == 0 ? time : time.AddTicks(slotTicks - remainder);
        }
    }
}
