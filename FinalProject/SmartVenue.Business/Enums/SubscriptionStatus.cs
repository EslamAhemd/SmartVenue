using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Enums
{
    public enum SubscriptionStatus
    {
        PendingPayment = 0,
        Active = 1,
        Expired = 2,
        Exhausted = 3,
        Cancelled = 4
    }
}
