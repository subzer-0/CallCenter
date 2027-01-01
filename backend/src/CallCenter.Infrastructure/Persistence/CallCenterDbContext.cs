using CallCenter.Domain.Audit;
using CallCenter.Domain.Tickets;
using CallCenter.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Microsoft.Extensions.Logging;

namespace CallCenter.Infrastructure.Persistence;

public sealed class CallCenterDbContext(DbContextOptions<CallCenterDbContext> options) : DbContext(options)
{
    public DbSet<UserAccount> Users => Set<UserAccount>();
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<TicketInteraction> TicketInteractions => Set<TicketInteraction>();
    public DbSet<TicketStatusHistory> TicketStatusHistory => Set<TicketStatusHistory>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        EnsureAuditLogsAreAppendOnly();
        var added = AddedAuditLogs();
        var count = base.SaveChanges(acceptAllChangesOnSuccess);
        WriteToApplicationLog(added);
        return count;
    }

    public override async Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        EnsureAuditLogsAreAppendOnly();
        var added = AddedAuditLogs();
        var count = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        WriteToApplicationLog(added);
        return count;
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<UserAccount>(entity =>
        {
            entity.HasKey(user => user.Id);
            entity.HasIndex(user => user.UserName).IsUnique();
            entity.Property(user => user.UserName).HasMaxLength(100).IsRequired();
            entity.Property(user => user.DisplayName).HasMaxLength(160).IsRequired();
            entity.Property(user => user.PasswordHash).HasMaxLength(500).IsRequired();
            entity.Property(user => user.Role).HasConversion<string>().HasMaxLength(24);
        });

        modelBuilder.Entity<Ticket>(entity =>
        {
            entity.HasKey(ticket => ticket.Id);
            entity.Property(ticket => ticket.Number).UseIdentityColumn();
            entity.HasIndex(ticket => ticket.Number).IsUnique();
            entity.HasIndex(ticket => new { ticket.Status, ticket.Priority, ticket.CreatedAtUtc });
            entity.HasIndex(ticket => new { ticket.AssignedAgentId, ticket.Status });
            entity.HasIndex(ticket => new { ticket.IsOverdue, ticket.SlaDueAtUtc });
            entity.Property(ticket => ticket.CustomerReference).HasMaxLength(50);
            entity.Property(ticket => ticket.CustomerPhone).HasMaxLength(40).IsRequired();
            entity.Property(ticket => ticket.Subject).HasMaxLength(200).IsRequired();
            entity.Property(ticket => ticket.Description).HasMaxLength(4000).IsRequired();
            entity.Property(ticket => ticket.Category).HasConversion<string>().HasMaxLength(40);
            entity.Property(ticket => ticket.Priority).HasConversion<string>().HasMaxLength(20);
            entity.Property(ticket => ticket.Status).HasConversion<string>().HasMaxLength(24);
            entity.Property(ticket => ticket.RowVersion).IsRowVersion();
            entity.HasOne(ticket => ticket.Customer).WithMany().HasForeignKey(ticket => ticket.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(ticket => ticket.AssignedAgent).WithMany().HasForeignKey(ticket => ticket.AssignedAgentId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<TicketInteraction>(entity =>
        {
            entity.HasKey(interaction => interaction.Id);
            entity.Property(interaction => interaction.Type).HasConversion<string>().HasMaxLength(32);
            entity.Property(interaction => interaction.Note).HasMaxLength(4000).IsRequired();
            entity.Property(interaction => interaction.Outcome).HasMaxLength(200);
            entity.HasOne(interaction => interaction.Ticket).WithMany(ticket => ticket.Interactions)
                .HasForeignKey(interaction => interaction.TicketId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(interaction => interaction.CreatedByUser).WithMany()
                .HasForeignKey(interaction => interaction.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<TicketStatusHistory>(entity =>
        {
            entity.HasKey(history => history.Id);
            entity.Property(history => history.OldStatus).HasConversion<string>().HasMaxLength(24);
            entity.Property(history => history.NewStatus).HasConversion<string>().HasMaxLength(24);
            entity.Property(history => history.ChangedByRole).HasMaxLength(24).IsRequired();
            entity.HasOne(history => history.Ticket).WithMany(ticket => ticket.StatusHistory)
                .HasForeignKey(history => history.TicketId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AuditLog>(entity =>
        {
            // The migration creates this trigger. EF must know about it to generate SQL that works alongside it.
            entity.ToTable(table => table.HasTrigger("TR_AuditLogs_AppendOnly"));
            entity.HasKey(audit => audit.Id);
            entity.HasIndex(audit => new { audit.EntityType, audit.EntityId, audit.TimestampUtc });
            entity.HasIndex(audit => audit.TimestampUtc);
            entity.Property(audit => audit.EntityType).HasMaxLength(80).IsRequired();
            entity.Property(audit => audit.EntityId).HasMaxLength(100).IsRequired();
            entity.Property(audit => audit.Action).HasMaxLength(80).IsRequired();
            entity.Property(audit => audit.PerformedByRole).HasMaxLength(24).IsRequired();
            entity.Property(audit => audit.OldValue).HasMaxLength(500);
            entity.Property(audit => audit.NewValue).HasMaxLength(500);
        });
    }

    private AuditLog[] AddedAuditLogs() => ChangeTracker.Entries<AuditLog>()
        .Where(entry => entry.State == EntityState.Added)
        .Select(entry => entry.Entity)
        .ToArray();

    /// <summary>
    /// Every business change is audited, so logging the saved entries here covers them all in one place.
    /// The old and new values stay in the audit table, because they can contain usernames.
    /// </summary>
    private void WriteToApplicationLog(AuditLog[] entries)
    {
        if (entries.Length == 0)
        {
            return;
        }

        var logger = this.GetService<ILoggerFactory>().CreateLogger("CallCenter.Audit");
        foreach (var entry in entries)
        {
            logger.LogInformation(
                "{Action} on {EntityType} {EntityId} by {Role} {UserId}",
                entry.Action,
                entry.EntityType,
                entry.EntityId,
                entry.PerformedByRole,
                entry.PerformedByUserId);
        }
    }

    private void EnsureAuditLogsAreAppendOnly()
    {
        if (ChangeTracker.Entries<AuditLog>().Any(entry =>
                entry.State is EntityState.Modified or EntityState.Deleted))
        {
            throw new InvalidOperationException("Audit log records are append-only and cannot be changed or deleted.");
        }
    }
}

/// <summary>SQL Server drops the UTC marker. Without it, browsers would read API times as local time.</summary>
internal sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
    value => value,
    value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
