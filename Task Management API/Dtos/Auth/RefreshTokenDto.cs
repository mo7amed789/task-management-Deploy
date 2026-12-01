using System.ComponentModel.DataAnnotations;

namespace Task_Management_API.Dtos.Auth
{
    public class RefreshTokenDto
    {
        [Required]
        public string RefreshToken { get; set; } = string.Empty;
    }
}
