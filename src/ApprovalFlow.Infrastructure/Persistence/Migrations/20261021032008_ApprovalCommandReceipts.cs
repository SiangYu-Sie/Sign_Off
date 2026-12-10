using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ApprovalFlow.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ApprovalCommandReceipts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CommandHash",
                table: "ApprovalActions",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ResultJson",
                table: "ApprovalActions",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM ApprovalActions WHERE CommandHash IS NOT NULL OR ResultJson IS NOT NULL) THROW 51000, 'Cannot remove persisted approval command receipts.', 1;");
            migrationBuilder.DropColumn(
                name: "CommandHash",
                table: "ApprovalActions");

            migrationBuilder.DropColumn(
                name: "ResultJson",
                table: "ApprovalActions");
        }
    }
}
