using ApprovalFlow.Web.Deployment;

namespace ApprovalFlow.IntegrationChecks;

internal static class ProductionConfigurationChecks
{
    public static void Run()
    {
        var root = Path.Combine(Path.GetTempPath(), "ApprovalFlow-production-check", "site");
        var valid = new Dictionary<string, string?>
        {
            ["ConnectionStrings:ApprovalFlow"] = "Server=sql.example.test;Database=ApprovalFlow;Integrated Security=true;Encrypt=true;TrustServerCertificate=false",
            ["AllowedHosts"] = "approval.example.test",
            ["Attachments:RootPath"] = Path.Combine(Path.GetTempPath(), "ApprovalFlow-production-check", "attachments"),
            ["DataProtection:KeyPath"] = Path.Combine(Path.GetTempPath(), "ApprovalFlow-production-check", "keys"),
            ["Antivirus:Enabled"] = "true", ["Antivirus:Mode"] = "ClamAv", ["Email:Enabled"] = "false"
        };
        IReadOnlyList<string> Errors(Dictionary<string, string?> settings) => ProductionConfiguration.Errors(
            new ConfigurationBuilder().AddInMemoryCollection(settings).Build(), root);
        if (Errors(valid).Count != 0) throw new InvalidOperationException("Valid production configuration was rejected.");
        var cases = new Dictionary<string, string?>[]
        {
            new() { ["Database:Provider"] = "Sqlite" },
            new() { ["ConnectionStrings:ApprovalFlow"] = "Server=(localdb)\\MSSQLLocalDB;Database=ApprovalFlow;Encrypt=true" },
            new() { ["ConnectionStrings:ApprovalFlow"] = "Server=sql;Database=ApprovalFlow;Encrypt=false;TrustServerCertificate=true" },
            new() { ["AllowedHosts"] = "*" },
            new() { ["Attachments:RootPath"] = "App_Data/attachments" },
            new() { ["DataProtection:KeyPath"] = Path.Combine(root, "wwwroot", "keys") },
            new() { ["Antivirus:Mode"] = "Development" },
            new() { ["Antivirus:Enabled"] = "false" },
            new() { ["Email:Enabled"] = "true" },
            new() { ["Email:Enabled"] = "true", ["Email:TenantId"] = Guid.Empty.ToString(),
                ["Email:ClientId"] = Guid.Empty.ToString(), ["Email:ClientSecret"] = "test-only", ["Email:SenderUserId"] = "test@example.com" }
        };
        foreach (var changes in cases)
        {
            var settings = new Dictionary<string, string?>(valid);
            foreach (var entry in changes) settings[entry.Key] = entry.Value;
            if (Errors(settings).Count == 0) throw new InvalidOperationException("Unsafe production configuration was accepted.");
        }
        var secret = new Dictionary<string, string?>(valid) { ["ConnectionStrings:ApprovalFlow"] = "UnknownKey=never-log-this-value" };
        if (Errors(secret).Any(x => x.Contains("never-log-this-value"))) throw new InvalidOperationException("Configuration errors leaked connection settings.");
        Console.WriteLine("PASS: production configuration rejects LocalDB, insecure SQL, wildcard hosts, temporary data paths, disabled/development scanning and incomplete email; errors redact connection values.");
    }
}
