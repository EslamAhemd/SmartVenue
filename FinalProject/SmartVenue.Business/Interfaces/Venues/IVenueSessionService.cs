using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using SmartVenue.Business.DTOs.Venue;

namespace SmartVenue.Business.Interfaces.Venues
{
    public interface IVenueSessionService
    {
        Task<VenueSessionDto> CreateVenueSessionAsync(CreateVenueSessionDto dto);
        Task<VenueSessionDto?> UpdateVenueSessionAsync(int sessionId, UpdateVenueSessionDto dto);
        Task<bool> DeleteVenueSessionAsync(int sessionId);
        Task<List<VenueSessionDto>> GetVenueSessionsAsync(int venueId);

        Task<List<SessionOccurrenceDto>> CreateSessionOccurrenceAsync(int sessionId, DateOnly startDate, DateOnly endDate);
        Task<List<SessionOccurrenceDto>> GetSessionOccurrencesAsync(int venueId, DateOnly date);
        Task<List<SessionOccurrenceDto>> GetUpcomingOccurrencesAsync(int venueId, int daysAhead = 7);
        Task<SessionOccurrenceDto?> GetSessionOccurrenceByIdAsync(int occurrenceId);

        Task<SessionTicketTypeDto> AddSessionTicketTypeAsync(CreateSessionTicketTypeDto dto);
        Task<SessionTicketTypeDto?> UpdateSessionTicketTypeAsync(int ticketTypeId, UpdateSessionTicketTypeDto dto);
        Task<List<SessionTicketTypeDto>> GetSessionTicketTypesAsync(int sessionId);
    }
}
