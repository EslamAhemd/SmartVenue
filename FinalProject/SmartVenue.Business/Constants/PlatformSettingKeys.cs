using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Constants
{
    public static class PlatformSettingKeys
    {
        /// <summary>Occupancy % at/above which a venue is "Crowded".</summary>
        public const string CrowdedThresholdPercent = "CrowdedThresholdPercent";
        /// <summary>Occupancy % at/above which a venue is "Full".</summary>
        public const string FullThresholdPercent = "FullThresholdPercent";
        public const string ReviewEditWindowDays = "ReviewEditWindowDays";
        public const string DefaultHoldMinutes = "DefaultHoldMinutes";
        public const string DefaultWaitingListOfferMinutes = "DefaultWaitingListOfferMinutes";
        public const string DefaultCommissionPercent = "DefaultCommissionPercent";
    }
}
