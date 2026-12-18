
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;

using SmartVenue.Business.DTOs.Ticketing;
using SmartVenue.Business.Entities.Ticketing;
using SmartVenue.Business.Enums;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Constants;
using SmartVenue.Business.Interfaces.QrTickets;
using SmartVenue.Business.Interfaces.Venues;

namespace SmartVenue.Business.Services.QrTickets
{
    public class QrTicketService : IQrTicketService
    {
        private readonly IAppDbContext _context;
        private readonly ICurrentUserService _currentUser;
        private readonly IVenueEmployeeService _employees;

        public QrTicketService(
            IAppDbContext context,
            ICurrentUserService currentUser,
            IVenueEmployeeService employees)
        {
            _context = context;
            _currentUser = currentUser;
            _employees = employees;
        }

        // Generate Booking / Walk-In QR Ticket
        public async Task<QrTicketDto> GenerateQrTicketAsync(
            GenerateQrTicketDto dto)
        {
            var userId = _currentUser.UserId;

            if (userId == null)
                throw new UnauthorizedAccessException(
                    "You must be logged in.");

            if (!dto.BookingId.HasValue ||
                dto.CustomerSubscriptionId.HasValue)
            {
                throw new ArgumentException(
                    "A valid BookingId is required. " +
                    "Use GenerateQrTicketForSubscriptionAsync for subscriptions.");
            }

            var booking = await _context.Bookings
                .FirstOrDefaultAsync(b => b.Id == dto.BookingId.Value);

            if (booking == null)
                throw new Exception("Booking not found.");

            // Check booking ownership and permissions.
            if (booking.Source == BookingSource.Online)
            {
                if (booking.CustomerId != userId.Value)
                    throw new UnauthorizedAccessException(
                        "You are not allowed to access this booking.");
            }
            else if (booking.Source == BookingSource.WalkIn)
            {
                var hasPermission = await CanManageWalkInTicketAsync(
                    userId.Value,
                    booking.VenueId);

                if (!hasPermission)
                    throw new UnauthorizedAccessException(
                        "You are not allowed to generate a QR ticket for this Walk-In booking.");
            }
            else
            {
                throw new InvalidOperationException(
                    "Invalid booking source.");
            }

            if (booking.Status != BookingStatus.Confirmed)
                throw new InvalidOperationException(
                    "QR Ticket can only be generated for confirmed bookings.");

            // Only the hash is stored, so a ticket created during payment confirmation was never
            // shown to anyone. Asking again issues a new code and invalidates the previous one.
            var activeTicket = await _context.QrTickets
                .FirstOrDefaultAsync(t => t.BookingId == booking.Id && t.Status == TicketStatus.Active);

            if (activeTicket != null)
            {
                var newToken = GenerateSecureToken();
                activeTicket.TicketCodeHash = GenerateTokenHash(newToken);
                activeTicket.UpdatedAt = DateTime.UtcNow;
                activeTicket.UpdatedBy = userId;
                await _context.SaveChangesAsync();

                return new QrTicketDto
                {
                    Id = activeTicket.Id,
                    BookingId = activeTicket.BookingId,
                    Token = newToken,
                    Status = activeTicket.Status.ToString(),
                    IssuedAt = activeTicket.IssuedAt,
                    ExpiresAt = activeTicket.ExpiresAt
                };
            }

            return await IssueBookingTicketAsync(
                booking.Id, booking.VenueId, booking.Source, userId.Value);
        }

        // Generate the QR for an online booking that has just been paid.
        // Called by PaymentService INSIDE the payment transaction (Booking -> Access contract).
        // gatewayConfirmed: true only when PaymentService has verified the gateway signature.
        // The webhook has no logged-in user, so the user checks below cannot apply to it.
        public async Task<QrTicketDto> GenerateQrTicketForPaymentAsync(int bookingId, bool gatewayConfirmed = false)
        {
            var userId = _currentUser.UserId;

            if (userId == null && !gatewayConfirmed)
                throw new UnauthorizedAccessException(
                    "You must be logged in.");

            var booking = await _context.Bookings
                .FirstOrDefaultAsync(b => b.Id == bookingId);

            if (booking == null)
                throw new InvalidOperationException("Booking not found.");

            if (booking.Source != BookingSource.Online)
                throw new InvalidOperationException(
                    "Walk-In tickets are issued by the Walk-In flow.");

            if (booking.Status != BookingStatus.Confirmed)
                throw new InvalidOperationException(
                    "QR Ticket can only be generated for confirmed bookings.");

            // The customer who paid, or whoever confirmed the cash (owner / employee / admin).
            var allowed =
                gatewayConfirmed ||
                booking.CustomerId == userId!.Value ||
                _currentUser.IsInRole(AppRoles.PlatformAdmin) ||
                await _employees.HasPermissionAsync(
                    userId!.Value, booking.VenueId, "CanConfirmCashPayments");

            if (!allowed)
                throw new UnauthorizedAccessException(
                    "You are not allowed to generate a QR ticket for this booking.");

            return await IssueBookingTicketAsync(
                booking.Id, booking.VenueId, booking.Source, userId ?? booking.CustomerId);
        }

        private async Task<QrTicketDto> IssueBookingTicketAsync(
            int bookingId,
            int venueId,
            BookingSource source,
            int? userId)
        {
            var existingTicket = await _context.QrTickets
                .AnyAsync(t => t.BookingId == bookingId);

            if (existingTicket)
                throw new InvalidOperationException(
                    "A QR Ticket already exists for this booking.");

            var now = DateTime.UtcNow;
            var token = GenerateSecureToken();

            var ticket = new QrTicket
            {
                BookingId = bookingId,
                VenueId = venueId,
                TicketType = source == BookingSource.WalkIn
                    ? TicketType.WalkIn
                    : TicketType.Booking,
                TicketCodeHash = GenerateTokenHash(token),
                Status = TicketStatus.Active,
                IssuedAt = now,
                CreatedAt = now,
                CreatedBy = userId
            };

            await _context.QrTickets.AddAsync(ticket);
            await _context.SaveChangesAsync();

            return new QrTicketDto
            {
                Id = ticket.Id,
                BookingId = ticket.BookingId,
                Token = token,
                Status = ticket.Status.ToString(),
                IssuedAt = ticket.IssuedAt,
                ExpiresAt = ticket.ExpiresAt
            };
        }

        // Generate Subscription QR Ticket
        public async Task<QrTicketDto> GenerateQrTicketForSubscriptionAsync(
            int subscriptionId)
        {
            var userId = _currentUser.UserId;

            if (userId == null)
                throw new UnauthorizedAccessException(
                    "You must be logged in.");

            if (subscriptionId <= 0)
                throw new ArgumentException(
                    "Invalid subscription ID.");

            var subscription = await _context.CustomerSubscriptions
                .FirstOrDefaultAsync(s => s.Id == subscriptionId);

            if (subscription == null)
                throw new Exception("Subscription not found.");

            // Only the subscription owner can generate its QR.
            if (subscription.CustomerId != userId.Value)
                throw new UnauthorizedAccessException(
                    "You are not allowed to access this subscription.");

            var now = DateTime.UtcNow;

            // Validate subscription status.
            if (subscription.Status != SubscriptionStatus.Active)
                throw new InvalidOperationException(
                    "QR Ticket can only be generated for active subscriptions.");

            // Validate subscription start date.
            if (!subscription.StartsAt.HasValue ||
                subscription.StartsAt.Value > now)
            {
                throw new InvalidOperationException(
                    "Subscription has not started yet.");
            }

            // Validate subscription expiry date.
            if (subscription.ExpiresAt.HasValue &&
                subscription.ExpiresAt.Value <= now)
            {
                throw new InvalidOperationException(
                    "Subscription has expired.");
            }

            // Validate remaining uses.
            if (subscription.RemainingUses.HasValue &&
                subscription.RemainingUses.Value <= 0)
            {
                throw new InvalidOperationException(
                    "Subscription has no remaining uses.");
            }

            var token = GenerateSecureToken();
            var existingTicket = await _context.QrTickets
                .FirstOrDefaultAsync(t =>
                    t.CustomerSubscriptionId == subscriptionId);

            // The raw token is intentionally never stored. Reissue by replacing its hash,
            // so the previous QR immediately stops working while the one-to-one ticket row remains.
            if (existingTicket != null)
            {
                existingTicket.TicketCodeHash = GenerateTokenHash(token);
                existingTicket.Status = TicketStatus.Active;
                existingTicket.IssuedAt = now;
                existingTicket.ExpiresAt = subscription.ExpiresAt;
                existingTicket.UpdatedAt = now;
                existingTicket.UpdatedBy = userId;

                await _context.SaveChangesAsync();

                return new QrTicketDto
                {
                    Id = existingTicket.Id,
                    CustomerSubscriptionId = existingTicket.CustomerSubscriptionId,
                    Token = token,
                    Status = existingTicket.Status.ToString(),
                    IssuedAt = existingTicket.IssuedAt,
                    ExpiresAt = existingTicket.ExpiresAt
                };
            }

            var ticket = new QrTicket
            {
                CustomerSubscriptionId = subscription.Id,
                VenueId = subscription.VenueId,
                TicketType = TicketType.Subscription,
                TicketCodeHash = GenerateTokenHash(token),
                Status = TicketStatus.Active,
                IssuedAt = now,
                ExpiresAt = subscription.ExpiresAt,
                CreatedAt = now,
                CreatedBy = userId
            };

            await _context.QrTickets.AddAsync(ticket);
            await _context.SaveChangesAsync();

            return new QrTicketDto
            {
                Id = ticket.Id,
                CustomerSubscriptionId = ticket.CustomerSubscriptionId,
                Token = token,
                Status = ticket.Status.ToString(),
                IssuedAt = ticket.IssuedAt,
                ExpiresAt = ticket.ExpiresAt
            };
        }

        // Validate QR Ticket
        public async Task<bool> ValidateQrTicketAsync(
            ValidateQrTicketDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Token))
                return false;

            var tokenHash = GenerateTokenHash(dto.Token);

            var ticket = await _context.QrTickets
                .Include(t => t.CustomerSubscription)
                .FirstOrDefaultAsync(t =>
                    t.TicketCodeHash == tokenHash);

            if (ticket == null)
                return false;

            if (ticket.Status != TicketStatus.Active)
                return false;

            var now = DateTime.UtcNow;

            if (ticket.ExpiresAt.HasValue &&
                ticket.ExpiresAt.Value <= now)
            {
                return false;
            }

            // Validate subscription ticket.
            if (ticket.TicketType == TicketType.Subscription)
            {
                var subscription = ticket.CustomerSubscription;

                if (subscription == null)
                    return false;

                if (subscription.Status != SubscriptionStatus.Active)
                    return false;

                if (!subscription.StartsAt.HasValue ||
                    subscription.StartsAt.Value > now)
                {
                    return false;
                }

                if (subscription.ExpiresAt.HasValue &&
                    subscription.ExpiresAt.Value <= now)
                {
                    return false;
                }

                if (subscription.RemainingUses.HasValue &&
                    subscription.RemainingUses.Value <= 0)
                {
                    return false;
                }
            }
            return false;

            // Validate subscription ticket.
            if (ticket.TicketType == TicketType.Subscription)
            {
                var subscription = ticket.CustomerSubscription;

                if (subscription == null)
                    return false;

                if (subscription.Status != SubscriptionStatus.Active)
                    return false;

                if (!subscription.StartsAt.HasValue ||
                    subscription.StartsAt.Value > now)
                {
                    return false;
                }

                if (subscription.ExpiresAt.HasValue &&
                    subscription.ExpiresAt.Value <= now)
                {
                    return false;
                }

                if (subscription.RemainingUses.HasValue &&
                    subscription.RemainingUses.Value <= 0)
                {
                    return false;
                }
            }

            return true;
        }

        // Get QR Ticket
        public async Task<QrTicketDto?> GetQrTicketByIdAsync(
            int ticketId)
        {
            var userId = _currentUser.UserId;

            if (userId == null)
                throw new UnauthorizedAccessException(
                    "You must be logged in.");

            var ticket = await _context.QrTickets
                .Include(t => t.Booking)
                .Include(t => t.CustomerSubscription)
                .FirstOrDefaultAsync(t => t.Id == ticketId);

            if (ticket == null)
                return null;

            // Booking / Walk-In ticket.
            if (ticket.BookingId.HasValue &&
                ticket.Booking != null &&
                !ticket.CustomerSubscriptionId.HasValue)
            {
                var booking = ticket.Booking;

                if (booking.Source == BookingSource.Online)
                {
                    if (booking.CustomerId != userId.Value)
                        throw new UnauthorizedAccessException(
                            "You are not allowed to access this ticket.");
                }
                else if (booking.Source == BookingSource.WalkIn)
                {
                    var hasPermission = await CanManageWalkInTicketAsync(
                        userId.Value,
                        booking.VenueId);

                    if (!hasPermission)
                        throw new UnauthorizedAccessException(
                            "You are not allowed to access this Walk-In ticket.");
                }
                else
                {
                    throw new InvalidOperationException(
                        "Invalid booking source.");
                }
            }
            // Subscription ticket.
            else if (ticket.CustomerSubscriptionId.HasValue &&
                     ticket.CustomerSubscription != null &&
                     !ticket.BookingId.HasValue)
            {
                if (ticket.CustomerSubscription.CustomerId != userId.Value)
                    throw new UnauthorizedAccessException(
                        "You are not allowed to access this subscription ticket.");
            }
            else
            {
                throw new InvalidOperationException(
                    "Invalid QR ticket source.");
            }

            return new QrTicketDto
            {
                Id = ticket.Id,
                BookingId = ticket.BookingId,
                CustomerSubscriptionId = ticket.CustomerSubscriptionId,
                Token = string.Empty,
                Status = ticket.Status.ToString(),
                IssuedAt = ticket.IssuedAt,
                ExpiresAt = ticket.ExpiresAt
            };
        }

        // Revoke QR Ticket
        public async Task<bool> RevokeQrTicketAsync(int ticketId)
        {
            var userId = _currentUser.UserId;

            if (userId == null)
                throw new UnauthorizedAccessException(
                    "You must be logged in.");

            var ticket = await _context.QrTickets
                .Include(t => t.Booking)
                .Include(t => t.CustomerSubscription)
                .FirstOrDefaultAsync(t => t.Id == ticketId);

            if (ticket == null)
                return false;

            // Booking / Walk-In ticket.
            if (ticket.BookingId.HasValue &&
                ticket.Booking != null &&
                !ticket.CustomerSubscriptionId.HasValue)
            {
                var booking = ticket.Booking;

                if (booking.Source == BookingSource.Online)
                {
                    if (booking.CustomerId != userId.Value)
                        throw new UnauthorizedAccessException(
                            "You are not allowed to revoke this ticket.");
                }
                else if (booking.Source == BookingSource.WalkIn)
                {
                    var hasPermission = await CanManageWalkInTicketAsync(
                        userId.Value,
                        booking.VenueId);

                    if (!hasPermission)
                        throw new UnauthorizedAccessException(
                            "You are not allowed to revoke this Walk-In ticket.");
                }
                else
                {
                    throw new InvalidOperationException(
                        "Invalid booking source.");
                }
            }
            // Subscription ticket.
            else if (ticket.CustomerSubscriptionId.HasValue &&
                     ticket.CustomerSubscription != null &&
                     !ticket.BookingId.HasValue)
            {
                if (ticket.CustomerSubscription.CustomerId != userId.Value)
                    throw new UnauthorizedAccessException(
                        "You are not allowed to revoke this subscription ticket.");
            }
            else
            {
                throw new InvalidOperationException(
                    "Invalid QR ticket source.");
            }

            if (ticket.Status != TicketStatus.Active)
                return false;

            ticket.Status = TicketStatus.Revoked;
            ticket.UpdatedAt = DateTime.UtcNow;
            ticket.UpdatedBy = userId;

            await _context.SaveChangesAsync();

            return true;
        }

        // Check whether current user is venue owner or authorized employee.
        private async Task<bool> CanManageWalkInTicketAsync(
            int userId,
            int venueId)
        {
            var venue = await _context.Venues
                .AsNoTracking()
                .FirstOrDefaultAsync(v => v.Id == venueId);

            if (venue == null)
                return false;

            if (venue.OwnerId == userId)
                return true;

            return await _context.VenueEmployees
                .AsNoTracking()
                .AnyAsync(e =>
                    e.UserId == userId &&
                    e.VenueId == venueId &&
                    e.IsActive &&
                    e.CanRegisterWalkIn);
        }

        // Generate secure random token.
        private static string GenerateSecureToken()
        {
            var tokenBytes = RandomNumberGenerator.GetBytes(32);

            return Convert.ToBase64String(tokenBytes)
                .Replace("+", "-")
                .Replace("/", "_")
                .TrimEnd('=');
        }
        // Hash QR Token.
        // Hash QR Token
        private static string GenerateTokenHash(string token)
        {
            var bytes = Encoding.UTF8.GetBytes(token);
            var hash = SHA256.HashData(bytes);

            return Convert.ToHexString(hash);
        }
    }
}
