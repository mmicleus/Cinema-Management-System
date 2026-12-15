using System;

namespace BlazorCinemaMS.Shared.Others
{
	/// <summary>
	/// Emails of the DEMO_MODE accounts, shared by the server (which creates them) and the client
	/// (which adjusts the UI for them), so the two can't drift apart.
	/// </summary>
	public static class DemoAccountEmails
	{
		public const string Admin = "demo.admin@cinema-demo.test";

		public const string User = "demo.user@cinema-demo.test";

		public static bool IsDemoAdmin(string? email) =>
			string.Equals(email, Admin, StringComparison.OrdinalIgnoreCase);
	}
}
