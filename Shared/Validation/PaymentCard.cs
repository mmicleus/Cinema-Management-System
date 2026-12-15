using System;
using System.Linq;

namespace BlazorCinemaMS.Shared.Validation
{
	/// <summary>
	/// Card rules shared by client and server. There is no payment processor, so the app never keeps a
	/// full card number or a CVV: only the masked number (last 4 digits) and the expiry date are stored.
	/// </summary>
	public static class PaymentCard
	{
		public const string MaskPrefix = "**** **** **** ";

		/// <summary>"4111 1111 1111 1234" -> "**** **** **** 1234". Idempotent; null/empty stays as is.</summary>
		public static string? Mask(string? cardNumber)
		{
			if (string.IsNullOrWhiteSpace(cardNumber)) return cardNumber;

			var kept = new string(cardNumber.Where(c => char.IsDigit(c) || c == '*').ToArray());
			var last4 = kept.Length >= 4 ? kept[^4..] : kept;

			return last4.All(char.IsDigit) && last4.Length == 4 ? MaskPrefix + last4 : string.Empty;
		}

		/// <summary>A card is valid through the end of its expiry month. Month "01"-"12", year "YY".</summary>
		public static bool IsExpired(string? expMonth, string? expYear, DateTime? today = null)
		{
			if (!int.TryParse(expMonth, out int month) || month < 1 || month > 12) return true;
			if (!int.TryParse(expYear, out int year) || year < 0 || year > 99) return true;

			var now = today ?? DateTime.Today;
			var firstDayAfterExpiry = new DateTime(2000 + year, month, 1).AddMonths(1);

			return now.Date >= firstDayAfterExpiry;
		}
	}
}
