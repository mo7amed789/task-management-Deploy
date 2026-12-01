using System.ComponentModel.DataAnnotations;

namespace Task_Management_API.Dtos.User
{
    public class UpdateUserRoleDto
    {
        [Required]
        public required string Role { get; set; }
    }
}