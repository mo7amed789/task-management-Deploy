using Microsoft.EntityFrameworkCore;
using Task_Management_API.Models;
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



        }
    }
}
