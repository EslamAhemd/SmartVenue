using System.ComponentModel.DataAnnotations;

namespace SmartVenue.Web.ViewModels.Identity
{
    public class RegisterViewModel
    {
        [Required, StringLength(150), Display(Name = "Full name")]
        public string FullName { get; set; } = string.Empty;

        [Required, EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Phone, Display(Name = "Phone")]
        public string? PhoneNumber { get; set; }

        [Required, DataType(DataType.Password), MinLength(8)]
        public string Password { get; set; } = string.Empty;

        [Required, DataType(DataType.Password), Compare(nameof(Password)), Display(Name = "Confirm password")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }
}
