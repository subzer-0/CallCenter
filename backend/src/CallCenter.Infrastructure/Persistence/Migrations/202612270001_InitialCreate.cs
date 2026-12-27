using CallCenter.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace CallCenter.Infrastructure.Persistence.Migrations;

[DbContext(typeof(CallCenterDbContext))]
[Migration("202612270001_InitialCreate")]
public sealed class InitialCreate : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Users",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                DisplayName = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                PasswordHash = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                Role = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_Users", user => user.Id));

        migrationBuilder.CreateTable(
            name: "AuditLogs",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                EntityType = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                EntityId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Action = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                PerformedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                PerformedByRole = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                OldValue = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                NewValue = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                TimestampUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_AuditLogs", audit => audit.Id));

        migrationBuilder.CreateTable(
            name: "Tickets",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                AssignedAgentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                CustomerReference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                CustomerPhone = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                Category = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                Priority = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                Subject = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Description = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                SlaDueAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                IsOverdue = table.Column<bool>(type: "bit", nullable: false),
                IsSlaApproaching = table.Column<bool>(type: "bit", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Tickets", ticket => ticket.Id);
                table.ForeignKey(
                    name: "FK_Tickets_Users_AssignedAgentId",
                    column: ticket => ticket.AssignedAgentId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Tickets_Users_CustomerId",
                    column: ticket => ticket.CustomerId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "TicketInteractions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TicketId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CreatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Type = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                Note = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                Outcome = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                DurationSeconds = table.Column<int>(type: "int", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TicketInteractions", interaction => interaction.Id);
                table.ForeignKey(
                    name: "FK_TicketInteractions_Tickets_TicketId",
                    column: interaction => interaction.TicketId,
                    principalTable: "Tickets",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_TicketInteractions_Users_CreatedByUserId",
                    column: interaction => interaction.CreatedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "TicketStatusHistory",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TicketId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                OldStatus = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: true),
                NewStatus = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                ChangedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                ChangedByRole = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                ChangedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TicketStatusHistory", history => history.Id);
                table.ForeignKey(
                    name: "FK_TicketStatusHistory_Tickets_TicketId",
                    column: history => history.TicketId,
                    principalTable: "Tickets",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(name: "IX_Users_UserName", table: "Users", column: "UserName", unique: true);
        migrationBuilder.CreateIndex(name: "IX_AuditLogs_TimestampUtc", table: "AuditLogs", column: "TimestampUtc");
        migrationBuilder.CreateIndex(name: "IX_AuditLogs_EntityType_EntityId_TimestampUtc", table: "AuditLogs", columns: new[] { "EntityType", "EntityId", "TimestampUtc" });
        migrationBuilder.CreateIndex(name: "IX_Tickets_AssignedAgentId_Status", table: "Tickets", columns: new[] { "AssignedAgentId", "Status" });
        migrationBuilder.CreateIndex(name: "IX_Tickets_CustomerId", table: "Tickets", column: "CustomerId");
        migrationBuilder.CreateIndex(name: "IX_Tickets_IsOverdue_SlaDueAtUtc", table: "Tickets", columns: new[] { "IsOverdue", "SlaDueAtUtc" });
        migrationBuilder.CreateIndex(name: "IX_Tickets_Status_Priority_CreatedAtUtc", table: "Tickets", columns: new[] { "Status", "Priority", "CreatedAtUtc" });
        migrationBuilder.CreateIndex(name: "IX_TicketInteractions_CreatedByUserId", table: "TicketInteractions", column: "CreatedByUserId");
        migrationBuilder.CreateIndex(name: "IX_TicketInteractions_TicketId", table: "TicketInteractions", column: "TicketId");
        migrationBuilder.CreateIndex(name: "IX_TicketStatusHistory_TicketId", table: "TicketStatusHistory", column: "TicketId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "AuditLogs");
        migrationBuilder.DropTable(name: "TicketInteractions");
        migrationBuilder.DropTable(name: "TicketStatusHistory");
        migrationBuilder.DropTable(name: "Tickets");
        migrationBuilder.DropTable(name: "Users");
    }
}