using CinemaMS.Data;
using CinemaMS.Models;
using Microsoft.AspNetCore.Identity;

namespace CinemaMS.Helper
{
    /// <summary>
    /// Demo mode (DEMO_MODE=true): two accounts that visitors can sign into from the login page
    /// without a password. Their passwords are random and never shown; the server issues tokens
    /// for them directly, and only while demo mode is on.
    /// </summary>
    public static class DemoAccounts
    {
        private sealed record DemoAccount(string Role, string Username, string Email, string Address, string Phone);

        private static readonly DemoAccount[] Accounts =
        {
            new(UserRoles.User, "demo-user", "demo.user@cinema-demo.test", "12 Demo Street, Springfield", "+1 555 0100"),
            new(UserRoles.Admin, "demo-admin", "demo.admin@cinema-demo.test", "1 Admin Avenue, Springfield", "+1 555 0199")
        };

        public static bool IsEnabled(IConfiguration config) =>
            string.Equals(config["DEMO_MODE"], "true", StringComparison.OrdinalIgnoreCase);

        /// <summary>Creates any missing demo account and makes sure each has its role.</summary>
        public static async Task EnsureAccountsAsync(UserManager<AppUser> userManager)
        {
            foreach (var account in Accounts)
            {
                var user = await userManager.FindByEmailAsync(account.Email);
                if (user is null)
                {
                    user = new AppUser
                    {
                        UserName = account.Username,
                        Email = account.Email,
                        EmailConfirmed = true,
                        Address = account.Address,
                        PhoneNumber = account.Phone,
                        NameOnCard = "",
                        CardNumber = "",
                        ExpMonth = "",
                        ExpYear = "",
                        CVV = ""
                    };

                    // Random password nobody knows: demo accounts are only reachable through the demo login.
                    var password = Guid.NewGuid().ToString("N") + "Aa1!";
                    ThrowIfFailed(await userManager.CreateAsync(user, password), $"create the demo account '{account.Username}'");
                }

                if (!await userManager.IsInRoleAsync(user, account.Role))
                {
                    ThrowIfFailed(await userManager.AddToRoleAsync(user, account.Role),
                        $"give the demo account '{account.Username}' the '{account.Role}' role");
                }
            }
        }

        /// <summary>Returns the demo account for "user" or "admin", or null for any other role or if it doesn't exist.</summary>
        public static async Task<AppUser?> FindAsync(UserManager<AppUser> userManager, string role)
        {
            var account = Accounts.FirstOrDefault(a => string.Equals(a.Role, role, StringComparison.OrdinalIgnoreCase));
            return account is null ? null : await userManager.FindByEmailAsync(account.Email);
        }

        private static void ThrowIfFailed(IdentityResult result, string action)
        {
            if (!result.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Could not {action}: {string.Join(", ", result.Errors.Select(error => error.Description))}");
            }
        }
    }
}
