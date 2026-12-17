using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Text;

namespace SmartVenue.Business.DTOs.Administration
{
    public class UpdateUserProfileDto
    {
        [Required, MaxLength(150), Display(Name = "Full name")]
        public string FullName { get; set; } = string.Empty;

        [Phone, MaxLength(30), Display(Name = "Phone")]
        public string? PhoneNumber { get; set; }
    }

    public class UpdateUserStatusDto
    {
        public bool IsActive { get; set; }

        /// <summary>Required when disabling an account.</summary>
        [MaxLength(500)]
        public string? Reason { get; set; }
    }

    public class UserListFilterDto
    {
        public string? Search { get; set; }
        public string? Role { get; set; }
        public bool? IsActive { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }
}
