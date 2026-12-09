using System;
using System.Collections.Generic;
using System.Text;


namespace SmartVenue.Business.Enums
{
    public enum NotificationType
    {
        General = 0,
        BookingConfirmed = 1,
        BookingCancelled = 2,
        WaitingListOffer = 3,   // V2
        PaymentConfirmed = 4,   // V2
        SupportReply = 5,       // V2
        RefundSucceeded = 6,    // V3
        RefundFailed = 7,       // V3
        PaymentFailed = 8       // V3
    }
}
