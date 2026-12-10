using ApprovalFlow.Application.Abstractions;
using ApprovalFlow.Application.Attachments;
using ApprovalFlow.Infrastructure.Persistence;
using ApprovalFlow.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ApprovalFlow.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string connectionString,
        string attachmentRootPath,
        string provider = "SqlServer")
    {
        if (provider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase))
        {
            services.AddDbContext<SqliteApprovalFlowDbContext>(options => options.UseSqlite(connectionString));
            services.AddScoped<ApprovalFlowDbContext>(services => services.GetRequiredService<SqliteApprovalFlowDbContext>());
        }
        else if (provider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
            services.AddDbContext<ApprovalFlowDbContext>(options => options.UseSqlServer(connectionString));
        else throw new InvalidOperationException("Database provider must be Sqlite or SqlServer.");
        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<IAttachmentStorage>(
            new LocalAttachmentStorage(attachmentRootPath));
        return services;
    }
}
