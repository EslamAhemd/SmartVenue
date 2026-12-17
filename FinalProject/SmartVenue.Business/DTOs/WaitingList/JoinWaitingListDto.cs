using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.DTOs.WaitingList
{
    public class JoinWaitingListDto
    {
        public int SessionOccurrenceId { get; set; }
        public int PartySize { get; set; } = 1;
    }
}
