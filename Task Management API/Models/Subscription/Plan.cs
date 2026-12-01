using System.ComponentModel.DataAnnotations;
using Task_Management_API.Enums;

namespace Task_Management_API.Models.Subscription
{
    public class Plan
    {
        public int Id { get; set; }

        public PlanCode Code { get; set; } = PlanCode.Free;

        [MaxLength(100)]
        public required string Name { get; set; }

        public long PriceMinor { get; set; }

        public string Currency { get; set; } = "EGP";

        public int ActiveTaskLimit { get; set; } = 20;

        public bool McpEnabled { get; set; } = false;   

        public int MonthlyMcpLimit { get; set; } = 0;

        public ICollection<Subscription> Subscriptions { get; set; } =
            new List<Subscription>();
    }
}
