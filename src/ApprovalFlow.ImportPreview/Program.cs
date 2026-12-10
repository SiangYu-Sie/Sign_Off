using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ApprovalFlow.Application.PersonnelImport;
using ApprovalFlow.ImportPreview;
using ApprovalFlow.Infrastructure.PersonnelImport;
using ApprovalFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

Console.OutputEncoding = Encoding.UTF8;
var jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true };
try
{
    var root = Directory.GetCurrentDirectory();
    var workbookPath = Path.Combine(root, "公司成員", "TLS通訊錄+座位表261006.xlsx");
    var mapPath = Path.Combine(root, "docs", "import", "company-organization-map.json");
    var outputDirectory = Path.Combine(root, "App_Data", "personnel-import");
    var offline = false;
    var apply = false;
    string? bindEmployee = null;
    string? bindObjectId = null;
    string? bootstrapAdmin = null;
    var activateBound = false;
    for (var index = 0; index < args.Length; index++)
    {
        switch (args[index])
        {
            case "--offline": offline = true; break;
            case "--apply": apply = true; break;
            case "--bind-employee": bindEmployee = NextValue(); break;
            case "--bootstrap-local-admin": bootstrapAdmin = NextValue(); break;
            case "--object-id": bindObjectId = NextValue(); break;
            case "--activate-bound": activateBound = true; break;
            case "--workbook": workbookPath = Path.GetFullPath(NextValue()); break;
            case "--organization-map": mapPath = Path.GetFullPath(NextValue()); break;
            case "--output": outputDirectory = Path.GetFullPath(NextValue()); break;
            default: throw new ArgumentException($"未知參數：{args[index]}。支援 --workbook、--organization-map、--output、--offline、--apply。");
        }
        string NextValue() => ++index < args.Length ? args[index]
            : throw new ArgumentException("參數缺少路徑值。");
    }
    if (offline && apply) throw new ArgumentException("離線預覽不能套用資料庫。");
    if (bootstrapAdmin is not null)
    {
        if (offline || apply || bindEmployee is not null || bindObjectId is not null || activateBound)
            throw new ArgumentException("本機管理員開通不可與其他匯入或配對參數併用。");
        var connectionString = LocalConnectionString();
        var options = new DbContextOptionsBuilder<ApprovalFlowDbContext>().UseSqlServer(connectionString).Options;
        await using var db = new ApprovalFlowDbContext(options);
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        if (await db.Users.AnyAsync(x => x.IsSystemAdministrator))
            throw new InvalidOperationException("已有本機系統管理員；拒絕重複執行首次開通。");
        var admin = await db.Users.SingleOrDefaultAsync(x => x.EmployeeNumber == bootstrapAdmin)
            ?? throw new InvalidOperationException("指定員工編號不存在。");
        admin.BootstrapLocalAdministrator();
        db.AuditLogs.Add(new ApprovalFlow.Domain.Entities.AuditLog(null, "UserProfile.LocalAdministratorBootstrapped",
            "UserProfile", admin.Id.ToString(), JsonSerializer.Serialize(new
            {
                operatorName = Environment.UserName, admin.EmployeeNumber
            }), null, DateTime.UtcNow));
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        Console.WriteLine($"已為員工 {admin.EmployeeNumber} 開通本機首位管理員。初次登入請使用員工編號及空白密碼，並立即設定個人密碼。");
        return 0;
    }
    if (bindEmployee is not null)
    {
        if (apply || offline || bindObjectId is null)
            throw new ArgumentException("帳號配對需提供 --bind-employee 與 --object-id，不可搭配 --apply／--offline。");
        var connectionString = LocalConnectionString();
        var options = new DbContextOptionsBuilder<ApprovalFlowDbContext>().UseSqlServer(connectionString).Options;
        await using var db = new ApprovalFlowDbContext(options);
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var person = await db.Users.SingleOrDefaultAsync(x => x.EmployeeNumber == bindEmployee)
            ?? throw new InvalidOperationException("員工編號不存在。");
        person.BindIdentity(bindObjectId);
        if (activateBound) person.Activate();
        db.AuditLogs.Add(new ApprovalFlow.Domain.Entities.AuditLog(null, "UserProfile.IdentityBootstrapped",
            "UserProfile", person.Id.ToString(), JsonSerializer.Serialize(new
            {
                operatorName = Environment.UserName, person.EmployeeNumber, person.EntraObjectId, person.IsActive
            }), null, DateTime.UtcNow));
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        Console.WriteLine($"已配對員工 {person.EmployeeNumber}，啟用狀態：{person.IsActive}。管理員仍需由 Entra 指派 ApprovalFlow.Admin 角色。");
        return 0;
    }
    if (bindObjectId is not null || activateBound) throw new ArgumentException("配對參數必須搭配 --bind-employee。");
    if (!File.Exists(workbookPath)) throw new FileNotFoundException("找不到公司通訊錄，請從專案根目錄執行或指定 --workbook。");
    var mapBytes = await ReadSharedFileAsync(mapPath);
    var map = JsonSerializer.Deserialize<OrganizationImportMap>(mapBytes, jsonOptions)
        ?? throw new InvalidDataException("組織對照檔案為空。");
    PersonnelImportPlanner.ValidateMap(map);
    // The organization map was transcribed from this PDF; retain fingerprints of both sources.
    if (Path.GetFileName(map.SourceFile) != map.SourceFile)
        throw new InvalidDataException("組織圖來源必須是同目錄檔名。");
    var organizationSourcePath = Path.Combine(Path.GetDirectoryName(workbookPath)!, map.SourceFile);
    if (!File.Exists(organizationSourcePath)) throw new FileNotFoundException("找不到組織對照指定的 PDF 來源。");

    var workbookBytes = await ReadSharedFileAsync(workbookPath);
    using var workbookInput = new MemoryStream(workbookBytes, writable: false);
    var source = PersonnelWorkbookReader.Read(workbookInput);
    var accounts = new List<ExistingPersonnelAccount>();
    var organizations = new List<ExistingOrganization>();
    if (!offline)
    {
        var connectionString = Environment.GetEnvironmentVariable("APPROVALFLOW_PREVIEW_CONNECTION_STRING")
            ?? "Server=(localdb)\\MSSQLLocalDB;Database=ApprovalFlow;Trusted_Connection=True;TrustServerCertificate=True";
        var options = new DbContextOptionsBuilder<ApprovalFlowDbContext>().UseSqlServer(connectionString).Options;
        await using var db = new ApprovalFlowDbContext(options);
        // SELECT only: no migrations, EnsureCreated, SaveChanges, identity synchronization or writes.
        accounts = await db.Users.AsNoTracking().Select(x => new ExistingPersonnelAccount(
            x.Id, x.Email, x.DisplayName, x.OrganizationUnit.Name, x.IsActive, x.EmployeeNumber)).ToListAsync();
        organizations = await db.OrganizationUnits.AsNoTracking()
            .Select(x => new ExistingOrganization(x.Id, x.Code, x.Name)).ToListAsync();
    }

    Directory.CreateDirectory(outputDirectory);
    // A single output directory has a single writer; do not race the baseline or HTML replacement.
    await using var outputLock = new FileStream(Path.Combine(outputDirectory, "preview.lock"),
        FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    var snapshotPath = Path.Combine(outputDirectory, "personnel-staging.json");
    PersonnelImportPreview? previous = null;
    if (File.Exists(snapshotPath))
    {
        previous = JsonSerializer.Deserialize<PersonnelImportPreview>(await File.ReadAllTextAsync(snapshotPath), jsonOptions)
            ?? throw new InvalidDataException("前次快照無法讀取，請保留原檔並指定新的輸出目錄。");
        if (previous.SchemaVersion != 1) throw new InvalidDataException("前次快照版本不相容，請指定新的輸出目錄。");
        if (previous.People.GroupBy(x => x.EmployeeNumber, StringComparer.OrdinalIgnoreCase).Any(x => x.Count() > 1))
            throw new InvalidDataException("前次快照有重複員工編號，請保留原檔並指定新的輸出目錄。");
    }
    var preview = PersonnelImportPlanner.Create(
        source.Rows, map, accounts, organizations, previous?.People ?? [],
        Path.GetFileName(workbookPath), source.SheetName, Hash(workbookBytes),
        Hash(await ReadSharedFileAsync(organizationSourcePath)), Hash(mapBytes),
        source.SkippedNonPersonnelRows, !offline, DateTime.UtcNow);

    if (apply)
    {
        if (previous is null || !previous.DatabaseCompared || previous.SourceSha256 != preview.SourceSha256
            || previous.OrganizationSourceSha256 != preview.OrganizationSourceSha256
            || previous.OrganizationMapSha256 != preview.OrganizationMapSha256)
            throw new InvalidOperationException("來源或對照與前次預覽不同，請先重新產生預覽再套用。");
        var connectionString = LocalConnectionString();
        var options = new DbContextOptionsBuilder<ApprovalFlowDbContext>().UseSqlServer(connectionString).Options;
        await using var db = new ApprovalFlowDbContext(options);
        var result = await new PersonnelImportService(db).ApplyAsync(preview, map, Environment.UserName);
        var resultPath = Path.Combine(outputDirectory, "apply-result.json");
        try { await File.WriteAllTextAsync(resultPath, JsonSerializer.Serialize(result, jsonOptions), Encoding.UTF8); }
        catch (IOException)
        { Console.Error.WriteLine("資料庫已提交成功，但無法寫入本機結果檔；請依批次 ID 查閱資料庫稽核紀錄。"); }
        Console.WriteLine($"已完成本機套用，批次 {result.BatchId}。");
        Console.WriteLine($"新增組織 {result.CreatedOrganizations}；新增人員 {result.CreatedPeople}；更新 {result.UpdatedPeople}；未變更 {result.UnchangedPeople}；資料待確認 {result.ReviewPeople}。");
        Console.WriteLine("本次新建人員保持未配對、未啟用；既有人員的帳號、啟用狀態及主管設定保留。");
        Console.WriteLine($"批次結果：{resultPath}（資料庫稽核亦已保存）。");
        return 0;
    }

    // Keep every generated snapshot, including a failed validation, so absent/changed rows remain traceable.
    var historyDirectory = Path.Combine(outputDirectory, "history");
    Directory.CreateDirectory(historyDirectory);
    var serialized = JsonSerializer.Serialize(preview, jsonOptions);
    var historyPath = Path.Combine(historyDirectory, $"preview-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.json");
    await File.WriteAllTextAsync(historyPath, serialized, Encoding.UTF8);
    var reportPath = Path.Combine(outputDirectory, "preview.html");
    var temporaryReport = reportPath + ".tmp";
    await File.WriteAllTextAsync(temporaryReport, PreviewHtmlRenderer.Render(preview), Encoding.UTF8);
    File.Move(temporaryReport, reportPath, overwrite: true);
    // Invalid rows do not become the next comparison baseline.
    var errors = preview.People.Sum(x => x.Issues.Count(i => i.Severity == "Error"))
        + preview.Organizations.Count(x => x.Status == "Conflict");
    if (errors == 0)
    {
        var temporarySnapshot = snapshotPath + ".tmp";
        await File.WriteAllTextAsync(temporarySnapshot, serialized, Encoding.UTF8);
        File.Move(temporarySnapshot, snapshotPath, overwrite: true);
    }
    Console.WriteLine($"人員 {preview.People.Count} 筆；組織 {preview.Organizations.Count} 個；資料錯誤 {errors} 項。");
    Console.WriteLine($"資料庫比對：{(preview.DatabaseCompared ? "已完成（唯讀）" : "離線，尚未比對")}。未套用人員或組織。");
    Console.WriteLine($"預覽：{reportPath}");
    Console.WriteLine($"本次快照：{historyPath}");
    if (errors == 0) Console.WriteLine($"暫存基準：{snapshotPath}");
    return errors == 0 ? 0 : 2;
}
catch (Exception exception) when (exception is IOException or ArgumentException or JsonException or DbUpdateException
    or InvalidOperationException or Microsoft.Data.SqlClient.SqlException or System.Xml.XmlException)
{
    // Connection errors may contain server metadata; do not print credentials or connection strings.
    Console.Error.WriteLine(exception is DbUpdateException
        ? "資料庫套用發生版本、唯一性或關聯衝突；請確認資料庫稽核與來源後重試。"
        : exception is Microsoft.Data.SqlClient.SqlException
        ? "資料庫讀取失敗。請確認 LocalDB、資料庫及權限；本次不更新預覽。可用 --offline 明確產生未比對資料庫的結果。"
        : $"預覽未完成：{exception.Message}");
    return 1;
}

static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));

static string LocalConnectionString()
{
    var connectionString = Environment.GetEnvironmentVariable("APPROVALFLOW_PREVIEW_CONNECTION_STRING")
        ?? "Server=(localdb)\\MSSQLLocalDB;Database=ApprovalFlow;Trusted_Connection=True;TrustServerCertificate=True";
    var target = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(connectionString);
    if (!string.Equals(target.DataSource, "(localdb)\\MSSQLLocalDB", StringComparison.OrdinalIgnoreCase)
        || !string.Equals(target.InitialCatalog, "ApprovalFlow", StringComparison.OrdinalIgnoreCase))
        throw new InvalidOperationException("寫入功能僅允許本機 MSSQLLocalDB 的 ApprovalFlow 資料庫。");
    return connectionString;
}

static async Task<byte[]> ReadSharedFileAsync(string path)
{
    var before = File.GetLastWriteTimeUtc(path);
    await using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
    var length = file.Length;
    if (length > 25_000_000) throw new InvalidDataException("來源檔案超過 25 MB，請確認人員匯入來源。");
    using var buffer = new MemoryStream();
    await file.CopyToAsync(buffer);
    if (file.Length != length || before != File.GetLastWriteTimeUtc(path))
        throw new IOException("來源檔案在讀取期間被修改，請完成儲存後重試。");
    return buffer.ToArray();
}
