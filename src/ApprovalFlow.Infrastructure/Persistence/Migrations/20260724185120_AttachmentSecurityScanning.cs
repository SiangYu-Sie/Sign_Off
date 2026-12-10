using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ApprovalFlow.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AttachmentSecurityScanning : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "NextScanAtUtc",
                table: "Attachments",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "Attachments",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<int>(
                name: "ScanAttemptCount",
                table: "Attachments",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "ScanDetail",
                table: "Attachments",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ScanLockedUntilUtc",
                table: "Attachments",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ScannedAtUtc",
                table: "Attachments",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Attachments_ScanStatus_NextScanAtUtc_ScanLockedUntilUtc",
                table: "Attachments",
                columns: new[] { "ScanStatus", "NextScanAtUtc", "ScanLockedUntilUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Attachments_ScanStatus_NextScanAtUtc_ScanLockedUntilUtc",
                table: "Attachments");

            migrationBuilder.DropColumn(
                name: "NextScanAtUtc",
                table: "Attachments");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "Attachments");

            migrationBuilder.DropColumn(
                name: "ScanAttemptCount",
                table: "Attachments");

            migrationBuilder.DropColumn(
                name: "ScanDetail",
                table: "Attachments");

            migrationBuilder.DropColumn(
                name: "ScanLockedUntilUtc",
                table: "Attachments");

            migrationBuilder.DropColumn(
                name: "ScannedAtUtc",
                table: "Attachments");
        }
    }
}
