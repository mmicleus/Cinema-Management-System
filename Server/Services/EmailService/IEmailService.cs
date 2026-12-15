using BlazorCinemaMS.Shared.DTOs;

namespace BlazorCinemaMS.Server.Services.EmailService
{
    public interface IEmailService
    {
        /// <summary>
        /// Sends the email. Returns false (and logs why) when email isn't configured,
        /// the recipient address is invalid, or the SMTP server fails; never throws.
        /// </summary>
        Task<bool> SendEmailAsync(EmailDTO request);
    }
}
