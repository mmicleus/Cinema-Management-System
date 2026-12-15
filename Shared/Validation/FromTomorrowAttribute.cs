using System;
using System.ComponentModel.DataAnnotations;

namespace BlazorCinemaMS.Shared.Validation
{
	/// <summary>Valid only for dates from tomorrow onwards (today and past dates fail).</summary>
	[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
	public class FromTomorrowAttribute : ValidationAttribute
	{
		public FromTomorrowAttribute()
			: base("The date must be tomorrow or later.") { }

		public override bool IsValid(object? value) =>
			value is DateTime date && date.Date >= DateTime.Today.AddDays(1);
	}
}
