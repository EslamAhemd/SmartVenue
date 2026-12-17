using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Constants
{
    public static class AppRoles
    {
        public const string Customer = "Customer";
        public const string VenueOwner = "VenueOwner";
        public const string VenueEmployee = "VenueEmployee";
        public const string PlatformAdmin = "PlatformAdmin";

        public static readonly string[] All =
        {
            Customer, VenueOwner, VenueEmployee, PlatformAdmin
        };
    }
}
