using Microsoft.EntityFrameworkCore;
using TicketTracker.Api.Models;

namespace TicketTracker.Api.Data;

/// <summary>
/// Entity Framework Core database context for the Ticket Tracker application.
/// </summary>
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<AppUser> Users => Set<AppUser>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Ticket>(entity =>
        {
            entity.ToTable("Tickets");

            entity.HasKey(t => t.Id);

            entity.Property(t => t.Title)
                .IsRequired()
                .HasMaxLength(120);

            entity.Property(t => t.Description)
                .HasMaxLength(4000);

            entity.Property(t => t.Status)
                .IsRequired()
                .HasMaxLength(20)
                .HasConversion(
                    status => status.ToApiString(),
                    value => TicketEnumExtensions.ParseTicketStatus(value));

            entity.Property(t => t.Priority)
                .IsRequired()
                .HasMaxLength(20)
                .HasConversion(
                    priority => priority.ToApiString(),
                    value => TicketEnumExtensions.ParseTicketPriority(value));

            entity.Property(t => t.CreatedAt)
                .IsRequired();

            entity.Property(t => t.UpdatedAt)
                .IsRequired();

            // Helpful indexes for status filtering and default chronological sorting.
            entity.HasIndex(t => t.Status);
            entity.HasIndex(t => t.CreatedAt);
        });

        modelBuilder.Entity<AppUser>(entity =>
        {
            entity.ToTable("Users");

            entity.HasKey(u => u.Id);

            entity.Property(u => u.Username)
                .IsRequired()
                .HasMaxLength(64);

            entity.Property(u => u.PasswordHash)
                .IsRequired()
                .HasMaxLength(256);

            entity.Property(u => u.Role)
                .IsRequired()
                .HasMaxLength(32);

            entity.Property(u => u.CreatedAt)
                .IsRequired();

            entity.HasIndex(u => u.Username).IsUnique();
        });
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        ApplyTimestamps();
        return base.SaveChangesAsync(cancellationToken);
    }

    public override int SaveChanges()
    {
        ApplyTimestamps();
        return base.SaveChanges();
    }

    private void ApplyTimestamps()
    {
        var now = DateTime.UtcNow;

        foreach (var entry in ChangeTracker.Entries<Ticket>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAt = now;
                entry.Entity.UpdatedAt = now;
            }
            else if (entry.State == EntityState.Modified)
            {
                // Preserve original creation timestamp on updates.
                entry.Property(t => t.CreatedAt).IsModified = false;
                entry.Entity.UpdatedAt = now;
            }
        }
    }
}
