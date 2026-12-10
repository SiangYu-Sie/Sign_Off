using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ApprovalFlow.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PersonnelOffboardingHandoffs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsOffboarded",
                table: "Users",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "WorkflowAssigneeHandoffs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkflowInstanceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PreviousUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SuccessorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkflowAssigneeHandoffs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkflowAssigneeHandoffs_Users_ActorId",
                        column: x => x.ActorId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkflowAssigneeHandoffs_Users_PreviousUserId",
                        column: x => x.PreviousUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkflowAssigneeHandoffs_Users_SuccessorUserId",
                        column: x => x.SuccessorUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkflowAssigneeHandoffs_WorkflowInstances_WorkflowInstanceId",
                        column: x => x.WorkflowInstanceId,
                        principalTable: "WorkflowInstances",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowAssigneeHandoffs_ActorId",
                table: "WorkflowAssigneeHandoffs",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowAssigneeHandoffs_PreviousUserId",
                table: "WorkflowAssigneeHandoffs",
                column: "PreviousUserId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowAssigneeHandoffs_SuccessorUserId",
                table: "WorkflowAssigneeHandoffs",
                column: "SuccessorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowAssigneeHandoffs_WorkflowInstanceId_PreviousUserId",
                table: "WorkflowAssigneeHandoffs",
                columns: new[] { "WorkflowInstanceId", "PreviousUserId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [WorkflowAssigneeHandoffs])
                    OR EXISTS (SELECT 1 FROM [Users] WHERE [IsOffboarded] = 1)
                    THROW 51000, 'Offboarding history exists. Restore the pre-migration backup instead of downgrading.', 1;
                """);
            migrationBuilder.DropTable(
                name: "WorkflowAssigneeHandoffs");

            migrationBuilder.DropColumn(
                name: "IsOffboarded",
                table: "Users");
        }
    }
}
