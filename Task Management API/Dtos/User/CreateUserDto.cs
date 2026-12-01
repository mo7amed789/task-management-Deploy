using System.ComponentModel.DataAnnotations;

namespace Task_Management_API.Dtos.User
{
    public class CreateUserDto
    {
        [Required]
        [MaxLength(100)]
        public required string Name { get; set; }

        [Required]
        [EmailAddress]
        [MaxLength(100)]
        public required string Email { get; set; }

        [Required]
        [MinLength(6)]
        [MaxLength(100)]
        public required string Password { get; set; }
    }
}
