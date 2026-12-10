using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ApprovalFlow.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ApprovalResubmissionSnapshots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ApproverSnapshotCaptured",
                table: "WorkflowInstances",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "LastSubmittedConditionHash",
                table: "WorkflowInstances",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "OriginalDepartmentManagerId",
                table: "WorkflowInstances",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "OriginalDirectManagerId",
                table: "WorkflowInstances",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "OriginalRootManagerId",
                table: "WorkflowInstances",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "RestartedForConditionChange",
                table: "ApprovalTasks",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "ResubmittedFromTaskId",
                table: "ApprovalTasks",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowInstances_OriginalDepartmentManagerId",
                table: "WorkflowInstances",
                column: "OriginalDepartmentManagerId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowInstances_OriginalDirectManagerId",
                table: "WorkflowInstances",
                column: "OriginalDirectManagerId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowInstances_OriginalRootManagerId",
                table: "WorkflowInstances",
                column: "OriginalRootManagerId");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalTasks_ResubmittedFromTaskId",
                table: "ApprovalTasks",
                column: "ResubmittedFromTaskId");

            migrationBuilder.AddForeignKey(
                name: "FK_ApprovalTasks_ApprovalTasks_ResubmittedFromTaskId",
                table: "ApprovalTasks",
                column: "ResubmittedFromTaskId",
                principalTable: "ApprovalTasks",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkflowInstances_Users_OriginalDepartmentManagerId",
                table: "WorkflowInstances",
                column: "OriginalDepartmentManagerId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkflowInstances_Users_OriginalDirectManagerId",
                table: "WorkflowInstances",
                column: "OriginalDirectManagerId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkflowInstances_Users_OriginalRootManagerId",
                table: "WorkflowInstances",
                column: "OriginalRootManagerId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [WorkflowInstances]
                    WHERE [ApproverSnapshotCaptured] = 1 OR [LastSubmittedConditionHash] IS NOT NULL
                        OR [OriginalDirectManagerId] IS NOT NULL OR [OriginalDepartmentManagerId] IS NOT NULL
                        OR [OriginalRootManagerId] IS NOT NULL)
                    OR EXISTS (SELECT 1 FROM [ApprovalTasks]
                        WHERE [ResubmittedFromTaskId] IS NOT NULL OR [RestartedForConditionChange] = 1)
                    THROW 51000, 'Cannot discard resubmission snapshots. Restore a pre-migration backup to downgrade.', 1;
                """);
            migrationBuilder.DropForeignKey(
                name: "FK_ApprovalTasks_ApprovalTasks_ResubmittedFromTaskId",
                table: "ApprovalTasks");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkflowInstances_Users_OriginalDepartmentManagerId",
                table: "WorkflowInstances");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkflowInstances_Users_OriginalDirectManagerId",
                table: "WorkflowInstances");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkflowInstances_Users_OriginalRootManagerId",
                table: "WorkflowInstances");

            migrationBuilder.DropIndex(
                name: "IX_WorkflowInstances_OriginalDepartmentManagerId",
                table: "WorkflowInstances");

            migrationBuilder.DropIndex(
                name: "IX_WorkflowInstances_OriginalDirectManagerId",
                table: "WorkflowInstances");

            migrationBuilder.DropIndex(
                name: "IX_WorkflowInstances_OriginalRootManagerId",
                table: "WorkflowInstances");

            migrationBuilder.DropIndex(
                name: "IX_ApprovalTasks_ResubmittedFromTaskId",
                table: "ApprovalTasks");

            migrationBuilder.DropColumn(
                name: "ApproverSnapshotCaptured",
                table: "WorkflowInstances");

            migrationBuilder.DropColumn(
                name: "LastSubmittedConditionHash",
                table: "WorkflowInstances");

            migrationBuilder.DropColumn(
                name: "OriginalDepartmentManagerId",
                table: "WorkflowInstances");

            migrationBuilder.DropColumn(
                name: "OriginalDirectManagerId",
                table: "WorkflowInstances");

            migrationBuilder.DropColumn(
                name: "OriginalRootManagerId",
                table: "WorkflowInstances");

            migrationBuilder.DropColumn(
                name: "RestartedForConditionChange",
                table: "ApprovalTasks");

            migrationBuilder.DropColumn(
                name: "ResubmittedFromTaskId",
                table: "ApprovalTasks");
        }
    }
}
