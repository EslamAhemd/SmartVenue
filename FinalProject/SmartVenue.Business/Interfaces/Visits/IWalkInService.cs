using SmartVenue.Business.DTOs.Ticketing;
using SmartVenue.Business.DTOs.WalkIn;

namespace SmartVenue.Business.Interfaces.Visits
{

    public interface IWalkInService
    {
        Task<QrTicketDto> RegisterWalkInAsync(CreateWalkInDto dto);
    }
}
