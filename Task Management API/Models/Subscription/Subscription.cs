using Task_Management_API.Enums;

namespace Task_Management_API.Models.Subscription
{
    public class Subscription
    {
        public int Id { get; set; }

        public int UserId { get; set; }

        public int PlanId { get; set; }

        public SubscriptionStatus Status { get; set; }

        public DateTime StartsAt { get; set; }

        public DateTime EndsAt { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public User User { get; set; } = null!;

        public Plan Plan { get; set; } = null!;

        public ICollection<Payment> Payments { get; set; } =
            new List<Payment>();
    }
}
