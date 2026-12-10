using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ApprovalFlow.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ConfigurableWorkflows : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "WorkflowDefinitionId",
                table: "WorkflowInstances",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WorkflowName",
                table: "WorkflowInstances",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "WorkflowVersionId",
                table: "WorkflowInstances",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SelectedWorkflowDefinitionId",
                table: "FormRequests",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "StepName",
                table: "ApprovalTasks",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "WorkflowDefinitions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    FormType = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsDefault = table.Column<bool>(type: "bit", nullable: false),
                    IsSelectable = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkflowDefinitions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "WorkflowVersions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkflowDefinitionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    PublishedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkflowVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkflowVersions_WorkflowDefinitions_WorkflowDefinitionId",
                        column: x => x.WorkflowDefinitionId,
                        principalTable: "WorkflowDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkflowSteps",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkflowVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Sequence = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    AssigneeType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    AssigneeUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkflowSteps", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkflowSteps_Users_AssigneeUserId",
                        column: x => x.AssigneeUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkflowSteps_WorkflowVersions_WorkflowVersionId",
                        column: x => x.WorkflowVersionId,
                        principalTable: "WorkflowVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "WorkflowConditions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkflowStepId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FieldKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Operator = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    ComparisonValue = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkflowConditions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkflowConditions_WorkflowSteps_WorkflowStepId",
                        column: x => x.WorkflowStepId,
                        principalTable: "WorkflowSteps",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            var seededAt = new DateTime(
                2026, 7, 25, 0, 0, 0, DateTimeKind.Utc);
            var leaveDefinitionId = new Guid("70000000-0000-0000-0000-000000000001");
            var purchaseDefinitionId = new Guid("70000000-0000-0000-0000-000000000002");
            var leaveVersionId = new Guid("71000000-0000-0000-0000-000000000001");
            var purchaseVersionId = new Guid("71000000-0000-0000-0000-000000000002");

            migrationBuilder.InsertData(
                table: "WorkflowDefinitions",
                columns: new[]
                {
                    "Id", "Code", "Name", "FormType", "Description",
                    "IsDefault", "IsSelectable", "IsActive",
                    "CreatedAtUtc", "UpdatedAtUtc"
                },
                values: new object[,]
                {
                    {
                        leaveDefinitionId, "LEAVE-STANDARD", "請假標準流程", "Leave",
                        "直屬主管與部門主管依序簽核。", true, true, true,
                        seededAt, seededAt
                    },
                    {
                        purchaseDefinitionId, "PURCHASE-STANDARD", "請購標準流程", "Purchase",
                        "一般請購由主管簽核；符合表單欄位條件時加入最高組織主管。",
                        true, true, true, seededAt, seededAt
                    }
                });

            migrationBuilder.InsertData(
                table: "WorkflowVersions",
                columns: new[]
                {
                    "Id", "WorkflowDefinitionId", "VersionNumber", "Status",
                    "CreatedAtUtc", "PublishedAtUtc"
                },
                values: new object[,]
                {
                    {
                        leaveVersionId, leaveDefinitionId, 1, "Published",
                        seededAt, seededAt
                    },
                    {
                        purchaseVersionId, purchaseDefinitionId, 1, "Published",
                        seededAt, seededAt
                    }
                });

            migrationBuilder.InsertData(
                table: "WorkflowSteps",
                columns: new[]
                {
                    "Id", "WorkflowVersionId", "Sequence", "Name",
                    "AssigneeType", "AssigneeUserId"
                },
                values: new object[,]
                {
                    {
                        new Guid("72000000-0000-0000-0000-000000000001"),
                        leaveVersionId, 1, "直屬主管", "DirectManager", null
                    },
                    {
                        new Guid("72000000-0000-0000-0000-000000000002"),
                        leaveVersionId, 2, "部門主管", "DepartmentManager", null
                    },
                    {
                        new Guid("72000000-0000-0000-0000-000000000003"),
                        purchaseVersionId, 1, "直屬主管", "DirectManager", null
                    },
                    {
                        new Guid("72000000-0000-0000-0000-000000000004"),
                        purchaseVersionId, 2, "部門主管", "DepartmentManager", null
                    },
                    {
                        new Guid("72000000-0000-0000-0000-000000000005"),
                        purchaseVersionId, 3, "最高組織主管",
                        "RootOrganizationManager", null
                    }
                });

            migrationBuilder.InsertData(
                table: "WorkflowConditions",
                columns: new[]
                {
                    "Id", "WorkflowStepId", "FieldKey", "Operator",
                    "ComparisonValue"
                },
                values: new object[]
                {
                    new Guid("73000000-0000-0000-0000-000000000001"),
                    new Guid("72000000-0000-0000-0000-000000000005"),
                    "purchase.totalAmount",
                    "GreaterThan",
                    "50000"
                });

            migrationBuilder.Sql(
                "UPDATE [WorkflowInstances] SET [WorkflowName] = N'舊版固定流程' WHERE [WorkflowName] = N'';");
            migrationBuilder.Sql(
                "UPDATE [ApprovalTasks] SET [StepName] = N'簽核' WHERE [StepName] = N'';");

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowInstances_WorkflowDefinitionId",
                table: "WorkflowInstances",
                column: "WorkflowDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowInstances_WorkflowVersionId",
                table: "WorkflowInstances",
                column: "WorkflowVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_FormRequests_SelectedWorkflowDefinitionId",
                table: "FormRequests",
                column: "SelectedWorkflowDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowConditions_WorkflowStepId",
                table: "WorkflowConditions",
                column: "WorkflowStepId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowDefinitions_Code",
                table: "WorkflowDefinitions",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowDefinitions_FormType_IsActive_IsSelectable",
                table: "WorkflowDefinitions",
                columns: new[] { "FormType", "IsActive", "IsSelectable" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowDefinitions_FormType_IsDefault",
                table: "WorkflowDefinitions",
                columns: new[] { "FormType", "IsDefault" },
                filter: "[IsDefault] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowSteps_AssigneeUserId",
                table: "WorkflowSteps",
                column: "AssigneeUserId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowSteps_WorkflowVersionId_Sequence",
                table: "WorkflowSteps",
                columns: new[] { "WorkflowVersionId", "Sequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkflowVersions_WorkflowDefinitionId_VersionNumber",
                table: "WorkflowVersions",
                columns: new[] { "WorkflowDefinitionId", "VersionNumber" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_FormRequests_WorkflowDefinitions_SelectedWorkflowDefinitionId",
                table: "FormRequests",
                column: "SelectedWorkflowDefinitionId",
                principalTable: "WorkflowDefinitions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkflowInstances_WorkflowDefinitions_WorkflowDefinitionId",
                table: "WorkflowInstances",
                column: "WorkflowDefinitionId",
                principalTable: "WorkflowDefinitions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkflowInstances_WorkflowVersions_WorkflowVersionId",
                table: "WorkflowInstances",
                column: "WorkflowVersionId",
                principalTable: "WorkflowVersions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_FormRequests_WorkflowDefinitions_SelectedWorkflowDefinitionId",
                table: "FormRequests");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkflowInstances_WorkflowDefinitions_WorkflowDefinitionId",
                table: "WorkflowInstances");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkflowInstances_WorkflowVersions_WorkflowVersionId",
                table: "WorkflowInstances");

            migrationBuilder.DropTable(
                name: "WorkflowConditions");

            migrationBuilder.DropTable(
                name: "WorkflowSteps");

            migrationBuilder.DropTable(
                name: "WorkflowVersions");

            migrationBuilder.DropTable(
                name: "WorkflowDefinitions");

            migrationBuilder.DropIndex(
                name: "IX_WorkflowInstances_WorkflowDefinitionId",
                table: "WorkflowInstances");

            migrationBuilder.DropIndex(
                name: "IX_WorkflowInstances_WorkflowVersionId",
                table: "WorkflowInstances");

            migrationBuilder.DropIndex(
                name: "IX_FormRequests_SelectedWorkflowDefinitionId",
                table: "FormRequests");

            migrationBuilder.DropColumn(
                name: "WorkflowDefinitionId",
                table: "WorkflowInstances");

            migrationBuilder.DropColumn(
                name: "WorkflowName",
                table: "WorkflowInstances");

            migrationBuilder.DropColumn(
                name: "WorkflowVersionId",
                table: "WorkflowInstances");

            migrationBuilder.DropColumn(
                name: "SelectedWorkflowDefinitionId",
                table: "FormRequests");

            migrationBuilder.DropColumn(
                name: "StepName",
                table: "ApprovalTasks");
        }
    }
}
