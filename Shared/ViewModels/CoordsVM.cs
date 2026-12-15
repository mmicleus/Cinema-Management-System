using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BlazorCinemaMS.Shared.ViewModels
{
	public class CoordsVM
	{
		// double bounds (-90.0, not -90): the int overload converts the value to Int32 first, which
		// crashes on very large input and rounds e.g. 90.4 down to 90 so it passes.
		[Required(ErrorMessage = "Latitude Required"), Range(-90.0, 90.0, ErrorMessage = "Latitudes range from -90 to 90")]
		public double Lat { get; set; }

		[Required(ErrorMessage = "Longitude Required"), Range(-180.0, 180.0, ErrorMessage = "Longitudes range from -180 to 180")]
		public double Lng { get; set; }
	}
}
