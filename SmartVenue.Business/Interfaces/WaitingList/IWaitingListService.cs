using System;
using System.Collections.Generic;
using System.Text;
using SmartVenue.Business.DTOs.WaitingList;
namespace SmartVenue.Business.Interfaces.WaitingList
{
    public interface IWaitingListService
    {
        Task<WaitingListEntryDto> JoinWaitingListAsync(JoinWaitingListDto dto);
        Task<bool> LeaveWaitingListAsync(int entryId);
        Task<List<WaitingListEntryDto>> GetWaitingListAsync();
        Task ProcessAvailableCapacityAsync(int sessionOccurrenceId);
        Task<WaitingListEntryDto> SendWaitingListOfferAsync(int entryId);
        Task<WaitingListEntryDto> AcceptWaitingListOfferAsync(int entryId);
        Task ExpireWaitingListOfferAsync(int entryId);
        Task ExpireAllStaleOffersAsync(); // V3
    }
}
