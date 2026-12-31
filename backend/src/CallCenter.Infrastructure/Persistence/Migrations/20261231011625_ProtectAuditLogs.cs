using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CallCenter.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ProtectAuditLogs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // EXEC keeps CREATE TRIGGER in its own batch, which generated migration scripts need.
            migrationBuilder.Sql("""
                EXEC(N'
                CREATE TRIGGER TR_AuditLogs_AppendOnly ON AuditLogs
                INSTEAD OF UPDATE, DELETE
                AS
                BEGIN
                    SET NOCOUNT ON;
                    THROW 51000, ''Audit log records are append-only and cannot be changed or deleted.'', 1;
                END')
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER TR_AuditLogs_AppendOnly");
        }
    }
}
