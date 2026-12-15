using BlazorCinemaMS.Shared.DTOs;
using BlazorCinemaMS.Shared.ViewModels;

namespace BlazorCinemaMS.Client.Services.BranchesService
{
	public interface IBranchesService
	{
		BranchDTO FullBranch { get; set; }
		IEnumerable<BranchDTO> Branches { get; set; }
		Task<bool> AddBranch(BranchVM branch);

		/// <returns>Ok, or the server's message in Error (e.g. the demo admin isn't allowed to delete).</returns>
		Task<(bool Ok, string? Error)> DeleteBranch(int branchId);

		/// <summary>What deleting the branch would remove; null if it couldn't be loaded.</summary>
		Task<BranchDeleteSummaryDTO?> GetDeleteSummary(int branchId);

		IEnumerable<VenueDTO> Venues { get; set; }

		Task GetAllBranches();

		Task<List<BranchDTO>> GetJustBranches();

		//Task<BranchDTO> GetBranchByIdExplicitLoading(int branchId);

		Task<BranchDTO> GetFullBranchById(int branchId);

		BranchDTO? GetBranchById(int branchId);

		Task<bool> UpdateBranch(BranchVM branch);

		//Task<bool> DeleteSession(int sessionId);
	}
}
