using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ApprovalFlow.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ApprovalExecutionRounds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ApprovalTasks_WorkflowInstanceId",
                table: "ApprovalTasks");

            migrationBuilder.DropIndex(
                name: "IX_ApprovalActions_ActorId",
                table: "ApprovalActions");

            migrationBuilder.AddColumn<int>(
                name: "CurrentRound",
                table: "WorkflowInstances",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "Round",
                table: "ApprovalTasks",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<string>(
                name: "IdempotencyKey",
                table: "ApprovalActions",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalTasks_WorkflowInstanceId_Round_Sequence",
                table: "ApprovalTasks",
                columns: new[] { "WorkflowInstanceId", "Round", "Sequence" });

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalActions_ActorId_IdempotencyKey",
                table: "ApprovalActions",
                columns: new[] { "ActorId", "IdempotencyKey" },
                unique: true,
                filter: "[IdempotencyKey] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ApprovalTasks_WorkflowInstanceId_Round_Sequence",
                table: "ApprovalTasks");

            migrationBuilder.DropIndex(
                name: "IX_ApprovalActions_ActorId_IdempotencyKey",
                table: "ApprovalActions");

            migrationBuilder.DropColumn(
                name: "CurrentRound",
                table: "WorkflowInstances");

            migrationBuilder.DropColumn(
                name: "Round",
                table: "ApprovalTasks");

            migrationBuilder.DropColumn(
                name: "IdempotencyKey",
                table: "ApprovalActions");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalTasks_WorkflowInstanceId",
                table: "ApprovalTasks",
                column: "WorkflowInstanceId");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalActions_ActorId",
                table: "ApprovalActions",
                column: "ActorId");
        }
    }
}
