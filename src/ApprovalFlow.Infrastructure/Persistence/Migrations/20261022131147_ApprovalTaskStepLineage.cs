using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ApprovalFlow.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ApprovalTaskStepLineage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "LastReturnedTaskId",
                table: "WorkflowInstances",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DelegatedFromTaskId",
                table: "ApprovalTasks",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "WorkflowStepId",
                table: "ApprovalTasks",
                type: "uniqueidentifier",
                nullable: true);

            // A unique return in the current returned round is an explicit event.
            // Step IDs and delegation ancestry cannot be recovered from execution
            // sequence/assignee reliably, so those legacy references remain null.
            migrationBuilder.Sql("""
                UPDATE workflow SET [LastReturnedTaskId] = task.[Id]
                FROM [WorkflowInstances] workflow
                JOIN [ApprovalTasks] task ON task.[WorkflowInstanceId] = workflow.[Id]
                    AND task.[Round] = workflow.[CurrentRound] AND task.[Status] = N'Returned'
                WHERE workflow.[Status] = N'Returned'
                    AND (SELECT COUNT(*) FROM [ApprovalTasks] candidate
                        WHERE candidate.[WorkflowInstanceId] = workflow.[Id]
                            AND candidate.[Round] = workflow.[CurrentRound]
                            AND candidate.[Status] = N'Returned') = 1;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowInstances_LastReturnedTaskId",
                table: "WorkflowInstances",
                column: "LastReturnedTaskId");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalTasks_DelegatedFromTaskId",
                table: "ApprovalTasks",
                column: "DelegatedFromTaskId");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalTasks_WorkflowStepId",
                table: "ApprovalTasks",
                column: "WorkflowStepId");

            migrationBuilder.AddForeignKey(
                name: "FK_ApprovalTasks_ApprovalTasks_DelegatedFromTaskId",
                table: "ApprovalTasks",
                column: "DelegatedFromTaskId",
                principalTable: "ApprovalTasks",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ApprovalTasks_WorkflowSteps_WorkflowStepId",
                table: "ApprovalTasks",
                column: "WorkflowStepId",
                principalTable: "WorkflowSteps",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkflowInstances_ApprovalTasks_LastReturnedTaskId",
                table: "WorkflowInstances",
                column: "LastReturnedTaskId",
                principalTable: "ApprovalTasks",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [ApprovalTasks] WHERE [WorkflowStepId] IS NOT NULL OR [DelegatedFromTaskId] IS NOT NULL)
                    OR EXISTS (SELECT 1 FROM [WorkflowInstances] WHERE [LastReturnedTaskId] IS NOT NULL)
                    THROW 51000, 'Cannot discard approval task lineage. Restore a pre-migration backup to downgrade.', 1;
                """);
            migrationBuilder.DropForeignKey(
                name: "FK_ApprovalTasks_ApprovalTasks_DelegatedFromTaskId",
                table: "ApprovalTasks");

            migrationBuilder.DropForeignKey(
                name: "FK_ApprovalTasks_WorkflowSteps_WorkflowStepId",
                table: "ApprovalTasks");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkflowInstances_ApprovalTasks_LastReturnedTaskId",
                table: "WorkflowInstances");

            migrationBuilder.DropIndex(
                name: "IX_WorkflowInstances_LastReturnedTaskId",
                table: "WorkflowInstances");

            migrationBuilder.DropIndex(
                name: "IX_ApprovalTasks_DelegatedFromTaskId",
                table: "ApprovalTasks");

            migrationBuilder.DropIndex(
                name: "IX_ApprovalTasks_WorkflowStepId",
                table: "ApprovalTasks");

            migrationBuilder.DropColumn(
                name: "LastReturnedTaskId",
                table: "WorkflowInstances");

            migrationBuilder.DropColumn(
                name: "DelegatedFromTaskId",
                table: "ApprovalTasks");

            migrationBuilder.DropColumn(
                name: "WorkflowStepId",
                table: "ApprovalTasks");
        }
    }
}
