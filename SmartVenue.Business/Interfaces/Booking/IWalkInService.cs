using System;
using System.Collections.Generic;
using System.Text;
using SmartVenue.Business.DTOs.Ticketing;
using SmartVenue.Business.DTOs.WalkIn;

namespace SmartVenue.Business.Interfaces.Booking
{
    public interface IWalkInService
    {
        Task<QrTicketDto> CreateWalkInAsync(CreateWalkInDto dto);
    }
}