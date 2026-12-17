using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using SmartVenue.Business.Enums;

namespace SmartVenue.Business.DTOs.Ticketing
{
    public class CheckInDto
    {
        public string Token { get; set; } = string.Empty;

        [BindNever]
        public EntryMethod EntryMethod { get; set; } = EntryMethod.QrScan;
    }
}
