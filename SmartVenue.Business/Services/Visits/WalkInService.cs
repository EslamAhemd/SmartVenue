using SmartVenue.Business.Common;
using SmartVenue.Business.Constants;
using SmartVenue.Business.DTOs.Administration;
using SmartVenue.Business.DTOs.Booking;
using SmartVenue.Business.DTOs.Payments;
using SmartVenue.Business.DTOs.Ticketing;
using SmartVenue.Business.DTOs.WalkIn;
using SmartVenue.Business.Enums;
using SmartVenue.Business.Interfaces;
using SmartVenue.Business.Interfaces.Administration;
using SmartVenue.Business.Interfaces.Booking;
using SmartVenue.Business.Interfaces.Payments;
using SmartVenue.Business.Interfaces.QrTickets;
using SmartVenue.Business.Interfaces.Venues;
using SmartVenue.Business.Interfaces.Visits;

namespace SmartVenue.Business.Services.Visits
{
    public class WalkInService : IWalkInService
    {
        private readonly ICurrentUserService _currentUser;
        private readonly IBookingService _bookingService;
        private readonly IPaymentService _paymentService;
        private readonly IQrTicketService _qrTicketService;
        private readonly IVisitService _visitService;
        private readonly IVenueSessionService _sessionService;
        private readonly IAuditService _audit;

        public WalkInService(
            ICurrentUserService currentUser,
            IBookingService bookingService,
            IPaymentService paymentService,
            IQrTicketService qrTicketService,
            IVisitService visitService,
            IVenueSessionService sessionService,
            IAuditService audit)
        {
            _currentUser = currentUser;
            _bookingService = bookingService;
            _paymentService = paymentService;
            _qrTicketService = qrTicketService;
            _visitService = visitService;
            _sessionService = sessionService;
            _audit = audit;
        }

        public async Task<QrTicketDto> RegisterWalkInAsync(CreateWalkInDto dto)
        {
            var userId = _currentUser.UserId;

            if (userId == null)
                throw new UnauthorizedAccessException("You must be logged in.");

            if (dto == null || dto.Items == null || dto.Items.Count == 0)
                throw new InvalidOperationException("Booking items are required.");

            if (string.IsNullOrWhiteSpace(dto.WalkInName))
                throw new InvalidOperationException("Guest name is required.");

            if (dto.VenueId <= 0 || dto.VenueOfferingId <= 0 || dto.SessionOccurrenceId <= 0)
                throw new InvalidOperationException("Invalid venue or session information.");

            // The guest enters right now, so the session must be running now
            // (checked up front, before any money is recorded).
            var occurrence = await _sessionService.GetSessionOccurrenceByIdAsync(dto.SessionOccurrenceId);

            if (occurrence == null || occurrence.VenueId != dto.VenueId)
                throw new InvalidOperationException("Session occurrence not found.");

            var now = VenueClock.Now;

            if (now < occurrence.StartAt || now >= occurrence.EndAt)
                throw new InvalidOperationException(
                    "A Walk-In guest can only be registered for the session that is running now.");

            // 1) Booking through the normal capacity protection (permission is checked inside the booking service).
            var booking = await _bookingService.CreateBookingAsync(
                0,
                new CreateBookingDto
                {
                    VenueId = dto.VenueId,
                    VenueOfferingId = dto.VenueOfferingId,
                    SessionOccurrenceId = dto.SessionOccurrenceId,
                    Items = dto.Items,
                    Source = BookingSource.WalkIn,
                    WalkInName = dto.WalkInName,
                    WalkInPhone = dto.WalkInPhone
                });

            // 2) + 3) Cash payment recorded and confirmed (only when there is something to pay).
            if (string.Equals(booking.Status, nameof(BookingStatus.Pending), StringComparison.OrdinalIgnoreCase))
            {
                var payment = await _paymentService.CreatePaymentAsync(
                    userId.Value,
                    new CreatePaymentDto
                    {
                        BookingId = booking.BookingId,
                        Method = PaymentMethod.Cash
                    });

                if (!await _paymentService.ConfirmPaymentAsync(payment.Id))
                    throw new InvalidOperationException(
                        "The cash payment could not be confirmed. The held seats are released automatically.");
            }

            // 4) Instant ticket
            var ticket = await _qrTicketService.GenerateQrTicketAsync(
                new GenerateQrTicketDto { BookingId = booking.BookingId });

            // 5) Check-in on the same screen
            var visit = await _visitService.CheckInAsync(
                new CheckInDto
                {
                    Token = ticket.Token,
                    EntryMethod = EntryMethod.WalkIn
                });

            await _audit.CreateAuditLogAsync(new CreateAuditLogDto
            {
                Action = AuditActions.WalkInRegistered,
                EntityType = "Booking",
                EntityId = booking.BookingId.ToString(),
                VenueId = dto.VenueId,
                NewValues = new
                {
                    booking.BookingCode,
                    dto.WalkInName,
                    booking.TotalPeople,
                    booking.TotalAmount,
                    VisitId = visit.Id
                },
                ActorUserId = userId.Value
            });

            return ticket;
        }
    }
}
