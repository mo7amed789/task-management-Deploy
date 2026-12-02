using Microsoft.EntityFrameworkCore;
using Task_Management_API.Enums;
using Task_Management_API.Models;
using Task_Management_API.Models.Subscription;
using Task = Task_Management_API.Models.Task;

namespace Task_Management_API.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }


        public DbSet<User> Users { get; set; }
        public DbSet<Task> Task { get; set; }
        public DbSet<Notification> Notifications { get; set; }
        public DbSet<RefreshToken> RefreshTokens { get; set; }
        public DbSet<RecurringTask> RecurringTasks { get; set; }
        public DbSet<Plan> Plans { get; set; }
        public DbSet<Subscription> Subscriptions { get; set; }
        public DbSet<Payment> Payments { get; set; }
        public DbSet<PaymentEvent> PaymentEvents { get; set; }
        public DbSet<McpUsage> McpUsages { get; set; }
        protected override void OnModelCreating(
            ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<RecurringTask>().HasIndex(x => x.UserId);
            modelBuilder.Entity<RecurringTask>().Property(x => x.Title).HasMaxLength(200).IsRequired();
            // Use a precomputed bcrypt hash (generated once) so the model is stable across builds.
            // Generated for password "Admin@123".
            const string precomputedHash = "$2a$11$ZeRuXXwTMJpLSK1omqQE2uHEVqA2.0DNhhnlaaMp8Yt7nRnzEWyJi";

            modelBuilder.Entity<User>()
                .HasIndex(x=>x.Email)
                .IsUnique();
            modelBuilder.Entity<Notification>()
           .HasOne(n => n.Task)
           .WithMany() // أو تمرير الخاصية العكسية إذا كانت موجودة في نموذج الـ Task مثل WithMany(t => t.Notifications)
           .HasForeignKey(n => n.TaskId)
           .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<User>().HasData(
                new User
                {
                    Id = 1,
                    Name = "Admin One",
                    Email = "admin1@example.com",
                    HashPassword = precomputedHash,
                    Role = "Admin",
                    TokenVersion = 1
                },
                new User
                {
                    Id = 2,
                    Name = "Admin Two",
                    Email = "admin2@example.com",
                    HashPassword = precomputedHash,
                    Role = "Admin",
                    TokenVersion = 1
                }
            );

            modelBuilder.Entity<RefreshToken>(entity =>
            {
                entity.HasKey(x => x.Id);

                entity.Property(x => x.TokenHash)
                    .IsRequired();

                entity.HasIndex(x => x.TokenHash)
                    .IsUnique();

                entity.HasIndex(x => x.FamilyId);

                entity.HasIndex(x => x.UserId);

                entity.HasOne(x => x.User)
                    .WithMany()
                    .HasForeignKey(x => x.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });
            modelBuilder.Entity<Plan>(entity =>
            {
                entity.HasKey(x => x.Id);

                entity.HasIndex(x => x.Code)
                    .IsUnique();

                entity.Property(x => x.Code)
                    .HasConversion<int>();

                entity.Property(x => x.Name)
                    .HasMaxLength(100)
                    .IsRequired();

                entity.Property(x => x.Currency)
                    .HasMaxLength(3)
                    .IsRequired();
            });

            modelBuilder.Entity<Subscription>(entity =>
            {
                entity.HasKey(x => x.Id);

                entity.HasIndex(x => new
                {
                    x.UserId,
                    x.Status
                });

                entity.HasOne(x => x.User)
                    .WithMany()
                    .HasForeignKey(x => x.UserId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(x => x.Plan)
                    .WithMany(x => x.Subscriptions)
                    .HasForeignKey(x => x.PlanId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.Property(x => x.Status)
                    .HasConversion<int>();
            });

            modelBuilder.Entity<Payment>(entity =>
            {
                entity.HasKey(x => x.Id);

                entity.HasIndex(x => x.IdempotencyKey)
                    .IsUnique();

                entity.HasIndex(x => x.ProviderTransactionId)
                    .IsUnique()
                    .HasFilter("[ProviderTransactionId] IS NOT NULL");

                entity.HasOne(x => x.User)
                    .WithMany()
                    .HasForeignKey(x => x.UserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.Subscription)
                    .WithMany(x => x.Payments)
                    .HasForeignKey(x => x.SubscriptionId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.Plan)
                    .WithMany()
                    .HasForeignKey(x => x.PlanId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.Property(x => x.Status)
                    .HasConversion<int>();

                entity.Property(x => x.Currency)
                    .HasMaxLength(3)
                    .IsRequired();

                entity.Property(x => x.Provider)
                    .HasMaxLength(50)
                    .IsRequired();
            });

            modelBuilder.Entity<PaymentEvent>(entity =>
            {
                entity.HasKey(x => x.Id);

                entity.HasIndex(x => x.PaymentId);

                entity.HasOne(x => x.Payment)
                    .WithMany(x => x.Events)
                    .HasForeignKey(x => x.PaymentId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<McpUsage>(entity =>
            {
                entity.HasKey(x => x.Id);

                entity.HasIndex(x => new
                {
                    x.UserId,
                    x.Month
                })
                .IsUnique();

                entity.HasOne(x => x.User)
                    .WithMany()
                    .HasForeignKey(x => x.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });
            modelBuilder.Entity<Plan>().HasData(
    new Plan
    {
        Id = 1,
        Code = PlanCode.Free,
        Name = "Free",
        PriceMinor = 0,
        Currency = "EGP",
        ActiveTaskLimit = 20,
        McpEnabled = false,
        MonthlyMcpLimit = 0
    },
    new Plan
    {
        Id = 2,
        Code = PlanCode.Pro,
        Name = "Pro",
        PriceMinor = 19900,
        Currency = "EGP",
        ActiveTaskLimit = 500,
        McpEnabled = true,
        MonthlyMcpLimit = 1000
    }
);

        }
    }
}
