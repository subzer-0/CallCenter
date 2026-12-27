using CallCenter.Domain.Audit;
using CallCenter.Domain.Tickets;
using CallCenter.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace CallCenter.Infrastructure.Persistence.Migrations;

[DbContext(typeof(CallCenterDbContext))]
public sealed class CallCenterDbContextModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder)
    {
        modelBuilder.HasAnnotation("ProductVersion", "10.0.0");
        modelBuilder.HasAnnotation("Relational:MaxIdentifierLength", 128);

        modelBuilder.Entity<UserAccount>(entity =>
        {
            entity.Property(user => user.Id).HasColumnType("uniqueidentifier");
            entity.Property(user => user.CreatedAtUtc).HasColumnType("datetime2");
            entity.Property(user => user.DisplayName).HasMaxLength(160).IsRequired().HasColumnType("nvarchar(160)");
            entity.Property(user => user.PasswordHash).HasMaxLength(500).IsRequired().HasColumnType("nvarchar(500)");
            entity.Property(user => user.Role).HasMaxLength(24).IsRequired().HasColumnType("nvarchar(24)").HasConversion<string>();
            entity.Property(user => user.UserName).HasMaxLength(100).IsRequired().HasColumnType("nvarchar(100)");
            entity.HasKey(user => user.Id);
            entity.HasIndex(user => user.UserName).IsUnique();
            entity.ToTable("Users");
        });

        modelBuilder.Entity<Ticket>(entity =>
        {
            entity.Property(ticket => ticket.Id).HasColumnType("uniqueidentifier");
            entity.Property(ticket => ticket.AssignedAgentId).HasColumnType("uniqueidentifier");
            entity.Property(ticket => ticket.Category).HasMaxLength(40).IsRequired().HasColumnType("nvarchar(40)").HasConversion<string>();
            entity.Property(ticket => ticket.CreatedAtUtc).HasColumnType("datetime2");
            entity.Property(ticket => ticket.CustomerId).HasColumnType("uniqueidentifier");
            entity.Property(ticket => ticket.CustomerPhone).HasMaxLength(40).IsRequired().HasColumnType("nvarchar(40)");
            entity.Property(ticket => ticket.CustomerReference).HasMaxLength(100).IsRequired().HasColumnType("nvarchar(100)");
            entity.Property(ticket => ticket.Description).HasMaxLength(4000).IsRequired().HasColumnType("nvarchar(4000)");
            entity.Property(ticket => ticket.IsOverdue).HasColumnType("bit");
            entity.Property(ticket => ticket.IsSlaApproaching).HasColumnType("bit");
            entity.Property(ticket => ticket.Priority).HasMaxLength(20).IsRequired().HasColumnType("nvarchar(20)").HasConversion<string>();
            entity.Property(ticket => ticket.RowVersion).IsConcurrencyToken().IsRequired().IsRowVersion().HasColumnType("rowversion");
            entity.Property(ticket => ticket.SlaDueAtUtc).HasColumnType("datetime2");
            entity.Property(ticket => ticket.Status).HasMaxLength(24).IsRequired().HasColumnType("nvarchar(24)").HasConversion<string>();
            entity.Property(ticket => ticket.Subject).HasMaxLength(200).IsRequired().HasColumnType("nvarchar(200)");
            entity.Property(ticket => ticket.UpdatedAtUtc).HasColumnType("datetime2");
            entity.HasKey(ticket => ticket.Id);
            entity.HasIndex(ticket => new { ticket.AssignedAgentId, ticket.Status });
            entity.HasIndex(ticket => ticket.CustomerId);
            entity.HasIndex(ticket => new { ticket.IsOverdue, ticket.SlaDueAtUtc });
            entity.HasIndex(ticket => new { ticket.Status, ticket.Priority, ticket.CreatedAtUtc });
            entity.ToTable("Tickets");

            entity.HasOne(ticket => ticket.AssignedAgent)
                .WithMany()
                .HasForeignKey(ticket => ticket.AssignedAgentId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(ticket => ticket.Customer)
                .WithMany()
                .HasForeignKey(ticket => ticket.CustomerId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired();
        });

        modelBuilder.Entity<TicketInteraction>(entity =>
        {
            entity.Property(interaction => interaction.Id).HasColumnType("uniqueidentifier");
            entity.Property(interaction => interaction.CreatedAtUtc).HasColumnType("datetime2");
            entity.Property(interaction => interaction.CreatedByUserId).HasColumnType("uniqueidentifier");
            entity.Property(interaction => interaction.DurationSeconds).HasColumnType("int");
            entity.Property(interaction => interaction.Note).HasMaxLength(4000).IsRequired().HasColumnType("nvarchar(4000)");
            entity.Property(interaction => interaction.Outcome).HasMaxLength(500).IsRequired().HasColumnType("nvarchar(500)");
            entity.Property(interaction => interaction.TicketId).HasColumnType("uniqueidentifier");
            entity.Property(interaction => interaction.Type).HasMaxLength(32).IsRequired().HasColumnType("nvarchar(32)").HasConversion<string>();
            entity.HasKey(interaction => interaction.Id);
            entity.HasIndex(interaction => interaction.CreatedByUserId);
            entity.HasIndex(interaction => interaction.TicketId);
            entity.ToTable("TicketInteractions");

            entity.HasOne(interaction => interaction.CreatedByUser)
                .WithMany()
                .HasForeignKey(interaction => interaction.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired();
            entity.HasOne(interaction => interaction.Ticket)
                .WithMany(ticket => ticket.Interactions)
                .HasForeignKey(interaction => interaction.TicketId)
                .OnDelete(DeleteBehavior.Cascade)
                .IsRequired();
        });

        modelBuilder.Entity<TicketStatusHistory>(entity =>
        {
            entity.Property(history => history.Id).HasColumnType("uniqueidentifier");
            entity.Property(history => history.ChangedAtUtc).HasColumnType("datetime2");
            entity.Property(history => history.ChangedByRole).HasMaxLength(24).IsRequired().HasColumnType("nvarchar(24)");
            entity.Property(history => history.ChangedByUserId).HasColumnType("uniqueidentifier");
            entity.Property(history => history.NewStatus).HasMaxLength(24).IsRequired().HasColumnType("nvarchar(24)").HasConversion<string>();
            entity.Property(history => history.OldStatus).HasMaxLength(24).HasColumnType("nvarchar(24)").HasConversion<string>();
            entity.Property(history => history.TicketId).HasColumnType("uniqueidentifier");
            entity.HasKey(history => history.Id);
            entity.HasIndex(history => history.TicketId);
            entity.ToTable("TicketStatusHistory");

            entity.HasOne(history => history.Ticket)
                .WithMany(ticket => ticket.StatusHistory)
                .HasForeignKey(history => history.TicketId)
                .OnDelete(DeleteBehavior.Cascade)
                .IsRequired();
        });

        modelBuilder.Entity<AuditLog>(entity =>
        {
            entity.Property(audit => audit.Id).HasColumnType("uniqueidentifier");
            entity.Property(audit => audit.Action).HasMaxLength(80).IsRequired().HasColumnType("nvarchar(80)");
            entity.Property(audit => audit.EntityId).HasMaxLength(100).IsRequired().HasColumnType("nvarchar(100)");
            entity.Property(audit => audit.EntityType).HasMaxLength(80).IsRequired().HasColumnType("nvarchar(80)");
            entity.Property(audit => audit.NewValue).HasMaxLength(500).HasColumnType("nvarchar(500)");
            entity.Property(audit => audit.OldValue).HasMaxLength(500).HasColumnType("nvarchar(500)");
            entity.Property(audit => audit.PerformedByRole).HasMaxLength(24).IsRequired().HasColumnType("nvarchar(24)");
            entity.Property(audit => audit.PerformedByUserId).HasColumnType("uniqueidentifier");
            entity.Property(audit => audit.TimestampUtc).HasColumnType("datetime2");
            entity.HasKey(audit => audit.Id);
            entity.HasIndex(audit => new { audit.EntityType, audit.EntityId, audit.TimestampUtc });
            entity.HasIndex(audit => audit.TimestampUtc);
            entity.ToTable("AuditLogs");
        });
    }
}