using BlazorCinemaMS.Shared.DTOs;
using BlazorCinemaMS.Shared.ViewModels;

namespace BlazorCinemaMS.Client.Services.SessionsService
{
	public interface ISessionsService
	{

		List<SessionDTO> Sessions { get; set; }

		/// <summary>Branches with their venues (no sessions), loaded by GetSessions(); used for the filters.</summary>
		List<BranchDTO> Branches { get; }

        /// <returns>Ok, or the server's validation message in Error.</returns>
        Task<(bool Ok, string? Error)> AddSession(SessionVM sessionVM);

        Task<(bool Ok, string? Error)> UpdateSession(int sessionId, SessionVM sessionVM);

		Task GetSessions();

		Task<IEnumerable<BookingDTO>> GetUserBookings();

		Task<SessionDTO> GetFullSessionByIdNoBookings(int sessionId);


        SessionDTO GetLocalSessionById(int sessionId);

		Task<SessionDTO> GetSessionByIdWithSeats(int sessionId);

		Task<SessionDTO> GetFullSessionById(int sessionId);

		Task<SessionDTO> GetFullSessionByIdForUser(int sessionId);

		Task<bool> AddBooking(BookingDTO booking);

		Task<CustomerDTO> GetCustomerByBookingId(int bookingId);




        Task<bool> DeleteSession(int sessionId);

		void DeleteLocalSession(int sessionId);




	}
}
