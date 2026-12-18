using BlazorCinemaMS.Shared.DTOs;
using BlazorCinemaMS.Shared.Validation;
using BlazorCinemaMS.Shared.ViewModels;
using CinemaMS.Data;
using CinemaMS.Interfaces;
using CinemaMS.Models;

using Mapster;
using Microsoft.Identity.Client;
using Microsoft.IdentityModel.Tokens;
using Org.BouncyCastle.Asn1.X509;
using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace BlazorCinemaMS.Server.Helper.Utility
{
    public class UtilityService : IUtilityService
    {
        private readonly IMovieRepository _movieRepo;
        private readonly ISessionRepository _sessionRepo;
        private readonly IConfiguration _config;
        private readonly AppDbContext _context;
        public UtilityService(IMovieRepository movieRepository,
            ISessionRepository sessionRepository,
            IConfiguration config)
        {
            _movieRepo = movieRepository;
            _sessionRepo = sessionRepository;
            _config = config;
        }

        // e.g. "Thu, 17 December, 9:30 PM – 11:28 PM" (English regardless of the server's culture).
        public string GetFormattedSessionTime(DateTime start, DateTime end)
        {
            return start.ToString("ddd, dd MMMM, h:mm tt", CultureInfo.InvariantCulture)
                + " – " + end.ToString("h:mm tt", CultureInfo.InvariantCulture);
        }

        public string GetSeatAsHTML(SeatDTO seat)
        {
            return $"<span>{seat.Label}</span>";
        }


        public string GetTicketsAsString(SessionAndBookingDTO data)
        {
            return string.Join("&nbsp;&nbsp;&nbsp;", data.Booking.Seats.Select(s => GetSeatAsHTML(s)));    
        }

        public string GetBookingAsString(SessionAndBookingDTO booking)
        {   
           return $"<div> <h2>{booking.Session.Movie.Title}</h2><span>{booking.Session.Venue.Branch.Name + " " + booking.Session.Venue.Name} </span> <br> <span> {GetFormattedSessionTime(booking.Session.StartTime, booking.Session.EndTime)} </span> <div><h3><b>Seats:</b></h3> <div>{GetTicketsAsString(booking)}</div></div> <p><span><h3><b>Paid:</b></h3></span> <span>€{booking.Booking.TotalAmount}</span> </p><div>";
        }

        public string GetEmailBody(SessionAndBookingDTO data)
        {

            string intro = $"<h2>Dear {(data.Booking.Customer != null ? data.Booking.Customer.FirstName : data.Booking.User.Email)},<br> The following booking has been made:</h2><br>";


            var bookingAsString = GetBookingAsString(data);
            //var bookings = fo.bookings.Select((booking) => GetBookingAsString(booking));


            return intro + bookingAsString;
        }

        public bool CardDetailsAreDifferent(AppUserDTO user1, AppUser user2)
        {

            return !(
                string.Equals(user1.NameOnCard, user2.NameOnCard) &&
                string.Equals(PaymentCard.Mask(user1.CreditCardNumber), PaymentCard.Mask(user2.CardNumber)) &&
                string.Equals(user1.ExpYear, user2.ExpYear) &&
                string.Equals(user1.ExpMonth, user2.ExpMonth)
                );
        }


        // Saves the card the user just paid with: masked number and expiry only (never a full number or CVV).
        public void UpdateUser(AppUserDTO userDTO, AppUser user)
        {
            user.NameOnCard = userDTO.NameOnCard;
            user.CardNumber = PaymentCard.Mask(userDTO.CreditCardNumber);
            user.ExpYear = userDTO.ExpYear;
            user.ExpMonth = userDTO.ExpMonth;
        }


        public string ExtractAuthorizationToken(string token)
        {
            string toRemove = "Bearer ";
            return token.Replace(toRemove,"");
        }

        public string GetAuthorizationToken(IHeaderDictionary headers)
        {
            return ExtractAuthorizationToken(headers.First(h => h.Key == "Authorization").Value);
        }


        public string? GetEmailFromClaims(IEnumerable<Claim> claims)
        {
            foreach(Claim claim in claims) {
                if (claim.Type.EndsWith("emailaddress"))
                {
                    return claim.Value;
                }
            }

            return null;
        }



        public SecurityToken? TestJwtSecurityTokenHandler(string token)
        {
            //var stream =
            //    "eyJhbGciOiJSUzI1NiJ9.eyJpc3MiOiJJU1MiLCJzY29wZSI6Imh0dHBzOi8vbGFyaW0uZG5zY2UuZG91YW5lL2NpZWxzZXJ2aWNlL3dzIiwiYXVkIjoiaHR0cHM6Ly9kb3VhbmUuZmluYW5jZXMuZ291di5mci9vYXV0aDIvdjEiLCJpYXQiOiJcL0RhdGUoMTQ2ODM2MjU5Mzc4NClcLyJ9";
           
            var handler = new JwtSecurityTokenHandler();

            var jsonToken = handler.ReadToken(token);

            return jsonToken;
        }



        public EmailDTO GetEmail(SessionAndBookingDTO data)
        {
            if(data.Booking.User != null)
            {
                return new EmailDTO
                {
                    // Email, not Username: usernames are letters/digits only and can't receive mail.
                    To = data.Booking.User.Email,
                    Subject = "Order Confirmation",
                    Body = GetEmailBody(data)
                };
            }
            else
            {
                return new EmailDTO
                {
                    To = data.Booking.Customer.Email,
                    Subject = "Order Confirmation",
                    Body = GetEmailBody(data)
                };
            }
            
        }

        public AppUserDTO GetAppUserDTOFromUser(AppUser user)
        {
            return new AppUserDTO()
            {
                Username = user.UserName,
                Phone = user.PhoneNumber,
                Address = user.Address,
                Email = user.Email,
                NameOnCard = user.NameOnCard,
                CreditCardNumber = PaymentCard.Mask(user.CardNumber),
                ExpMonth = user.ExpMonth,
                ExpYear = user.ExpYear
            };
        }

        public Customer GetCustomerFromCustomerDTO(CustomerDTO customerDTO)
        {
            return new Customer()
            {
                FirstName = customerDTO.FirstName,
                LastName = customerDTO.LastName,
                Email = customerDTO.Email,
                Phone = customerDTO.Phone,
                Address = customerDTO.Address,
                NameOnCard = customerDTO.NameOnCard,
                CardNumber = PaymentCard.Mask(customerDTO.CardNumber),
                ExpMonth = customerDTO.ExpMonth,
                ExpYear = customerDTO.ExpYear,
            };
        }


        public CustomerDTO GetCustomerDTOFromCustomer(Customer customer)
        {
            return new CustomerDTO()
            {
                FirstName = customer.FirstName,
                LastName = customer.LastName,
                Email = customer.Email,
                Phone = customer.Phone,
                Address = customer.Address,
            };
        }



        public Booking GetBookingFromBookingDTO(BookingDTO bookingDTO,AppUser user)
        {
            if(user != null)
            {
                return new Booking()
                {
                    TotalAmount = bookingDTO.TotalAmount,
                    User = user,
                    Seats = bookingDTO.Seats.Adapt<Collection<Seat>>(),
                    SessionId = bookingDTO.SessionId
                };
            }
            else
            {
                return new Booking()
                {
                    TotalAmount = bookingDTO.TotalAmount,
                    Customer = GetCustomerFromCustomerDTO(bookingDTO.Customer),
                    Seats = bookingDTO.Seats.Adapt<Collection<Seat>>(),
                    SessionId = bookingDTO.SessionId
                };
            }
 
        }

        public PricingDTO GetPricingDTOFromPricing(Pricing pricing)
        {
            return new PricingDTO()
            {
                Economy = pricing.Economy,
                Standard = pricing.Standard,
                Premium = pricing.Premium,
            };
        }

        public GenreDTO GetGenreDTOFromGenre(Genre genre)
        {
            return new GenreDTO()
            {
                Id = genre.Id,
                Name = genre.Name,
            };
        }

        public MovieDTO GetMovieDTOFromMovie(Movie movie)
        {
            return new MovieDTO()
            {
                Id = movie.Id,
                Title = movie.Title,
                Overview = movie.Overview,
                Duration = movie.Duration,
                MovieDbId = movie.MovieDbId,
                BackdropPath = movie.BackdropPath,
                PosterPath = movie.PosterPath,
                ReleaseDate = movie.ReleaseDate,
                VoteAverage = movie.VoteAverage,
                Genres = movie.Genres.Select(g => GetGenreDTOFromGenre(g)),

            };
        }

        public SessionDTO GetSessionDTOFromSession(Session session)
        {
            return new SessionDTO()
            {
                Id = session.Id,
                StartTime = session.StartTime,
                EndTime = session.EndTime,
                Pricing = GetPricingDTOFromPricing(session.Pricing),
                VenueId = session.VenueId,
                MovieId = session.MovieId,
                Movie = GetMovieDTOFromMovie(session.Movie)

            };
        }


        public BookingDTO GetBookingDTOFromBooking(Booking booking)
        {
            return new BookingDTO()
            {
                Id = booking.Id,
                TotalAmount = booking.TotalAmount,
                Customer = booking.Customer != null ? booking.Customer.Adapt<CustomerDTO>() : null,
                UserId = booking.UserId,
                Seats = booking.Seats.Adapt<IEnumerable<SeatDTO>>(),
                SessionId = booking.SessionId,
                Session = GetSessionDTOFromSession(booking.Session)
            };
        }









        public List<Session> GetSessionsByDate(List<Session> sessions, DateOnly date)
        {
            return sessions.Where(s => date.CompareTo(DateOnly.FromDateTime(s.StartTime)) == 0).ToList();
        }

        public List<Seat> ExtractAllBookedSeats(List<Booking> bookings)
        {
            List<Seat> bookedSeats = new List<Seat>();

            foreach (Booking bk in bookings)
            {
                foreach (Seat st in bk.Seats)
                {
                    bookedSeats.Add(st);
                }
            }


            return bookedSeats;
        }


        public async Task<List<Movie>> GetAllMoviesAndSessionsInBranch(int id)
        {
            IEnumerable<Movie> movies = await _movieRepo.GetAllMoviesNoTrackingsAsync();

            IEnumerable<Session> sessions = await _sessionRepo.GetSessionsByBranchAsync(id);

            foreach (Movie m in movies)
            {
                m.Sessions = m.Sessions.Where(s => sessions.Select(i => i.Id).Contains(s.Id));
            }

            return movies.Where(m => m.Sessions.Count() > 0).ToList();
        }

        public int GetRandomDurationInMinutes(int min, int max)
        {
            Random r = new Random();
            return r.Next(min, max);
        }

        public Genre GetGenreFromGenreDTO(GenreDTO genreDTO)
        {
            Genre genre = new Genre()
            {
                Name = genreDTO.Name
            };

            return genre;
        }

        public IEnumerable<Genre> GetGenresFromGenreDTOs(IEnumerable<GenreDTO> genreDTOs)
        {
            List<Genre> genres = new List<Genre>();

            foreach (var genreDTO in genreDTOs)
            {
                genres.Add(GetGenreFromGenreDTO(genreDTO));
            }

            return genres;

        }

		public Session GetSessionFromSessionVM(SessionVM sessionVM)
        {
            return sessionVM.Adapt<Session>();
        }




        public Movie GetMovieFromMovieDetailsDTO(MovieDetailsDTO movieDTO)
        {
            Movie movie = new Movie()
            {
                Title = movieDTO.original_title,
                Overview = movieDTO.overview,
                Duration = GetRandomDurationInMinutes(60, 150),
                MovieDbId = movieDTO.id,
                BackdropPath = movieDTO.backdrop_path,
                PosterPath = movieDTO.poster_path,
                ReleaseDate = DateTime.TryParse(movieDTO.release_date, out DateTime result) == true ? result : null,
                VoteAverage = movieDTO.vote_average,
                Genres = GetGenresFromGenreDTOs(movieDTO.genres),
            };

            return movie;
        }



        public void PrependBaseAddressToImagePaths(IEnumerable<ApiMovieDTO> movies)
        {
            foreach (var item in movies)
            {
                item.backdrop_path = _config.GetSection("MoviePostersBaseAddress").Value + item.backdrop_path;
                item.poster_path = _config.GetSection("MoviePostersBaseAddress").Value + item.poster_path;
                //item.backdrop_path = "https://image.tmdb.org/t/p/original" + item.backdrop_path;
                //item.poster_path = "https://image.tmdb.org/t/p/original" + item.poster_path;
            }
        }

        public void PrependBaseAddressToImagePath(MovieDetailsDTO movie)
        {

            movie.backdrop_path = _config.GetSection("MoviePostersBaseAddress").Value + movie.backdrop_path;
            movie.poster_path = _config.GetSection("MoviePostersBaseAddress").Value + movie.poster_path;
            //item.backdrop_path = "https://image.tmdb.org/t/p/original" + item.backdrop_path;
            //item.poster_path = "https://image.tmdb.org/t/p/original" + item.poster_path;
        }

        public Coords GetCoordsFromCoordsVM(CoordsVM coordsVM)
        {
            return new Coords()
            {
                Lat = coordsVM.Lat,
                Lng = coordsVM.Lng
            };
        }

        public Seat GetSeatFromSeatVM(SeatVM seat)
        {
            return new Seat()
            {
                Label = seat.Label,
            };
        }



        public Venue GetVenueFromVenueVM(VenueVM venueVM)
        {
            return new Venue()
            {
                Id = venueVM.Id,
                Capacity = venueVM.Capacity,
                Name = venueVM.Name,
                Seats = venueVM.Seats.Select(seat => GetSeatFromSeatVM(seat)).ToList()
            };
        }
    



    public Branch GetBranchFromBranchVM(BranchVM branchVM)
    {
            return new Branch()
            {
               // Id = branchVM.Id,
                Address = branchVM.Address,
                ImageUrl = branchVM.Image,
                Name = branchVM.Name,
                Coords = new Coords()
                {
                    Lat = branchVM.Coords.Lat,
                    Lng = branchVM.Coords.Lng
                },
                Venues = branchVM.Venues.Select(venue => new Venue()
                {
                    Capacity = venue.Capacity,
                    NrOfRows = venue.NrOfRows,
                    NrOfColumns = venue.NrOfColumns,
                    Name = venue.Name,
                    Seats = venue.Seats.Select(seat => new Seat()
                    {
                        Label = seat.Label,
                        SeatClass = seat.SeatClass
                    }).ToList()
                }).ToList()
            };
    }


		public Branch GetBranchFromBranchVMWithId(BranchVM branchVM)
		{
			return new Branch()
			{
				Id = branchVM.Id,
				Address = branchVM.Address,
				ImageUrl = branchVM.Image,
				Name = branchVM.Name,
				Coords = new Coords()
				{
					Lat = branchVM.Coords.Lat,
					Lng = branchVM.Coords.Lng
				},
				Venues = branchVM.Venues.Select(venue => new Venue()
				{
					Capacity = venue.Capacity,
					Name = venue.Name,
					Seats = venue.Seats.Select(seat => new Seat()
					{
						Label = seat.Label,
					}).ToList()
				}).ToList()
			};
		}



		public List<int> GetVenueIdsToDelete(IEnumerable<Venue> newVenues, IEnumerable<Venue> oldVenues)
        {
		    List<int> IdsToDelete = new List<int>();

            foreach(Venue v in oldVenues)
            {
                int id = v.Id;
                if(!newVenues.Select(newV => newV.Id).Contains(id) && id != 0)
                {
                    IdsToDelete.Add(id);
                }
            }

            return IdsToDelete;

		}


        public List<Venue> GetNewVenues(List<Venue> venues)
        {
            return venues.Where(v => v.Id == 0).ToList();
        }


       
        

    
    






}
}
        


     
