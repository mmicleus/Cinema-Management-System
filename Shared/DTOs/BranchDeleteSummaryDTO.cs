namespace BlazorCinemaMS.Shared.DTOs
{
	/// <summary>What deleting a branch would remove, shown in the confirmation dialog.</summary>
	public class BranchDeleteSummaryDTO
	{
		public string BranchName { get; set; } = string.Empty;

		public int Venues { get; set; }

		public int Sessions { get; set; }

		public int UpcomingSessions { get; set; }

		public int Bookings { get; set; }

		public int UpcomingBookings { get; set; }
	}
}
