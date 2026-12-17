
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SmartVenue.Business.Common;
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
using SmartVenue.Business.Interfaces;

namespace SmartVenue.DataAccess.Context
{
    public class SmartVenueDbContext
        : IdentityDbContext<ApplicationUser, IdentityRole<int>, int>,
          IAppDbContext
    {
        private readonly ICurrentUserService? _currentUser;

        public SmartVenueDbContext(
            DbContextOptions<SmartVenueDbContext> options,
            ICurrentUserService? currentUser = null)
            : base(options)
        {
            _currentUser = currentUser;
        }

        public DbSet<ApplicationUser> ApplicationUsers => Set<ApplicationUser>();
        public DbSet<VenueJoinRequest> VenueJoinRequests => Set<VenueJoinRequest>();

        public DbSet<Venue> Venues => Set<Venue>();
        public DbSet<VenueImage> VenueImages => Set<VenueImage>();
        public DbSet<VenueOffering> VenueOfferings => Set<VenueOffering>();
        public DbSet<VenuePolicy> VenuePolicies => Set<VenuePolicy>();
        public DbSet<VenueSession> VenueSessions => Set<VenueSession>();
        public DbSet<SessionTicketType> SessionTicketTypes => Set<SessionTicketType>();
        public DbSet<SessionOccurrence> SessionOccurrences => Set<SessionOccurrence>();

        public DbSet<Booking> Bookings => Set<Booking>();
        public DbSet<BookingItem> BookingItems => Set<BookingItem>();
        public DbSet<BookingStatusHistory> BookingStatusHistories => Set<BookingStatusHistory>();

        public DbSet<QrTicket> QrTickets => Set<QrTicket>();
        public DbSet<Visit> Visits => Set<Visit>();
        public DbSet<OccupancyRecord> OccupancyRecords => Set<OccupancyRecord>();
        public DbSet<VenueEmployee> VenueEmployees => Set<VenueEmployee>();

        public DbSet<Notification> Notifications => Set<Notification>();
        public DbSet<NotificationDelivery> NotificationDeliveries => Set<NotificationDelivery>(); // V3

        // ---- V2 ----
        public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

        public DbSet<VenueOperatingHour> VenueOperatingHours => Set<VenueOperatingHour>();
        public DbSet<VenueExternalBookingLink> VenueExternalBookingLinks => Set<VenueExternalBookingLink>();
        public DbSet<VenuePartnership> VenuePartnerships => Set<VenuePartnership>();

        public DbSet<SubscriptionPlan> SubscriptionPlans => Set<SubscriptionPlan>();
        public DbSet<CustomerSubscription> CustomerSubscriptions => Set<CustomerSubscription>();
        public DbSet<PaymentTransaction> PaymentTransactions => Set<PaymentTransaction>();
        public DbSet<Refund> Refunds => Set<Refund>();
        public DbSet<PaymentWebhookEvent> PaymentWebhookEvents => Set<PaymentWebhookEvent>();

        public DbSet<OccupancyAdjustment> OccupancyAdjustments => Set<OccupancyAdjustment>();

        public DbSet<WaitingListEntry> WaitingListEntries => Set<WaitingListEntry>();
        public DbSet<Review> Reviews => Set<Review>();
        public DbSet<ReviewReport> ReviewReports => Set<ReviewReport>();
        public DbSet<SupportTicket> SupportTickets => Set<SupportTicket>();
        public DbSet<SupportMessage> SupportMessages => Set<SupportMessage>();
        public DbSet<SupportAttachment> SupportAttachments => Set<SupportAttachment>();
        public DbSet<SupportContactChannel> SupportContactChannels => Set<SupportContactChannel>();

        public DbSet<PlatformSetting> PlatformSettings => Set<PlatformSetting>();

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            builder.ApplyConfigurationsFromAssembly(
                typeof(SmartVenueDbContext).Assembly);

            // Rule from the plan: every FK uses Restrict delete behaviour.
            // Identity own tables (UserRoles, UserClaims...) keep their defaults.
            foreach (var fk in builder.Model.GetEntityTypes()
                .Where(t => t.ClrType.Namespace != null &&
                            t.ClrType.Namespace.StartsWith("SmartVenue.Business.Entities"))
                .SelectMany(t => t.GetForeignKeys()))
            {
                fk.DeleteBehavior = DeleteBehavior.Restrict;
            }
        }

        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            ApplyAuditInfo();
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }

        public override Task<int> SaveChangesAsync(
            bool acceptAllChangesOnSuccess,
            CancellationToken cancellationToken = default)
        {
            ApplyAuditInfo();

            return base.SaveChangesAsync(
                acceptAllChangesOnSuccess,
                cancellationToken);
        }

        private void ApplyAuditInfo()
        {
            // AuditLog is append-only: refuse any update or delete issued through the change tracker.
            if (ChangeTracker.Entries<AuditLog>().Any(e =>
                    e.State == EntityState.Modified || e.State == EntityState.Deleted))
                throw new InvalidOperationException("AuditLog is append-only and cannot be modified or deleted.");

            var now = DateTime.UtcNow;
            var userId = _currentUser?.UserId;

            foreach (var entry in ChangeTracker.Entries<IAuditableEntity>())
            {
                if (entry.State == EntityState.Added)
                {
                    entry.Entity.CreatedAt = now;
                    entry.Entity.CreatedBy = userId;
                }
                else if (entry.State == EntityState.Modified)
                {
                    entry.Property(e => e.CreatedAt).IsModified = false;
                    entry.Property(e => e.CreatedBy).IsModified = false;

                    entry.Entity.UpdatedAt = now;
                    entry.Entity.UpdatedBy = userId;
                }
            }
        }
    }
}
