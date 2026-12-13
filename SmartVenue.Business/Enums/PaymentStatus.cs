using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Enums
{
    public enum PaymentStatus
    {
        Pending = 0,
        Paid = 1,
        Failed = 2,
        Cancelled = 3,
        PartiallyRefunded = 4,
        Refunded = 5
    }
}
