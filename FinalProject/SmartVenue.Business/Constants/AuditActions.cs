using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Constants
{
    public static class AuditActions
    {
        public const string JoinRequestApproved = "JoinRequest.Approved";
        public const string JoinRequestRejected = "JoinRequest.Rejected";

        public const string UserStatusChanged = "User.StatusChanged";
        public const string UserRoleChanged = "User.RoleChanged";
        public const string UserProfileUpdated = "User.ProfileUpdated";

        public const string VenueUpdated = "Venue.Updated";
        public const string VenueCapacityChanged = "Venue.CapacityChanged";
        public const string VenuePolicyUpdated = "Venue.PolicyUpdated";
        public const string VenuePricesChanged = "Venue.PricesChanged";

        public const string PartnershipStatusChanged = "Partnership.StatusChanged";
        public const string PartnershipCommissionChanged = "Partnership.CommissionChanged";

        public const string CashPaymentConfirmed = "Payment.CashConfirmed";
        public const string OnlinePaymentConfirmed = "Payment.OnlineConfirmed";
        public const string RefundRequested = "Refund.Requested";
        public const string RefundProcessed = "Refund.Processed";
        public const string RefundRetried = "Refund.Retried";
        public const string PaymentWebhookRejected = "Payment.WebhookRejected";

        public const string ManualCheckIn = "Visit.ManualCheckIn";
        public const string WalkInRegistered = "Visit.WalkInRegistered";
        public const string OccupancyAdjusted = "Occupancy.Adjusted";

        public const string BookingCancelledByStaff = "Booking.CancelledByStaff";
        public const string SubscriptionCancelledByStaff = "Subscription.CancelledByStaff";

        public const string ReviewHidden = "Review.Hidden";
        public const string ReviewRemoved = "Review.Removed";
        public const string ReviewReportResolved = "ReviewReport.Resolved";

        public const string PlatformSettingUpdated = "PlatformSetting.Updated";
    }

}
