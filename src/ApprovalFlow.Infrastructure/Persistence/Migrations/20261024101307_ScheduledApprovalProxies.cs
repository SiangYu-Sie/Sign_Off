using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ApprovalFlow.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ScheduledApprovalProxies : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ScheduledProxyDecision",
                table: "ApprovalTasks",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ScheduledProxyOriginalUserId",
                table: "ApprovalTasks",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ScheduledProxySettingId",
                table: "ApprovalTasks",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ScheduledApprovalProxies",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PrincipalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProxyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CancelledAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CancellationReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScheduledApprovalProxies", x => x.Id);
                    table.CheckConstraint("CK_ScheduledApprovalProxies_Dates", "[EndDate] >= [StartDate]");
                    table.CheckConstraint("CK_ScheduledApprovalProxies_People", "[PrincipalId] <> [ProxyId]");
                    table.ForeignKey(
                        name: "FK_ScheduledApprovalProxies_Users_PrincipalId",
                        column: x => x.PrincipalId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ScheduledApprovalProxies_Users_ProxyId",
                        column: x => x.ProxyId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalTasks_ScheduledProxyOriginalUserId",
                table: "ApprovalTasks",
                column: "ScheduledProxyOriginalUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalTasks_ScheduledProxySettingId",
                table: "ApprovalTasks",
                column: "ScheduledProxySettingId");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledApprovalProxies_PrincipalId_StartDate_EndDate",
                table: "ScheduledApprovalProxies",
                columns: new[] { "PrincipalId", "StartDate", "EndDate" });

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledApprovalProxies_ProxyId",
                table: "ScheduledApprovalProxies",
                column: "ProxyId");

            migrationBuilder.AddForeignKey(
                name: "FK_ApprovalTasks_ScheduledApprovalProxies_ScheduledProxySettingId",
                table: "ApprovalTasks",
                column: "ScheduledProxySettingId",
                principalTable: "ScheduledApprovalProxies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ApprovalTasks_Users_ScheduledProxyOriginalUserId",
                table: "ApprovalTasks",
                column: "ScheduledProxyOriginalUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM [ScheduledApprovalProxies]) OR EXISTS (SELECT 1 FROM [ApprovalTasks] WHERE [ScheduledProxySettingId] IS NOT NULL) THROW 51000, 'Cannot discard scheduled proxy history. Restore a pre-migration backup to downgrade.', 1;");
            migrationBuilder.DropForeignKey(
                name: "FK_ApprovalTasks_ScheduledApprovalProxies_ScheduledProxySettingId",
                table: "ApprovalTasks");

            migrationBuilder.DropForeignKey(
                name: "FK_ApprovalTasks_Users_ScheduledProxyOriginalUserId",
                table: "ApprovalTasks");

            migrationBuilder.DropTable(
                name: "ScheduledApprovalProxies");

            migrationBuilder.DropIndex(
                name: "IX_ApprovalTasks_ScheduledProxyOriginalUserId",
                table: "ApprovalTasks");

            migrationBuilder.DropIndex(
                name: "IX_ApprovalTasks_ScheduledProxySettingId",
                table: "ApprovalTasks");

            migrationBuilder.DropColumn(
                name: "ScheduledProxyDecision",
                table: "ApprovalTasks");

            migrationBuilder.DropColumn(
                name: "ScheduledProxyOriginalUserId",
                table: "ApprovalTasks");

            migrationBuilder.DropColumn(
                name: "ScheduledProxySettingId",
                table: "ApprovalTasks");
        }
    }
}
