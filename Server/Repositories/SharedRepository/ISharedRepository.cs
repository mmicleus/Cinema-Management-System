using CinemaMS.Models;
using Microsoft.EntityFrameworkCore;

namespace BlazorCinemaMS.Server.Repositories.SharedRepository
{
	public interface ISharedRepository
	{
		Task<IEnumerable<Branch>> GetAllCompleteBranches();

	}
}
