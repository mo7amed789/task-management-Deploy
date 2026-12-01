namespace Task_Management_API.Models.Subscription
{
    public class McpUsage
    {
        public int Id { get; set; }

        public int UserId { get; set; }

        // أول يوم في الشهر، مثل 2026-12-01
        public DateTime Month { get; set; }

        public int UsageCount { get; set; }

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        public User User { get; set; } = null!;
    }
}
