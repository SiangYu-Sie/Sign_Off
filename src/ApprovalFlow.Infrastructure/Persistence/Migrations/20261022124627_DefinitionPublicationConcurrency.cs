using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ApprovalFlow.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DefinitionPublicationConcurrency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF EXISTS (SELECT [FormDefinitionId] FROM [FormVersions]
                    WHERE [Status] = N'Published' GROUP BY [FormDefinitionId] HAVING COUNT(*) > 1)
                    THROW 51000, 'A form has multiple published versions. Resolve the publication history before migrating.', 1;
                IF EXISTS (SELECT [WorkflowDefinitionId] FROM [WorkflowVersions]
                    WHERE [Status] = N'Published' GROUP BY [WorkflowDefinitionId] HAVING COUNT(*) > 1)
                    THROW 51000, 'A workflow has multiple published versions. Resolve the publication history before migrating.', 1;
                """);
            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "WorkflowDefinitions",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "FormDefinitions",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.CreateIndex(
                name: "UX_WorkflowVersions_Published",
                table: "WorkflowVersions",
                column: "WorkflowDefinitionId",
                unique: true,
                filter: "[Status] = N'Published'");

            migrationBuilder.CreateIndex(
                name: "UX_FormVersions_Published",
                table: "FormVersions",
                column: "FormDefinitionId",
                unique: true,
                filter: "[Status] = N'Published'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_WorkflowVersions_Published",
                table: "WorkflowVersions");

            migrationBuilder.DropIndex(
                name: "UX_FormVersions_Published",
                table: "FormVersions");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "WorkflowDefinitions");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "FormDefinitions");
        }
    }
}
