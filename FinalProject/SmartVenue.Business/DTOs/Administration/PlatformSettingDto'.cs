using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Text;

namespace SmartVenue.Business.DTOs.Administration
{
    public class PlatformSettingDto
    {
        public string Key { get; set; } = string.Empty;
        public string Value { get; set; } = string.Empty;
        public string ValueType { get; set; } = "string";
        public string? Description { get; set; }
        public int? UpdatedByUserId { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public class UpdatePlatformSettingDto
    {
        [Required, MaxLength(1000)]
        public string Value { get; set; } = string.Empty;
    }
}
