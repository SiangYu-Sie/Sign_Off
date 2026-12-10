using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ApprovalFlow.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ApprovalTimingPolicies : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DeadlinePolicyJson",
                table: "WorkflowInstances",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ActivatedAtUtc",
                table: "ApprovalTasks",
                type: "datetime2",
                nullable: true);

            // Waiting is not an activated stage. Do not rewrite an existing active or completed deadline.
            migrationBuilder.Sql("UPDATE [ApprovalTasks] SET [DueAtUtc] = NULL WHERE [Status] = N'Waiting';");

            migrationBuilder.CreateTable(
                name: "ApprovalTimingSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    PolicyJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApprovalTimingSettings", x => x.Id);
                    table.CheckConstraint("CK_ApprovalTimingSettings_Singleton", "[Id] = 1");
                });

            migrationBuilder.InsertData(
                table: "ApprovalTimingSettings",
                columns: new[] { "Id", "PolicyJson", "UpdatedAtUtc" },
                values: new object[] { 1, "{\"DeadlineDays\":3,\"UseWorkingDays\":false,\"WorkingDays\":[1,2,3,4,5],\"DateOverrides\":[],\"RemindersEnabled\":false,\"ReminderIntervalHours\":24}", new DateTime(2026, 10, 24, 0, 0, 0, 0, DateTimeKind.Utc) });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [ApprovalTasks])
                    OR EXISTS (SELECT 1 FROM [WorkflowInstances] WHERE [DeadlinePolicyJson] IS NOT NULL)
                    OR EXISTS (SELECT 1 FROM [AuditLogs] WHERE [EventType] = N'ApprovalTimingSettings.Updated')
                    THROW 51000, 'Cannot discard approval timing history. Restore a pre-migration backup to downgrade.', 1;
                """);
            migrationBuilder.DropTable(
                name: "ApprovalTimingSettings");

            migrationBuilder.DropColumn(
                name: "DeadlinePolicyJson",
                table: "WorkflowInstances");

            migrationBuilder.DropColumn(
                name: "ActivatedAtUtc",
                table: "ApprovalTasks");
        }
    }
}
