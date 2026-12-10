using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ApprovalFlow.Infrastructure.Persistence;

public sealed class ApprovalFlowDbContextFactory : IDesignTimeDbContextFactory<ApprovalFlowDbContext>
{
    public ApprovalFlowDbContext CreateDbContext(string[] args)
    {
        var connectionString =
            Environment.GetEnvironmentVariable("APPROVALFLOW_CONNECTION_STRING")
            ?? "Server=(localdb)\\MSSQLLocalDB;Database=ApprovalFlow;Trusted_Connection=True;TrustServerCertificate=True";

        var options = new DbContextOptionsBuilder<ApprovalFlowDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        return new ApprovalFlowDbContext(options);
    }
}
