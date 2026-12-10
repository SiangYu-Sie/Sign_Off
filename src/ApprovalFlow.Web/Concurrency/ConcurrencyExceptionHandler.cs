using Microsoft.AspNetCore.Diagnostics;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using ApprovalFlow.Infrastructure.Persistence;

namespace ApprovalFlow.Web.Concurrency;

public sealed class ConcurrencyExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var sqlite = exception as SqliteException ?? (exception as DbUpdateException)?.InnerException as SqliteException;
        if (exception is not (DbUpdateConcurrencyException or SqliteWriteConflictException)
            && sqlite?.SqliteErrorCode is not (5 or 6) && !IsDefinitionConflict(httpContext, exception))
            return false;
        await ConcurrencyResponses.Conflict().ExecuteAsync(httpContext);
        return true;
    }

    private static bool IsDefinitionConflict(HttpContext context, Exception exception)
    {
        if (!context.Request.Path.StartsWithSegments("/api/admin/forms")
            && !context.Request.Path.StartsWithSegments("/api/admin/workflows")
            && !context.Request.Path.StartsWithSegments("/api/dynamic-requests")) return false;
        var sqlite = exception as SqliteException ?? (exception as DbUpdateException)?.InnerException as SqliteException;
        if (sqlite?.SqliteExtendedErrorCode == 2067 && new[] { "FormDefinitions.Code", "WorkflowDefinitions.Code", "FormVersions.FormDefinitionId", "WorkflowVersions.WorkflowDefinitionId" }
            .Any(x => sqlite.Message.Contains(x, StringComparison.Ordinal))) return true;
        var sql = exception switch
        {
            SqlException direct => direct,
            DbUpdateException { InnerException: SqlException inner } => inner,
            _ => null
        };
        if (sql is null) return false;
        // A deadlock victim's complete transaction is rolled back by SQL Server.
        if (sql.Number is 1205 or 51001) return true;
        if (sql.Number is not (2601 or 2627)) return false;
        string[] indexes = [
            "UX_FormVersions_Published", "UX_WorkflowVersions_Published",
            "IX_FormVersions_FormDefinitionId_VersionNumber",
            "IX_WorkflowVersions_WorkflowDefinitionId_VersionNumber",
            "IX_FormDefinitions_Code", "IX_WorkflowDefinitions_Code"
        ];
        return indexes.Any(index => sql.Message.Contains(index, StringComparison.OrdinalIgnoreCase));
    }
}
