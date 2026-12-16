using CinemaMS.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace CinemaMS.Data
{
    public class AppDbContext : IdentityDbContext<AppUser>
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
        }

        public DbSet<AppUser> Users { get; set; }

        //public DbSet<IdentityRole> Roles { get; set; }

        //public DbSet<IdentityUserRole<int>> UserRoles { get; set; }

        public DbSet<Movie> Movies { get; set; }

        public DbSet<Genre> Genres { get; set; }

        public DbSet<Session> Sessions { get; set; }

        public DbSet<Pricing> Pricings { get; set; }

        public DbSet<Booking> Bookings { get; set; }

        public DbSet<Venue> Venues { get; set; } 

        public DbSet<Branch> Branches { get; set; }

        public DbSet<Coords> Coords { get; set; }

        public DbSet<Seat> Seats { get; set; }

        public DbSet<Customer> Customers { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Booking <-> Seat join table. Deleting a venue reaches BookingSeat twice (venue -> seats and
            // venue -> sessions -> bookings); SQL Server refuses two cascade paths to one table. So only the
            // booking side cascades in the database. The rows still go when a venue/branch is deleted (through
            // its sessions' bookings), and EF removes them itself for seats it is tracking (ClientCascade).
            modelBuilder.Entity<Booking>()
                .HasMany(b => b.Seats)
                .WithMany(s => s.Bookings)
                .UsingEntity<Dictionary<string, object>>(
                    "BookingSeat",
                    right => right.HasOne<Seat>().WithMany().HasForeignKey("SeatsId").OnDelete(DeleteBehavior.ClientCascade),
                    left => left.HasOne<Booking>().WithMany().HasForeignKey("BookingsId").OnDelete(DeleteBehavior.Cascade));
        }
    }
}
