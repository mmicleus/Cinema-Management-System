using CinemaMS.Data;
using CinemaMS.Models;
using Microsoft.EntityFrameworkCore;
using System.Reflection.Metadata.Ecma335;

namespace BlazorCinemaMS.Server.Repositories.SharedRepository
{
	public class SharedRepository:ISharedRepository
	{
		public readonly AppDbContext _context;

		public SharedRepository(AppDbContext context)
		{
			_context = context;
		}

		// Branches with their venues, each venue's sessions (with the movie) and seats.
		// One query per level (split queries are the default in Program.cs), instead of
		// one query per venue and one per session's movie.
		// Synchronous on purpose: SqlClient reads large text values (the branch's base64 ImageUrl)
		// very slowly with async reads (~0.5 s here vs ~30 ms sync).
		public Task<IEnumerable<Branch>> GetAllCompleteBranches()
		{
			IEnumerable<Branch> branches = _context.Branches
				.Include(b => b.Coords)
				.Include(b => b.Venues).ThenInclude(v => v.Sessions.OrderBy(s => s.StartTime)).ThenInclude(s => s.Movie)
				.Include(b => b.Venues).ThenInclude(v => v.Seats)
				.ToList();

			return Task.FromResult(branches);
		}

	

	}
}
