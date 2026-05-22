using Microsoft.EntityFrameworkCore;
using OktaAuthTest.Api.Models;

namespace OktaAuthTest.Api.Models
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
        {
        }

        public DbSet<User> Users { get; set; } = null!;
        public DbSet<Item> Items { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Hash the password for the seeded users
            // BCrypt hashes are salted and random, but we can generate them here statically.
            // "Password1!" hashes:
            // BCrypt.Net.BCrypt.HashPassword("Password1!") will be called.
            // Let's generate static hashes using BCrypt format so it's clean, or compute it at runtime.
            // Hashed value of "Password1!" with standard work factor is usually:
            // $2a$11$eE0mQOa7s9q9MpxlAomxSu1u/QoN6K7eS5hD8r0qFk/b91zZp7O7q (example)
            // But we can generate it using BCrypt.Net.BCrypt.HashPassword("Password1!") directly.
            // That works fine in C# during seeding.
            string adminHash = BCrypt.Net.BCrypt.HashPassword("Password1!");
            string userHash = BCrypt.Net.BCrypt.HashPassword("Password1!");

            // Seed Users
            modelBuilder.Entity<User>().HasData(
                new User
                {
                    Id = 1,
                    Username = "admin",
                    PasswordHash = adminHash,
                    Role = "Admin"
                },
                new User
                {
                    Id = 2,
                    Username = "user",
                    PasswordHash = userHash,
                    Role = "User"
                }
            );

            // Seed Items
            modelBuilder.Entity<Item>().HasData(
                new Item
                {
                    Id = 1,
                    Name = "Developer Laptop",
                    Description = "16-inch display, 32GB RAM, 1TB SSD. Built for high performance.",
                    Price = 1899.99m,
                    CreatedAt = new DateTime(2026, 5, 22, 0, 0, 0, DateTimeKind.Utc)
                },
                new Item
                {
                    Id = 2,
                    Name = "Ergonomic Office Chair",
                    Description = "Adjustable lumber support, 4D armrests, breathable mesh back.",
                    Price = 349.50m,
                    CreatedAt = new DateTime(2026, 5, 22, 0, 0, 0, DateTimeKind.Utc)
                },
                new Item
                {
                    Id = 3,
                    Name = "Ultrawide Curved Monitor",
                    Description = "34-inch screen, 144Hz refresh rate, HDR support for multitasking.",
                    Price = 499.00m,
                    CreatedAt = new DateTime(2026, 5, 22, 0, 0, 0, DateTimeKind.Utc)
                },
                new Item
                {
                    Id = 4,
                    Name = "Mechanical Keyboard",
                    Description = "Tenkeyless layout, hot-swappable tactile switches, RGB backlighting.",
                    Price = 129.99m,
                    CreatedAt = new DateTime(2026, 5, 22, 0, 0, 0, DateTimeKind.Utc)
                }
            );
        }
    }
}
