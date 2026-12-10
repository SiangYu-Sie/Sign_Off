using ApprovalFlow.Domain.Entities;
using ApprovalFlow.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ApprovalFlow.Web.Deployment;

public static class SqliteDevelopmentDatabase
{
    public static string ConnectionString(string value, string contentRoot)
    {
        var connection = new SqliteConnectionStringBuilder(value);
        if (string.IsNullOrWhiteSpace(connection.DataSource) || connection.DataSource == ":memory:" || connection.Mode == SqliteOpenMode.Memory)
            throw new InvalidOperationException("Local SQLite requires a persistent database file.");
        connection.DataSource = Path.GetFullPath(connection.DataSource, contentRoot);
        connection.ForeignKeys = true;
        Directory.CreateDirectory(Path.GetDirectoryName(connection.DataSource)!);
        return connection.ToString();
    }
    public static async Task InitializeAsync(IServiceProvider services, CancellationToken token = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApprovalFlowDbContext>();
        await using var lease = await SqliteWriteLease.AcquireAsync(db, token);
        await db.Database.MigrateAsync(token);
        await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;", token);
        if (await db.Users.AnyAsync(token)) return;
        var organization = new OrganizationUnit("LOCAL", "本機開發");
        var admin = UserProfile.CreateUnpaired("112011", "local-admin@example.invalid", "本機管理員", organization.Id, null, null, false);
        admin.BootstrapLocalAdministrator();
        db.AddRange(organization, admin);
        await db.SaveChangesAsync(token);
    }
}
