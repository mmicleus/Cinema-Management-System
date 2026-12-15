
using BlazorCinemaMS.Shared.DTOs;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using MimeKit.Text;

namespace BlazorCinemaMS.Server.Services.EmailService
{
    public class EmailService:IEmailService
    {
        private readonly IConfiguration _config;
        private readonly ILogger<EmailService> _logger;

        public EmailService(IConfiguration config, ILogger<EmailService> logger)
        {
            _config = config;
            _logger = logger;
        }

        public async Task<bool> SendEmailAsync(EmailDTO request)
        {
            if (string.IsNullOrWhiteSpace(request.To) || !MailboxAddress.TryParse(request.To, out var to))
            {
                _logger.LogWarning("Confirmation email skipped: the recipient address is missing or invalid.");
                return false;
            }

            // .test can never receive mail (the demo accounts use it); sending would only bounce back to our inbox.
            if (to.Domain.EndsWith(".test", StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogInformation("Skipping email to a demo/test address.");
                return false;
            }

            // Settings come from user secrets / environment (App Settings on Azure), never appsettings.json.
            string? host = _config["EmailHost"];
            string? username = _config["EmailUsername"];
            string? password = _config["EmailPassword"];

            if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
            {
                _logger.LogWarning("Email isn't configured (EmailHost, EmailUsername, EmailPassword); skipping confirmation email.");
                return false;
            }

            if (!MailboxAddress.TryParse(username, out var from))
            {
                _logger.LogWarning("EmailUsername isn't a valid email address; skipping confirmation email.");
                return false;
            }

            var email = new MimeMessage();
            email.From.Add(from);
            email.To.Add(to);
            email.Subject = request.Subject;
            email.Body = new TextPart(TextFormat.Html) { Text = request.Body };

            try
            {
                //using MailKit.Net.Smtp instead of System.Net.Mail
                using var smtp = new SmtpClient();
                await smtp.ConnectAsync(host, 587, SecureSocketOptions.StartTls);
                await smtp.AuthenticateAsync(username, password);
                await smtp.SendAsync(email);
                await smtp.DisconnectAsync(true);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send the confirmation email.");
                return false;
            }
        }
    }
}
