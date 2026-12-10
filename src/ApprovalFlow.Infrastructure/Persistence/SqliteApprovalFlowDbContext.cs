using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ApprovalFlow.Infrastructure.Persistence;

public sealed class SqliteApprovalFlowDbContext(DbContextOptions<SqliteApprovalFlowDbContext> options) : ApprovalFlowDbContext(options) { }

public sealed class SqliteApprovalFlowDbContextFactory : IDesignTimeDbContextFactory<SqliteApprovalFlowDbContext>
{
    public SqliteApprovalFlowDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<SqliteApprovalFlowDbContext>()
        .UseSqlite(Environment.GetEnvironmentVariable("APPROVALFLOW_SQLITE_CONNECTION_STRING") ?? "Data Source=App_Data/approvalflow.db;Foreign Keys=True").Options);
}
