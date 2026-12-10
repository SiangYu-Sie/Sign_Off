using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ApprovalFlow.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class FormVersionMetadata : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_FormWorkflowBindings_FormDefinitions_FormDefinitionId",
                table: "FormWorkflowBindings");

            migrationBuilder.RenameColumn(
                name: "FormDefinitionId",
                table: "FormWorkflowBindings",
                newName: "FormVersionId");

            migrationBuilder.RenameIndex(
                name: "IX_FormWorkflowBindings_FormDefinitionId_WorkflowDefinitionId",
                table: "FormWorkflowBindings",
                newName: "IX_FormWorkflowBindings_FormVersionId_WorkflowDefinitionId");

            migrationBuilder.AddColumn<string>(
                name: "WorkflowName",
                table: "FormWorkflowBindings",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "FormVersions",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Name",
                table: "FormVersions",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "");

            // Older releases kept this metadata on the shared definition. Its current
            // values are the only recoverable baseline for all existing versions.
            migrationBuilder.Sql("""
                UPDATE v SET v.[Name] = d.[Name], v.[Description] = d.[Description]
                FROM [FormVersions] v
                JOIN [FormDefinitions] d ON d.[Id] = v.[FormDefinitionId];

                SELECT b.[Id], b.[FormVersionId] AS [FormDefinitionId],
                    b.[WorkflowDefinitionId], b.[IsDefault], b.[IsSelectable]
                INTO #LegacyFormBindings FROM [FormWorkflowBindings] b;

                IF EXISTS (
                    SELECT 1 FROM #LegacyFormBindings b WHERE NOT EXISTS (
                        SELECT 1 FROM [FormVersions] v WHERE v.[FormDefinitionId] = b.[FormDefinitionId]))
                    THROW 51000, 'Cannot migrate a form workflow binding without a form version.', 1;

                UPDATE b SET b.[FormVersionId] = anchor.[Id], b.[WorkflowName] = w.[Name]
                FROM [FormWorkflowBindings] b
                JOIN #LegacyFormBindings old ON old.[Id] = b.[Id]
                JOIN [WorkflowDefinitions] w ON w.[Id] = b.[WorkflowDefinitionId]
                CROSS APPLY (
                    SELECT TOP (1) v.[Id] FROM [FormVersions] v
                    WHERE v.[FormDefinitionId] = old.[FormDefinitionId]
                    ORDER BY v.[VersionNumber]) anchor;

                INSERT INTO [FormWorkflowBindings]
                    ([Id], [FormVersionId], [WorkflowDefinitionId], [IsDefault], [IsSelectable], [WorkflowName])
                SELECT NEWID(), v.[Id], old.[WorkflowDefinitionId], old.[IsDefault], old.[IsSelectable], w.[Name]
                FROM #LegacyFormBindings old
                JOIN [FormVersions] v ON v.[FormDefinitionId] = old.[FormDefinitionId]
                JOIN [WorkflowDefinitions] w ON w.[Id] = old.[WorkflowDefinitionId]
                WHERE v.[VersionNumber] <> (
                    SELECT MIN(firstVersion.[VersionNumber]) FROM [FormVersions] firstVersion
                    WHERE firstVersion.[FormDefinitionId] = old.[FormDefinitionId]);
                DROP TABLE #LegacyFormBindings;
                """);

            migrationBuilder.AddForeignKey(
                name: "FK_FormWorkflowBindings_FormVersions_FormVersionId",
                table: "FormWorkflowBindings",
                column: "FormVersionId",
                principalTable: "FormVersions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [FormVersions])
                    THROW 51000, 'Cannot discard form version metadata. Restore a pre-migration backup to downgrade.', 1;
                """);
            migrationBuilder.DropForeignKey(
                name: "FK_FormWorkflowBindings_FormVersions_FormVersionId",
                table: "FormWorkflowBindings");

            migrationBuilder.DropColumn(
                name: "WorkflowName",
                table: "FormWorkflowBindings");

            migrationBuilder.DropColumn(
                name: "Description",
                table: "FormVersions");

            migrationBuilder.DropColumn(
                name: "Name",
                table: "FormVersions");

            migrationBuilder.RenameColumn(
                name: "FormVersionId",
                table: "FormWorkflowBindings",
                newName: "FormDefinitionId");

            migrationBuilder.RenameIndex(
                name: "IX_FormWorkflowBindings_FormVersionId_WorkflowDefinitionId",
                table: "FormWorkflowBindings",
                newName: "IX_FormWorkflowBindings_FormDefinitionId_WorkflowDefinitionId");

            migrationBuilder.AddForeignKey(
                name: "FK_FormWorkflowBindings_FormDefinitions_FormDefinitionId",
                table: "FormWorkflowBindings",
                column: "FormDefinitionId",
                principalTable: "FormDefinitions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
