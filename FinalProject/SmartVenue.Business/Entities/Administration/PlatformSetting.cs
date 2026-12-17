using System;
using System.Collections.Generic;
using System.Text;

namespace SmartVenue.Business.Entities.Administration
{
    public class PlatformSetting
    {
        public string Key { get; set; } = string.Empty;
        public string Value { get; set; } = string.Empty;

        /// <summary>int | decimal | bool | string</summary>
        public string ValueType { get; set; } = "string";
        public string? Description { get; set; }

        public int? UpdatedByUserId { get; set; }
        public DateTime UpdatedAt { get; set; }
    }
}
