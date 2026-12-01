using System.ComponentModel.DataAnnotations;
namespace Task_Management_API.Models
{
    public class User
    {
        public int Id { get; set; }
        [MaxLength(100)]
        public required string Name { get; set; }
        [MaxLength(100)]
        public required string Email { get; set; }
        [MaxLength(255)] 
        public required string HashPassword { get; set; }
        [MaxLength(50)]
        public required string Role { get; set; } = "User";
        public int TokenVersion { get; set; } = 1;
        public ICollection<Task> Tasks { get; set; } = new List<Task>();
    }
}
