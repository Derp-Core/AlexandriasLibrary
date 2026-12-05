using System.ComponentModel.DataAnnotations;

namespace LibraryOfAlexandria.Models
{
    public class RegistrationFormModel
    {
        [Required]
        [RegularExpression(@"^\d{17}$", ErrorMessage = "Steam ID must be exactly 17 numbers long")]
        public string SteamId { get; set; }
        [Required]
        public string UserName { get; set; }
        [Required]
        public string PasswordHash { get; set; }
    }
}
