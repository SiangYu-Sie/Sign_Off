using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ApprovalFlow.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RequestDraftDeletionAndWithdrawal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAtUtc",
                table: "FormRequests",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DeletedByUserId",
                table: "FormRequests",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WithdrawalReason",
                table: "FormRequests",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "WithdrawnAtUtc",
                table: "FormRequests",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "WithdrawnByUserId",
                table: "FormRequests",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_FormRequests_DeletedByUserId",
                table: "FormRequests",
                column: "DeletedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_FormRequests_WithdrawnByUserId",
                table: "FormRequests",
                column: "WithdrawnByUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_FormRequests_Users_DeletedByUserId",
                table: "FormRequests",
                column: "DeletedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FormRequests_Users_WithdrawnByUserId",
                table: "FormRequests",
                column: "WithdrawnByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [FormRequests] WHERE [DeletedAtUtc] IS NOT NULL OR [WithdrawnAtUtc] IS NOT NULL)
                    OR EXISTS (SELECT 1 FROM [EmailNotifications] WHERE [Status] = N'Cancelled')
                    THROW 51000, 'Request lifecycle history exists. Restore the pre-migration backup instead of downgrading.', 1;
                """);
            migrationBuilder.DropForeignKey(
                name: "FK_FormRequests_Users_DeletedByUserId",
                table: "FormRequests");

            migrationBuilder.DropForeignKey(
                name: "FK_FormRequests_Users_WithdrawnByUserId",
                table: "FormRequests");

            migrationBuilder.DropIndex(
                name: "IX_FormRequests_DeletedByUserId",
                table: "FormRequests");

            migrationBuilder.DropIndex(
                name: "IX_FormRequests_WithdrawnByUserId",
                table: "FormRequests");

            migrationBuilder.DropColumn(
                name: "DeletedAtUtc",
                table: "FormRequests");

            migrationBuilder.DropColumn(
                name: "DeletedByUserId",
                table: "FormRequests");

            migrationBuilder.DropColumn(
                name: "WithdrawalReason",
                table: "FormRequests");

            migrationBuilder.DropColumn(
                name: "WithdrawnAtUtc",
                table: "FormRequests");

            migrationBuilder.DropColumn(
                name: "WithdrawnByUserId",
                table: "FormRequests");
        }
    }
}
