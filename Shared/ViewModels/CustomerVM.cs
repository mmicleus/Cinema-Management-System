using BlazorCinemaMS.Shared.DTOs;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BlazorCinemaMS.Shared.ViewModels
{
	public class CustomerVM
	{
		//	public int Id { get; set; }

		[Required(ErrorMessage = "First Name Required")]
		public string FirstName { get; set; }

		[Required(ErrorMessage = "Last Name Required")]
		public string LastName { get; set; }



		[Required(ErrorMessage="Email Required")]
		[EmailAddress(ErrorMessage="Invalid Email Format")]
		public string Email { get; set; }

		[Phone(ErrorMessage="Invalid Phone Number")]
		public string Phone { get; set; }

        [Required(ErrorMessage = "Address Required")]
        public string Address { get; set; }

        //public CreditCardDetailsVM CreditCardDetails { get; set; }





        //------------------- Credit Card Details ------------------------

        [Required(ErrorMessage = "Name on card Required")]
        public string NameOnCard { get; set; }

        [Required(ErrorMessage = "Credit Card Number Required")]
        //	[CreditCard(ErrorMessage="Invalid Card Number")]
        [RegularExpression(@"^\d{4} \d{4} \d{4} \d{4}$", ErrorMessage = "Invalid Card Number")]
        public string CardNumber { get; set; }

        [Required(ErrorMessage = "Expiry Month Required")]
        [RegularExpression(@"(^0[1-9]$)|(^1[0-2]$)", ErrorMessage = "Invalid Month")]
        //[CreditCard(ErrorMessage = "Invalid Card Number")]
        public string ExpMonth { get; set; }

        [Required(ErrorMessage = "Expiry Year Required")]
        [RegularExpression(@"^\d{2}$", ErrorMessage = "Invalid Year")]
        //[CreditCard(ErrorMessage = "Invalid Card Number")]
        public string ExpYear { get; set; }

        // Checked in the form only: never sent to the server or stored.
        [Required(ErrorMessage = "CVV Required")]
        [RegularExpression(@"^\d{3}$", ErrorMessage = "Invalid CVV")]
        //[CreditCard(ErrorMessage = "Invalid Card Number")]
        public string CVV { get; set; }



    }
}
