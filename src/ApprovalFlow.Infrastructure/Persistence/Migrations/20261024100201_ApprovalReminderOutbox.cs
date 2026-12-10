using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ApprovalFlow.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ApprovalReminderOutbox : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ApprovalTaskId",
                table: "EmailNotifications",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "ReminderSequence",
                table: "EmailNotifications",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_EmailNotifications_ApprovalTaskId_TemplateKey_ReminderSequence_RecipientUserId",
                table: "EmailNotifications",
                columns: new[] { "ApprovalTaskId", "TemplateKey", "ReminderSequence", "RecipientUserId" },
                unique: true,
                filter: "[ApprovalTaskId] IS NOT NULL AND [ReminderSequence] IS NOT NULL AND [RecipientUserId] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_EmailNotifications_ApprovalTasks_ApprovalTaskId",
                table: "EmailNotifications",
                column: "ApprovalTaskId",
                principalTable: "ApprovalTasks",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM [EmailNotifications] WHERE [ApprovalTaskId] IS NOT NULL) THROW 51000, 'Cannot discard reminder deduplication history. Restore a pre-migration backup to downgrade.', 1;");
            migrationBuilder.DropForeignKey(
                name: "FK_EmailNotifications_ApprovalTasks_ApprovalTaskId",
                table: "EmailNotifications");

            migrationBuilder.DropIndex(
                name: "IX_EmailNotifications_ApprovalTaskId_TemplateKey_ReminderSequence_RecipientUserId",
                table: "EmailNotifications");

            migrationBuilder.DropColumn(
                name: "ApprovalTaskId",
                table: "EmailNotifications");

            migrationBuilder.DropColumn(
                name: "ReminderSequence",
                table: "EmailNotifications");
        }
    }
}
