using Microsoft.Data.SqlClient;
using ApprovalFlow.Web.Notifications;

namespace ApprovalFlow.Web.Deployment;

public static class ProductionConfiguration
{
    public static IReadOnlyList<string> Errors(IConfiguration config, string contentRoot)
    {
        var errors = new List<string>();
        if (!string.Equals(config["Database:Provider"] ?? "SqlServer", "SqlServer", StringComparison.OrdinalIgnoreCase))
            errors.Add("Production deployment requires SqlServer; SQLite is for local development.");
        try
        {
            var sql = new SqlConnectionStringBuilder(config.GetConnectionString("ApprovalFlow") ?? "");
            if (string.IsNullOrWhiteSpace(sql.DataSource) || string.IsNullOrWhiteSpace(sql.InitialCatalog)
                || sql.DataSource.Contains("(localdb)", StringComparison.OrdinalIgnoreCase)
                || sql.DataSource.Contains("REPLACE_", StringComparison.OrdinalIgnoreCase) || !string.IsNullOrEmpty(sql.AttachDBFilename))
                errors.Add("Production requires an explicit SQL Server and database; LocalDB or attached files are not allowed.");
            if (sql.TrustServerCertificate || sql.Encrypt == SqlConnectionEncryptOption.Optional)
                errors.Add("Production SQL requires encryption and trusted server certificate validation.");
        }
        catch (ArgumentException) { errors.Add("Production SQL connection settings are invalid."); }
        var hosts = config["AllowedHosts"]?.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (hosts is null || hosts.Length == 0 || hosts.Any(x => x.Contains('*') || x.Contains("REPLACE_", StringComparison.OrdinalIgnoreCase)))
            errors.Add("Production requires explicit AllowedHosts without wildcards.");
        foreach (var key in new[] { "Attachments:RootPath", "DataProtection:KeyPath" })
        {
            var path = config[key];
            if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path))
            { errors.Add($"{key} must be an absolute persistent path outside the application directory."); continue; }
            var relative = Path.GetRelativePath(Path.GetFullPath(contentRoot), Path.GetFullPath(path));
            if (!Path.IsPathRooted(relative) && relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar))
                errors.Add($"{key} must be outside the application directory.");
        }
        if (!config.GetValue<bool>("Antivirus:Enabled") || !string.Equals(config["Antivirus:Mode"], "ClamAv", StringComparison.OrdinalIgnoreCase))
            errors.Add("Production requires enabled ClamAv scanning.");
        if (config.GetValue<bool>("Email:Enabled"))
        {
            try { config.GetSection("Email").Get<GraphEmailOptions>()!.EnsureConfigured(); }
            catch (InvalidOperationException) { errors.Add("Enabled email delivery requires complete Graph settings."); }
        }
        return errors;
    }
}
