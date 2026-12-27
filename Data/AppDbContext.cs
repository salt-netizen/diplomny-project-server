
using DiplomnyProject.Server.Models;

using Microsoft.EntityFrameworkCore;

namespace DiplomnyProject.Server.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<VerificationCode> VerificationCodes => Set<VerificationCode>();

    public DbSet<Country> Countries => Set<Country>();
    public DbSet<City> Cities => Set<City>();

    public DbSet<Property> Properties => Set<Property>();
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<BlockedDate> BlockedDates => Set<BlockedDate>();
    public DbSet<Amenity> Amenities => Set<Amenity>();
    public DbSet<Photo> Photos => Set<Photo>();

    public DbSet<Tour> Tours => Set<Tour>();
    public DbSet<TourDate> TourDates => Set<TourDate>();
    public DbSet<TourDay> TourDays => Set<TourDay>();
    public DbSet<TourRoutePoint> TourRoutePoints => Set<TourRoutePoint>();

    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<TourParticipant> TourParticipants => Set<TourParticipant>();
    public DbSet<Payment> Payments => Set<Payment>();

    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<Complaint> Complaints => Set<Complaint>();
    public DbSet<Favorite> Favorites => Set<Favorite>();

    public DbSet<Appeal> Appeals => Set<Appeal>();
    public DbSet<AppealMessage> AppealMessages => Set<AppealMessage>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<ManagerAssignment> ManagerAssignments => Set<ManagerAssignment>();
    public DbSet<Page> Pages => Set<Page>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // USER
        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(u => u.Id);

            entity.Property(u => u.Email)
                .IsRequired()
                .HasMaxLength(256);

            entity.HasIndex(u => u.Email)
                .IsUnique();

            entity.Property(u => u.PasswordHash)
                .IsRequired();

            entity.Property(u => u.FirstName)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(u => u.LastName)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(u => u.Phone)
                .HasMaxLength(30);

            entity.Property(u => u.AvatarUrl)
                .HasMaxLength(500);
        });

        // REFRESH TOKEN
        modelBuilder.Entity<RefreshToken>(entity =>
        {
            entity.Property(t => t.Token)
                .IsRequired()
                .HasMaxLength(200);

            entity.HasIndex(t => t.Token)
                .IsUnique();

            entity.HasOne(t => t.User)
                .WithMany()
                .HasForeignKey(t => t.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // VERIFICATION CODE
        modelBuilder.Entity<VerificationCode>(entity =>
        {
            entity.Property(v => v.Contact)
                .IsRequired()
                .HasMaxLength(256);

            entity.Property(v => v.CodeHash)
                .IsRequired();

            entity.HasIndex(v => new { v.Contact, v.Purpose });
        });

        // COUNTRY
        modelBuilder.Entity<Country>(entity =>
        {
            entity.Property(c => c.Name)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(c => c.Code)
                .IsRequired()
                .HasMaxLength(3);

            entity.HasIndex(c => c.Code)
                .IsUnique();
        });

        // CITY
        modelBuilder.Entity<City>(entity =>
        {
            entity.Property(c => c.Name)
                .IsRequired()
                .HasMaxLength(100);

            entity.HasIndex(c => new { c.CountryId, c.Name })
                .IsUnique();

            entity.HasOne(c => c.Country)
                .WithMany(c => c.Cities)
                .HasForeignKey(c => c.CountryId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // AMENITY
        modelBuilder.Entity<Amenity>(entity =>
        {
            entity.Property(a => a.Name)
                .IsRequired()
                .HasMaxLength(100);

            entity.HasIndex(a => a.Name)
                .IsUnique();
        });

        // PROPERTY
        modelBuilder.Entity<Property>(entity =>
        {
            entity.Property(p => p.Name)
                .IsRequired()
                .HasMaxLength(200);

            entity.Property(p => p.Address)
                .IsRequired()
                .HasMaxLength(300);

            entity.Property(p => p.Rating)
                .HasPrecision(3, 1);

            entity.ToTable("Properties", table =>
            {
                table.HasCheckConstraint(
                    "CK_Properties_Rating",
                    "\"Rating\" >= 0 AND \"Rating\" <= 5");
            });

            entity.HasOne(p => p.Owner)
                .WithMany()
                .HasForeignKey(p => p.OwnerId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(p => p.City)
                .WithMany()
                .HasForeignKey(p => p.CityId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasMany(p => p.Amenities)
                .WithMany(a => a.Properties)
                .UsingEntity(j => j.ToTable("PropertyAmenities"));
        });

        // ROOM
        modelBuilder.Entity<Room>(entity =>
        {
            entity.Property(r => r.Name)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(r => r.PricePerNight)
                .HasPrecision(10, 2);

            entity.ToTable("Rooms", table =>
            {
                table.HasCheckConstraint(
                    "CK_Rooms_Capacity",
                    "\"Capacity\" > 0");

                table.HasCheckConstraint(
                    "CK_Rooms_Quantity",
                    "\"Quantity\" > 0");

                table.HasCheckConstraint(
                    "CK_Rooms_Price",
                    "\"PricePerNight\" >= 0");
            });

            entity.HasOne(r => r.Property)
                .WithMany(p => p.Rooms)
                .HasForeignKey(r => r.PropertyId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // BLOCKED DATE
        modelBuilder.Entity<BlockedDate>(entity =>
        {
            entity.ToTable("BlockedDates", table =>
            {
                table.HasCheckConstraint(
                    "CK_BlockedDates_DateRange",
                    "\"DateTo\" >= \"DateFrom\"");
            });

            entity.HasOne(b => b.Room)
                .WithMany(r => r.BlockedDates)
                .HasForeignKey(b => b.RoomId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // PHOTO
        modelBuilder.Entity<Photo>(entity =>
        {
            entity.Property(p => p.Url)
                .IsRequired()
                .HasMaxLength(500);

            entity.ToTable("Photos", table =>
            {
                table.HasCheckConstraint(
                    "CK_Photos_OneTarget",
                    "(\"PropertyId\" IS NOT NULL AND \"TourId\" IS NULL) OR " +
                    "(\"PropertyId\" IS NULL AND \"TourId\" IS NOT NULL)");
            });

            entity.HasOne(p => p.Property)
                .WithMany(p => p.Photos)
                .HasForeignKey(p => p.PropertyId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(p => p.Tour)
                .WithMany(t => t.Photos)
                .HasForeignKey(p => p.TourId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // TOUR
        modelBuilder.Entity<Tour>(entity =>
        {
            entity.Property(t => t.Name)
                .IsRequired()
                .HasMaxLength(200);

            entity.Property(t => t.PricePerPerson)
                .HasPrecision(10, 2);

            entity.Property(t => t.Rating)
                .HasPrecision(3, 1);

            entity.ToTable("Tours", table =>
            {
                table.HasCheckConstraint(
                    "CK_Tours_Duration",
                    "\"DurationDays\" > 0");

                table.HasCheckConstraint(
                    "CK_Tours_Price",
                    "\"PricePerPerson\" >= 0");

                table.HasCheckConstraint(
                    "CK_Tours_Rating",
                    "\"Rating\" >= 0 AND \"Rating\" <= 5");
            });

            entity.HasOne(t => t.Manager)
                .WithMany()
                .HasForeignKey(t => t.ManagerId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(t => t.City)
                .WithMany()
                .HasForeignKey(t => t.CityId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // TOUR DATE
        modelBuilder.Entity<TourDate>(entity =>
        {
            entity.ToTable("TourDates", table =>
            {
                table.HasCheckConstraint(
                    "CK_TourDates_TotalSeats",
                    "\"TotalSeats\" > 0");

                table.HasCheckConstraint(
                    "CK_TourDates_AvailableSeats",
                    "\"AvailableSeats\" >= 0 AND \"AvailableSeats\" <= \"TotalSeats\"");
            });

            entity.HasIndex(d => new { d.TourId, d.DepartureDate })
                .IsUnique();

            entity.HasOne(d => d.Tour)
                .WithMany(t => t.Dates)
                .HasForeignKey(d => d.TourId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // TOUR DAY
        modelBuilder.Entity<TourDay>(entity =>
        {
            entity.Property(d => d.Title)
                .IsRequired()
                .HasMaxLength(200);

            entity.HasIndex(d => new { d.TourId, d.DayNumber })
                .IsUnique();

            entity.ToTable("TourDays", table =>
            {
                table.HasCheckConstraint(
                    "CK_TourDays_DayNumber",
                    "\"DayNumber\" > 0");
            });

            entity.HasOne(d => d.Tour)
                .WithMany(t => t.Days)
                .HasForeignKey(d => d.TourId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // TOUR ROUTE POINT
        modelBuilder.Entity<TourRoutePoint>(entity =>
        {
            entity.Property(p => p.Name)
                .IsRequired()
                .HasMaxLength(200);

            entity.HasIndex(p => new { p.TourId, p.SortOrder })
                .IsUnique();

            entity.HasOne(p => p.Tour)
                .WithMany(t => t.RoutePoints)
                .HasForeignKey(p => p.TourId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // BOOKING
        modelBuilder.Entity<Booking>(entity =>
        {
            entity.Property(b => b.Number)
                .IsRequired()
                .HasMaxLength(30);

            entity.HasIndex(b => b.Number)
                .IsUnique();

            entity.Property(b => b.TotalPrice)
                .HasPrecision(10, 2);

            entity.Property(b => b.GuestFirstName)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(b => b.GuestLastName)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(b => b.GuestEmail)
                .IsRequired()
                .HasMaxLength(256);

            entity.Property(b => b.GuestPhone)
                .IsRequired()
                .HasMaxLength(30);

            entity.ToTable("Bookings", table =>
            {
                table.HasCheckConstraint(
                    "CK_Bookings_TypeTarget",
                    "(\"Type\" = 0 AND \"PropertyId\" IS NOT NULL " +
                    "AND \"RoomId\" IS NOT NULL AND \"TourDateId\" IS NULL) OR " +
                    "(\"Type\" = 1 AND \"PropertyId\" IS NULL " +
                    "AND \"RoomId\" IS NULL AND \"TourDateId\" IS NOT NULL)");

                table.HasCheckConstraint(
                    "CK_Bookings_DateRange",
                    "\"DateTo\" > \"DateFrom\"");

                table.HasCheckConstraint(
                    "CK_Bookings_GuestsCount",
                    "\"GuestsCount\" > 0");

                table.HasCheckConstraint(
                    "CK_Bookings_TotalPrice",
                    "\"TotalPrice\" >= 0");
            });

            entity.HasOne(b => b.Client)
                .WithMany()
                .HasForeignKey(b => b.ClientId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(b => b.CreatedByManager)
                .WithMany()
                .HasForeignKey(b => b.CreatedByManagerId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(b => b.Property)
                .WithMany()
                .HasForeignKey(b => b.PropertyId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(b => b.Room)
                .WithMany()
                .HasForeignKey(b => b.RoomId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(b => b.TourDate)
                .WithMany()
                .HasForeignKey(b => b.TourDateId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // TOUR PARTICIPANT
        modelBuilder.Entity<TourParticipant>(entity =>
        {
            entity.Property(p => p.FirstName)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(p => p.LastName)
                .IsRequired()
                .HasMaxLength(100);

            entity.HasOne(p => p.Booking)
                .WithMany(b => b.Participants)
                .HasForeignKey(p => p.BookingId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // PAYMENT
        modelBuilder.Entity<Payment>(entity =>
        {
            entity.Property(p => p.Amount)
                .HasPrecision(10, 2);

            entity.ToTable("Payments", table =>
            {
                table.HasCheckConstraint(
                    "CK_Payments_Amount",
                    "\"Amount\" >= 0");
            });

            entity.HasOne(p => p.Booking)
                .WithMany(b => b.Payments)
                .HasForeignKey(p => p.BookingId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(p => p.ProviderTransactionId)
                .IsUnique()
                .HasFilter("\"ProviderTransactionId\" IS NOT NULL");
        });

        // REVIEW
        modelBuilder.Entity<Review>(entity =>
        {
            entity.Property(r => r.Text)
                .IsRequired();

            entity.HasIndex(r => r.BookingId)
                .IsUnique();

            entity.ToTable("Reviews", table =>
            {
                table.HasCheckConstraint(
                    "CK_Reviews_OneTarget",
                    "(\"PropertyId\" IS NOT NULL AND \"TourId\" IS NULL) OR " +
                    "(\"PropertyId\" IS NULL AND \"TourId\" IS NOT NULL)");

                table.HasCheckConstraint(
                    "CK_Reviews_Rating",
                    "\"Rating\" >= 1 AND \"Rating\" <= 5");
            });

            entity.HasOne(r => r.Booking)
                .WithOne(b => b.Review)
                .HasForeignKey<Review>(r => r.BookingId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(r => r.Author)
                .WithMany()
                .HasForeignKey(r => r.AuthorId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.Property)
                .WithMany(p => p.Reviews)
                .HasForeignKey(r => r.PropertyId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.Tour)
                .WithMany(t => t.Reviews)
                .HasForeignKey(r => r.TourId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // COMPLAINT
        modelBuilder.Entity<Complaint>(entity =>
        {
            entity.Property(c => c.Reason)
                .IsRequired()
                .HasMaxLength(200);

            entity.HasOne(c => c.Author)
                .WithMany()
                .HasForeignKey(c => c.AuthorId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(c => c.ReviewedBy)
                .WithMany()
                .HasForeignKey(c => c.ReviewedById)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // FAVORITE
        modelBuilder.Entity<Favorite>(entity =>
        {
            entity.ToTable("Favorites", table =>
            {
                table.HasCheckConstraint(
                    "CK_Favorites_OneTarget",
                    "(\"PropertyId\" IS NOT NULL AND \"TourId\" IS NULL) OR " +
                    "(\"PropertyId\" IS NULL AND \"TourId\" IS NOT NULL)");
            });

            entity.HasIndex(f => new { f.UserId, f.PropertyId })
                .IsUnique()
                .HasFilter("\"PropertyId\" IS NOT NULL");

            entity.HasIndex(f => new { f.UserId, f.TourId })
                .IsUnique()
                .HasFilter("\"TourId\" IS NOT NULL");

            entity.HasOne(f => f.User)
                .WithMany()
                .HasForeignKey(f => f.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(f => f.Property)
                .WithMany()
                .HasForeignKey(f => f.PropertyId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(f => f.Tour)
                .WithMany()
                .HasForeignKey(f => f.TourId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // APPEAL
        modelBuilder.Entity<Appeal>(entity =>
        {
            entity.Property(a => a.Subject)
                .IsRequired()
                .HasMaxLength(200);

            entity.HasOne(a => a.Client)
                .WithMany()
                .HasForeignKey(a => a.ClientId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(a => a.Manager)
                .WithMany()
                .HasForeignKey(a => a.ManagerId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(a => a.Booking)
                .WithMany()
                .HasForeignKey(a => a.BookingId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // APPEAL MESSAGE
        modelBuilder.Entity<AppealMessage>(entity =>
        {
            entity.Property(m => m.Text)
                .IsRequired();

            entity.HasOne(m => m.Appeal)
                .WithMany(a => a.Messages)
                .HasForeignKey(m => m.AppealId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(m => m.Sender)
                .WithMany()
                .HasForeignKey(m => m.SenderId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // NOTIFICATION
        modelBuilder.Entity<Notification>(entity =>
        {
            entity.Property(n => n.Text)
                .IsRequired()
                .HasMaxLength(500);

            entity.HasOne(n => n.User)
                .WithMany()
                .HasForeignKey(n => n.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // PAGE
        modelBuilder.Entity<Page>(entity =>
        {
            entity.HasKey(p => p.Id);

            entity.Property(p => p.Slug)
                .IsRequired()
                .HasMaxLength(100);

            entity.HasIndex(p => p.Slug)
                .IsUnique();

            entity.Property(p => p.Title)
                .IsRequired()
                .HasMaxLength(200);

            entity.Property(p => p.Content)
                .IsRequired();
        });

        // MANAGER ASSIGNMENT
        modelBuilder.Entity<ManagerAssignment>(entity =>
        {
            entity.ToTable("ManagerAssignments", table =>
            {
                table.HasCheckConstraint(
                    "CK_ManagerAssignments_OneTarget",
                    "(\"PropertyId\" IS NOT NULL AND \"TourId\" IS NULL) OR " +
                    "(\"PropertyId\" IS NULL AND \"TourId\" IS NOT NULL)");
            });

            entity.HasOne(m => m.Manager)
                .WithMany()
                .HasForeignKey(m => m.ManagerId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(m => m.Property)
                .WithMany()
                .HasForeignKey(m => m.PropertyId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(m => m.Tour)
                .WithMany()
                .HasForeignKey(m => m.TourId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
