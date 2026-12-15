using BlazorCinemaMS.Client.Pages.Admin;
using BlazorCinemaMS.Server.Helper.Utility;
using BlazorCinemaMS.Server.Repositories.SharedRepository;
using BlazorCinemaMS.Server.Services.EmailService;
using BlazorCinemaMS.Server.Services.NetworkService;
using BlazorCinemaMS.Shared.DTOs;
using BlazorCinemaMS.Shared.Others;
using BlazorCinemaMS.Shared.ViewModels;
using CinemaMS.Helper.Schedule;
using CinemaMS.Interfaces;
using CinemaMS.Models;
using Mapster;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using System.Security.Claims;



// For more information on enabling Web API for empty projects, visit https://go.microsoft.com/fwlink/?LinkID=397860

namespace BlazorCinemaMS.Server.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    //  [Authorize(Roles="Member")]
    public class AdminController : ControllerBase
    {
        private readonly IMoviesService _moviesService;
        private readonly IMovieRepository _movieRepo;
        private readonly IUtilityService _utility;
        private readonly IBranchRepository _branchRepo;
        private readonly ISessionRepository _sessionRepo;
        private readonly ISharedRepository _sharedRepo;
        public readonly IEmailService _emailService;
        public readonly UserManager<AppUser> _userManager;
        private readonly ScheduleGenerator _scheduleGenerator;
        private readonly IConfiguration _configuration;
        public AdminController(
            IMoviesService moviesService,
            IUtilityService utilityService,
            IMovieRepository movieRepository,
            IBranchRepository branchRepository,
            ISessionRepository sessionRepository,
            ISharedRepository sharedRepo,
            IEmailService emailService,
            UserManager<AppUser> userManager,
            ScheduleGenerator scheduleGenerator,
            IConfiguration configuration)
        {

            _moviesService = moviesService;
            _utility = utilityService;
            _movieRepo = movieRepository;
            _branchRepo = branchRepository;
            _sessionRepo = sessionRepository;
            _sharedRepo = sharedRepo;
            _emailService = emailService;
            _userManager = userManager;
            _scheduleGenerator = scheduleGenerator;
            _configuration = configuration;
        }


        // GET: api/<AdminController>
        [Authorize(Policy = "AdminOnly")]
        [HttpGet("topMovies")]
        public async Task<TrendingMoviesDTO> GetTrendingMovies()
        {
            return await _moviesService.GetTrendingMovies();
        }

        [HttpGet("movieSuggestions/{name}")]
        [Authorize(Policy = "AdminOnly")]
        public async Task<TrendingMoviesDTO> GetMovieSuggestions(string name)
        {
            return await _moviesService.GetMovieSuggestionsByName(name);
        }

        [HttpGet("movies/{id}")]
        [Authorize(Policy = "AdminOnly")]
        public async Task<MovieDetailsDTO> GetMovieById(int id)
        {
            return await _moviesService.GetMovieById(id);
        }


        [Authorize(Policy = "AdminOnly")]
        [HttpDelete("movies/{id}")]
        public async Task<bool> DeleteMovieById(int id)
        {
            return await _movieRepo.DeleteByIdAsync(id);
        }



        [Authorize(Policy = "AdminOnly")]
        [HttpPost("movies")]
        public async Task<ActionResult<bool>> AddMovie([FromBody] int id)
        {
            if (await _movieRepo.ExistsByMovieDbIdAsync(id))
            {
                return Conflict("Movie already added to the database.");
            }

            MovieDetailsDTO movieDetails = await GetMovieById(id);
            Movie movie = _utility.GetMovieFromMovieDetailsDTO(movieDetails);

            if (_movieRepo.Add(movie))
            {
                return Ok(true);
            }

            if (await _movieRepo.ExistsByMovieDbIdAsync(id))
            {
                return Conflict("Movie already added to the database.");
            }

            return StatusCode(StatusCodes.Status500InternalServerError, "Could not add the movie to the database.");
        }




        [HttpGet("movies")]
        public async Task<IEnumerable<MovieDTO>> GetAllMovies()
        {
            IEnumerable<Movie> movies = await _movieRepo.GetAllMoviesAsync();

            IEnumerable<MovieDTO> movieDTOs = movies.Adapt<IEnumerable<MovieDTO>>();


            return movieDTOs;
        }


        [HttpGet("activeMovies")]
        public async Task<IEnumerable<MovieDTO>> GetAllActiveMovies()
        {
            IEnumerable<Movie> movies = await _movieRepo.GetAllActiveMoviesAsync();

            IEnumerable<MovieDTO> movieDTOs = movies.Adapt<IEnumerable<MovieDTO>>();


            return movieDTOs;
        }




        [HttpPost("branches")]
        [Authorize(Policy = "AdminOnly")]
        public async Task<bool> AddBranch([FromBody] string branchAsString)
        {
            BranchVM branchVM = JsonSerializer.Deserialize<BranchVM>(branchAsString);

            Branch branch = _utility.GetBranchFromBranchVM(branchVM);

            bool result = await _branchRepo.AddBranch(branch);

            // Every venue of a new branch is new: give it a timetable straight away.
            if (result)
                await GenerateScheduleForVenuesAsync(await _branchRepo.GetVenueIdsAsync(branch.Id));

            return result;
        }


        [HttpPut("branches")]
        [Authorize(Policy = "AdminOnly")]
        public async Task<bool> UpdateBranch([FromBody] string branchAsString)
        {
            BranchVM branchVM = JsonSerializer.Deserialize<BranchVM>(branchAsString);

            //   Branch branch = _utility.GetBranchFromBranchVMWithId(branchVM);

            Branch branch = branchVM.Adapt<Branch>();



            List<int> venueIdsBefore = await _branchRepo.GetVenueIdsAsync(branch.Id);

            bool result = await _branchRepo.UpdateBranch(branch);

            // Venues added in this update get a timetable straight away.
            if (result)
            {
                List<int> newVenueIds = (await _branchRepo.GetVenueIdsAsync(branch.Id)).Except(venueIdsBefore).ToList();
                await GenerateScheduleForVenuesAsync(newVenueIds);
            }

            return result;
        }


        private async Task GenerateScheduleForVenuesAsync(List<int> venueIds)
        {
            if (venueIds.Count == 0) return;

            int days = _configuration.GetValue("Schedule:Days", ScheduleGenerator.DefaultDays);
            await _scheduleGenerator.RegenerateAsync(ScheduleGenerator.FirstDay, days, venueIds);
        }




        [HttpGet("branches")]
        public async Task<IEnumerable<BranchDTO>> GetBranches()
        {

            IEnumerable<Branch> branches = await _branchRepo.GetAllBranchesAsync();


            IEnumerable<BranchDTO> branchDTOs = branches.Adapt<IEnumerable<BranchDTO>>();

            return branchDTOs;
        }








        [HttpGet("justBranches")]
        public async Task<IEnumerable<BranchDTO>> GetJustBranches()
        {

            IEnumerable<Branch> branches = await _branchRepo.GetAllBranchesWithoutVenuesAsync();


            IEnumerable<BranchDTO> branchDTOs = branches.Adapt<IEnumerable<BranchDTO>>();

            return branchDTOs;
        }


        [HttpDelete("branches/{id}")]
        [Authorize(Policy = "AdminOnly")]
        public async Task<ActionResult<bool>> DeleteBranches(int id)
        {
            // The demo admin is shared by every visitor in DEMO_MODE, and a delete cascades to all the
            // branch's venues, sessions and bookings, so that account may not delete branches.
            if (DemoAccountEmails.IsDemoAdmin(User.FindFirstValue(ClaimTypes.Email)))
                return StatusCode(StatusCodes.Status403Forbidden,
                    "The demo admin account can't delete branches. Sign in with your own admin account to delete one.");

            if (await _branchRepo.GetDeleteSummaryAsync(id) is null)
                return NotFound("Branch not found.");

            return Ok(await _branchRepo.DeleteBranchById(id));
        }

        [HttpGet("branches/{id}/deleteSummary")]
        [Authorize(Policy = "AdminOnly")]
        public async Task<ActionResult<BranchDeleteSummaryDTO>> GetBranchDeleteSummary(int id)
        {
            var summary = await _branchRepo.GetDeleteSummaryAsync(id);
            return summary is null ? NotFound("Branch not found.") : Ok(summary);
        }


        [HttpGet("venueSeats/{id}")]
        public async Task<IEnumerable<Seat>> GetSeatsByVenueId(int id)
        {
            return await _branchRepo.GetSeatsByVenueIdAsync(id);
        }





        [HttpGet("branchesWithSessions")]
        public async Task<IEnumerable<BranchDTO>> GetBranchesWithSession()
        {
            IEnumerable<Branch> branches = await _sharedRepo.GetAllCompleteBranches();
            IEnumerable<BranchDTO> branchDTOs = branches.Adapt<IEnumerable<BranchDTO>>();

            return branchDTOs;
        }

        [HttpGet("venues/{id}")]
        public VenueDTO GetVenueById(int id)
        {
            return _sessionRepo.GetVenueById(id).Adapt<VenueDTO>();
        }


        [HttpGet("branches/{id}")]
        public BranchDTO GetBranchById(int id)
        {
            return _sessionRepo.GetBranchById(id).Adapt<BranchDTO>();
        }

        [HttpGet("fullBranches/{id}")]
        public async Task<BranchDTO> GetFullBranchById(int id)
        {
            Branch branch = await _branchRepo.GetFullBranchById(id);

            return branch.Adapt<BranchDTO>();

        }





        [HttpPost("sessions")]
        [Authorize(Policy = "AdminOnly")]
        public async Task<ActionResult<bool>> AddSession([FromBody] SessionVM sessionVM)
        {
            if (_sessionRepo.GetVenueById(sessionVM.VenueId) is null)
                return BadRequest("Venue not found.");

            int? duration = await _sessionRepo.GetMovieDurationAsync(sessionVM.MovieId);
            if (duration is null)
                return BadRequest("Movie not found.");

            // The end time is computed here from the movie, not taken from the client.
            DateTime start = sessionVM.StartTime;
            DateTime end = start.AddMinutes(duration.Value);

            if (start.Date < ScheduleGenerator.FirstDay)
                return BadRequest("Start date must be tomorrow or later.");

            string? error = ScheduleRules.Validate(start, end, await _sessionRepo.GetVenueSessionTimesAsync(sessionVM.VenueId));
            if (error is not null)
                return BadRequest(error);

            Session session = _utility.GetSessionFromSessionVM(sessionVM);
            session.StartTime = start;
            session.EndTime = end;

            bool result = await _sessionRepo.Add(session);

            return Ok(result);
        }


        [HttpPut("sessions/{id}")]
        [Authorize(Policy = "AdminOnly")]
        public async Task<ActionResult<bool>> UpdateSession(int id, [FromBody] SessionVM sessionVM)
        {
            Session? session = await _sessionRepo.GetSessionByIdAsync(id);
            if (session is null)
                return NotFound("Session not found.");

            if (sessionVM.VenueId != session.VenueId)
            {
                // Booked seats belong to the venue, so a booked session can't move.
                if (await _sessionRepo.HasBookingsAsync(id))
                    return BadRequest("This session has bookings, so its venue can't be changed.");

                if (_sessionRepo.GetVenueById(sessionVM.VenueId) is null)
                    return BadRequest("Venue not found.");
            }

            int? duration = await _sessionRepo.GetMovieDurationAsync(sessionVM.MovieId);
            if (duration is null)
                return BadRequest("Movie not found.");

            DateTime start = sessionVM.StartTime;
            DateTime end = start.AddMinutes(duration.Value);

            if (start.Date < ScheduleGenerator.FirstDay)
                return BadRequest("Start date must be tomorrow or later.");

            string? error = ScheduleRules.Validate(start, end, await _sessionRepo.GetVenueSessionTimesAsync(sessionVM.VenueId, id));
            if (error is not null)
                return BadRequest(error);

            session.StartTime = start;
            session.EndTime = end;
            session.MovieId = sessionVM.MovieId;
            session.VenueId = sessionVM.VenueId;
            session.Pricing ??= new Pricing();
            session.Pricing.Economy = sessionVM.Pricing.Economy;
            session.Pricing.Standard = sessionVM.Pricing.Standard;
            session.Pricing.Premium = sessionVM.Pricing.Premium;

            await _sessionRepo.SaveAsync();

            return Ok(true);
        }


        [HttpGet("sessions")]
        public async Task<List<SessionDTO>> GetAllSessions()
        {
            var result = await _sessionRepo.GetAllSessionsAsync();
            return result.Adapt<List<SessionDTO>>();
        }


        [HttpDelete("sessions/{id}")]
        [Authorize(Policy = "AdminOnly")]
        public async Task<bool> DeleteSession(int id)
        {
            return await _sessionRepo.DeleteSessionByIdAsync(id);
        }



        [HttpGet("completeSessions")]
        [Authorize(Policy = "AdminOnly")]
        public async Task<List<SessionDTO>> GetAllSessionsComplete()
        {
            var result = await _sessionRepo.GetAllSessionsCompleteAsync();
            var finalResult = result.Adapt<List<SessionDTO>>();

            // Attach each booking's guest customer in one batch query, so the admin page doesn't
            // need a request per booking. (Venues are [JsonIgnore] on SessionDTO; the client
            // matches them from the branches list.)
            // Materialize first: the mapped IEnumerable may build new objects on each enumeration.
            foreach (var session in finalResult)
                session.Bookings = session.Bookings?.ToList() ?? new List<BookingDTO>();

            var bookings = finalResult.SelectMany(s => s.Bookings).ToList();
            var customers = (await _sessionRepo.GetCustomersByBookingIdsAsync(bookings.Select(b => b.Id)))
                .GroupBy(c => c.BookingId)
                .ToDictionary(g => g.Key, g => g.First().Adapt<CustomerDTO>());

            foreach (var booking in bookings)
                booking.Customer = customers.GetValueOrDefault(booking.Id);

            return finalResult;
        }


        [HttpGet("completeSessions/{id}")]
        public async Task<SessionDTO> GetCompleteSessionById(int id)
        {
            var result = await _sessionRepo.GetCompleteSessionByIdAsync(id);
            var finalResult = result.Adapt<SessionDTO>();

            // Public endpoint (seat map): expose which seats are taken, not who booked them.
            foreach (var booking in finalResult.Bookings ?? Enumerable.Empty<BookingDTO>())
            {
                booking.User = null;
                booking.UserId = null;
                booking.Customer = null;
            }

            return finalResult;
        }


        [HttpGet("sessions/{id}")]
        public async Task<SessionDTO> GetSessionById(int id)
        {
            var result = await _sessionRepo.GetSessionByIdAsync(id);
            var finalResult = result.Adapt<SessionDTO>();

            return finalResult;
        }


        [HttpPost("bookings")]
        public async Task<ActionResult<bool>> AddBooking([FromBody] string bookingAsString)
        {
            BookingDTO bookingDTO = JsonSerializer.Deserialize<BookingDTO>(bookingAsString);
            Booking booking;

            AppUser? user = null;
            if (bookingDTO.User != null)
            {
                var auth = await HttpContext.AuthenticateAsync(JwtBearerDefaults.AuthenticationScheme);
                var email = auth.Principal?.FindFirstValue(ClaimTypes.Email);
                if (email is null) return Unauthorized();
                user = await _userManager.FindByEmailAsync(email);
                if (user is null) return Unauthorized();
                if (_utility.CardDetailsAreDifferent(bookingDTO.User, user))
                {
                    _utility.UpdateUser(bookingDTO.User, user);
                    await _userManager.UpdateAsync(user);
                }
            }
            booking = _utility.GetBookingFromBookingDTO(bookingDTO, user);


            ICollection<Seat> Seats = _sessionRepo.GetTrackedSeats(booking.Seats);
            booking.Seats = Seats;


            bool result = await _sessionRepo.AddBooking(booking);


            return Ok(result);
        }




        [HttpPost("confirmationEmail")]
        public async Task<ActionResult<bool>> SendConfirmationEmail([FromBody] string data)
        {
            SessionAndBookingDTO? sessionAndBooking;
            try
            {
                sessionAndBooking = JsonSerializer.Deserialize<SessionAndBookingDTO>(data);
            }
            catch (JsonException)
            {
                return BadRequest("Invalid booking data.");
            }

            if (sessionAndBooking?.Session == null || sessionAndBooking.Booking == null
                || (sessionAndBooking.Booking.User == null && sessionAndBooking.Booking.Customer == null))
                return BadRequest("Invalid booking data.");

            Venue? venue = await _branchRepo.GetVenueByIdWithBranch(sessionAndBooking.Session.VenueId);
            if (venue == null)
                return BadRequest("Venue not found.");

            sessionAndBooking.Session.Venue = venue.Adapt<VenueDTO>();

            EmailDTO email = _utility.GetEmail(sessionAndBooking);

            return Ok(await _emailService.SendEmailAsync(email));
        }



        [HttpGet("customerByBooking/{bookingId}")]
        [Authorize(Policy = "AdminOnly")]
        public async Task<CustomerDTO> GetCustomerByBookingId(int bookingId)
        {
            Customer customer = await _sessionRepo.GetCustomerByBookingId(bookingId);

            return customer != null ? _utility.GetCustomerDTOFromCustomer(customer) : null;
        }

        //[HttpPost("bookings")]
        //public async Task<bool> AddBooking([FromBody] int bookingId)
        //{
        //    // Booking booking = bookingDTO.Adapt<Booking>();

        //    // bool result = await _sessionRepo.AddBooking(booking);

        //    return true ;
        //}








    }
}
