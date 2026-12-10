using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ApprovalFlow.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MyRequestQueryIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_FormRequests_ApplicantId_RequestType_Status_CreatedAtUtc",
                table: "FormRequests",
                columns: new[] { "ApplicantId", "RequestType", "Status", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_FormRequests_ApplicantId_UpdatedAtUtc",
                table: "FormRequests",
                columns: new[] { "ApplicantId", "UpdatedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_FormRequests_ApplicantId_RequestType_Status_CreatedAtUtc",
                table: "FormRequests");

            migrationBuilder.DropIndex(
                name: "IX_FormRequests_ApplicantId_UpdatedAtUtc",
                table: "FormRequests");
        }
    }
}
