using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Infrastructure;
using SmartVenue.Business.Entities.Administration;
using SmartVenue.Business.Entities.BookingEntities;
using SmartVenue.Business.Entities.Identity;
using SmartVenue.Business.Entities.Notifications;
using SmartVenue.Business.Entities.Payments;
using SmartVenue.Business.Entities.Reviews;
using SmartVenue.Business.Entities.Subscriptions;
using SmartVenue.Business.Entities.Support;
using SmartVenue.Business.Entities.Ticketing;
using SmartVenue.Business.Entities.Venues;
using SmartVenue.Business.Entities.WaitingList;
using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Interfaces
{
    public interface IAppDbContext
    {
        DatabaseFacade Database { get; }
        ChangeTracker ChangeTracker { get; }

        DbSet<ApplicationUser> ApplicationUsers { get; }
        DbSet<VenueJoinRequest> VenueJoinRequests { get; }

        DbSet<Venue> Venues { get; }
        DbSet<VenueImage> VenueImages { get; }
        DbSet<VenueOffering> VenueOfferings { get; }
        DbSet<VenuePolicy> VenuePolicies { get; }
        DbSet<VenueSession> VenueSessions { get; }
        DbSet<SessionTicketType> SessionTicketTypes { get; }
        DbSet<SessionOccurrence> SessionOccurrences { get; }

        DbSet<SmartVenue.Business.Entities.BookingEntities.Booking> Bookings { get; }
        DbSet<BookingItem> BookingItems { get; }
        DbSet<BookingStatusHistory> BookingStatusHistories { get; }

        DbSet<QrTicket> QrTickets { get; }
        DbSet<Visit> Visits { get; }
        DbSet<OccupancyRecord> OccupancyRecords { get; }
        DbSet<VenueEmployee> VenueEmployees { get; }

        DbSet<Notification> Notifications { get; }
        DbSet<NotificationDelivery> NotificationDeliveries { get; }  // V3
        // ---- V2 ----
        DbSet<VenueOperatingHour> VenueOperatingHours { get; }
        DbSet<VenueExternalBookingLink> VenueExternalBookingLinks { get; }
        DbSet<VenuePartnership> VenuePartnerships { get; }

        DbSet<SubscriptionPlan> SubscriptionPlans { get; }
        DbSet<CustomerSubscription> CustomerSubscriptions { get; }
        DbSet<PaymentTransaction> PaymentTransactions { get; }
        DbSet<Refund> Refunds { get; }
        DbSet<PaymentWebhookEvent> PaymentWebhookEvents { get; }

        DbSet<OccupancyAdjustment> OccupancyAdjustments { get; }

        DbSet<WaitingListEntry> WaitingListEntries { get; }
        DbSet<Review> Reviews { get; }
        DbSet<ReviewReport> ReviewReports { get; }
        DbSet<SupportTicket> SupportTickets { get; }
        DbSet<SupportMessage> SupportMessages { get; }
        DbSet<SupportAttachment> SupportAttachments { get; }
        DbSet<SupportContactChannel> SupportContactChannels { get; }

        DbSet<AuditLog> AuditLogs { get; }
        DbSet<PlatformSetting> PlatformSettings { get; }

        Task<int> SaveChangesAsync(
            CancellationToken cancellationToken = default);
    }
}
