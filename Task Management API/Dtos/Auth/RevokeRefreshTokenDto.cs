using System.ComponentModel.DataAnnotations;

namespace Task_Management_API.Dtos.Auth
{
    public class RevokeRefreshTokenDto
    {
        [Required]
        public string RefreshToken { get; set; } = string.Empty;
    }
}
