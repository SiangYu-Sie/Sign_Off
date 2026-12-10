using System.Net.Mail;
using System.Text.RegularExpressions;

namespace ApprovalFlow.Application.PersonnelImport;

public static partial class PersonnelImportPlanner
{
    public static PersonnelImportPreview Create(
        IReadOnlyList<PersonnelSourceRow> source,
        OrganizationImportMap map,
        IReadOnlyList<ExistingPersonnelAccount> accounts,
        IReadOnlyList<ExistingOrganization> existingOrganizations,
        IReadOnlyList<PersonnelStagingRow> previous,
        string sourceFile,
        string sourceSheet,
        string sourceSha256,
        string organizationSourceSha256,
        string organizationMapSha256,
        int skippedRows,
        bool databaseCompared,
        DateTime generatedAtUtc)
    {
        ValidateMap(map);
        var nodes = map.Nodes.ToDictionary(x => x.Code, StringComparer.OrdinalIgnoreCase);
        var aliases = new Dictionary<string, OrganizationImportNode>(StringComparer.OrdinalIgnoreCase);
        foreach (var node in map.Nodes)
            foreach (var name in node.Aliases.Prepend(node.Name))
                aliases[name.Trim()] = node;

        var rows = source.Select(x => x with
        {
            Department = x.Department.Trim(),
            EmployeeNumber = x.EmployeeNumber.Trim(),
            DisplayName = x.DisplayName.Trim(),
            Email = x.Email.Trim().ToLowerInvariant(),
            Extension = x.Extension.Trim(),
            WorkLocation = x.WorkLocation.Trim()
        }).ToList();
        var duplicateNumbers = DuplicateKeys(rows.Select(x => x.EmployeeNumber));
        var duplicateEmails = DuplicateKeys(rows.Select(x => x.Email));
        var previousByNumber = previous
            .GroupBy(x => x.EmployeeNumber, StringComparer.OrdinalIgnoreCase)
            .Where(x => x.Count() == 1)
            .ToDictionary(x => x.Key, x => x.Single(), StringComparer.OrdinalIgnoreCase);

        var people = new List<PersonnelStagingRow>();
        foreach (var row in rows)
        {
            var issues = new List<PersonnelImportIssue>();
            void Error(string code, string message) => issues.Add(new("Error", code, message));
            if (string.IsNullOrWhiteSpace(row.EmployeeNumber)) Error("MissingEmployeeNumber", "缺少員工編號。");
            else if (!EmployeeNumberPattern().IsMatch(row.EmployeeNumber))
                issues.Add(new("Warning", "EmployeeNumberFormat", "員工編號非六碼，請確認原值；未自行補零。"));
            if (row.EmployeeNumber.Length > 30) Error("EmployeeNumberTooLong", "員工編號超過 30 字元。");
            if (string.IsNullOrWhiteSpace(row.DisplayName) || row.DisplayName.Length > 100)
                Error("InvalidName", "姓名必填且不得超過 100 字元。");
            if (!MailAddress.TryCreate(row.Email, out var address)
                || !string.Equals(address.Address, row.Email, StringComparison.OrdinalIgnoreCase)
                || row.Email.Length > 256)
                Error("InvalidEmail", "Email 格式錯誤或超過 256 字元。");
            if (duplicateNumbers.Contains(row.EmployeeNumber)) Error("DuplicateEmployeeNumber", "來源員工編號重複，不能直接套用。");
            if (duplicateEmails.Contains(row.Email)) Error("DuplicateEmail", "來源 Email 重複，不能直接套用。");
            aliases.TryGetValue(row.Department, out var organization);
            if (organization is null) Error("UnknownDepartment", "部門沒有組織圖對照，需補充或確認。");
            else if (!string.Equals(row.Department, organization.Name, StringComparison.Ordinal))
                issues.Add(new("Info", "DepartmentAlias", $"已確認別名，對應「{organization.Name}」。"));

            var matches = accounts.Where(x => string.Equals(
                x.Email.Trim(), row.Email, StringComparison.OrdinalIgnoreCase)).ToList();
            if (matches.Count > 1) Error("AmbiguousAccount", "現有多個帳號使用相同 Email，需人工處理。");
            else if (matches.Count == 1 && matches[0].EmployeeNumber == row.EmployeeNumber)
                issues.Add(new("Info", "ExistingEmployee", "員工編號與 Email 對應既有人員；此預覽不更動帳號與主管。"));
            else if (matches.Count == 1)
                issues.Add(new("Warning", "ExistingAccountReview", "Email 對應既有帳號，需確認員工編號及身分；不自動合併或覆寫綁定。"));

            var change = "New";
            if (previousByNumber.TryGetValue(row.EmployeeNumber, out var old))
            {
                change = old.DisplayName == row.DisplayName
                    && string.Equals(old.Email, row.Email, StringComparison.OrdinalIgnoreCase)
                    && old.OrganizationCode == organization?.Code
                    && old.SourceDepartment == row.Department
                    && old.Extension == row.Extension
                    && old.WorkLocation == row.WorkLocation ? "Unchanged" : "Updated";
            }
            if (issues.Any(x => x.Severity == "Error")) change = "Conflict";
            people.Add(new(
                row.SourceRow, row.Department, organization?.Code, organization?.Name,
                row.EmployeeNumber, row.DisplayName, row.Email, row.Extension, row.WorkLocation,
                change, matches.Count == 1 ? matches[0].Id : null, issues));
        }

        var organizations = map.Nodes.Select(node =>
        {
            var issues = new List<PersonnelImportIssue>();
            var matches = existingOrganizations.Where(x =>
                string.Equals(x.Code, node.Code, StringComparison.OrdinalIgnoreCase)
                || node.Aliases.Prepend(node.Name).Any(n =>
                    string.Equals(n, x.Name.Trim(), StringComparison.OrdinalIgnoreCase))).ToList();
            if (matches.Count > 0)
                issues.Add(new("Warning", "ExistingOrganizationReview", "現有組織的名稱或代碼相符，需確認代碼、歸屬與識別後再套用。"));
            if (node.ParentNeedsConfirmation)
                issues.Add(new("Warning", "ParentNeedsConfirmation", "側向連線暫按總經理室建立預覽，行政歸屬仍待確認。"));
            return new OrganizationPreviewRow(
                node.Code, node.Name, node.ParentCode,
                node.ParentCode is null ? null : nodes[node.ParentCode].Name,
                people.Count(x => x.OrganizationCode == node.Code),
                matches.Count > 1 ? "Conflict" : matches.Count == 1 ? "Review" : "New",
                node.Aliases, issues);
        }).ToList();

        var globalIssues = new List<PersonnelImportIssue>
        {
            new("Info", "StagingOnly", "本次僅產生匯入暫存預覽，不藉此新增、更新或停用系統帳號；帳號及主管狀態請至管理畫面檢視。")
        };
        if (!databaseCompared)
            globalIssues.Add(new("Warning", "DatabaseNotCompared", "離線模式：未比對資料庫，不能視為已排除既有資料衝突。"));
        if (map.CodesAreProposed)
            globalIssues.Add(new("Warning", "ProposedCodes", "組織代碼為系統提出的穩定代碼草案，顯示名稱採組織圖名稱，可於套用前調整。"));
        var currentNumbers = rows.Select(x => x.EmployeeNumber).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var missingCount = previous.Count(x => !currentNumbers.Contains(x.EmployeeNumber));
        if (missingCount > 0)
            globalIssues.Add(new("Warning", "AbsentFromSource", $"前次暫存有 {missingCount} 人未出現在本次來源；未自動停用任何人員，請查閱前次快照。"));
        return new(1, sourceFile, sourceSheet, sourceSha256, map.SourceFile,
            organizationSourceSha256, organizationMapSha256, generatedAtUtc, databaseCompared,
            map.CodesAreProposed, skippedRows, people, organizations, globalIssues);
    }

    public static void ValidateMap(OrganizationImportMap map)
    {
        if (string.IsNullOrWhiteSpace(map.SourceFile) || map.Nodes is null || map.Nodes.Count == 0)
            throw new ArgumentException("組織來源檔名與節點不得為空。");
        var codes = new Dictionary<string, OrganizationImportNode>(StringComparer.OrdinalIgnoreCase);
        var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var node in map.Nodes)
        {
            if (node is null || node.Aliases is null || string.IsNullOrWhiteSpace(node.Code)
                || !OrganizationCodePattern().IsMatch(node.Code) || string.IsNullOrWhiteSpace(node.Name)
                || node.Name.Length > 100 || !codes.TryAdd(node.Code, node))
                throw new ArgumentException("組織代碼或名稱不合法，或代碼重複。");
            foreach (var name in node.Aliases.Prepend(node.Name))
            {
                if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("部門名稱或別名不得空白。");
                if (names.TryGetValue(name.Trim(), out var code) && code != node.Code)
                    throw new ArgumentException($"部門別名「{name}」對應多個單位。");
                names[name.Trim()] = node.Code;
            }
        }
        foreach (var node in map.Nodes)
        {
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var current = node;
            while (true)
            {
                if (!visited.Add(current.Code)) throw new ArgumentException("組織階層形成循環。");
                if (current.ParentCode is null) break;
                if (!codes.TryGetValue(current.ParentCode, out current!))
                    throw new ArgumentException("組織的上層代碼不存在。");
            }
        }
    }

    private static HashSet<string> DuplicateKeys(IEnumerable<string> values) => values
        .Where(x => !string.IsNullOrWhiteSpace(x))
        .GroupBy(x => x, StringComparer.OrdinalIgnoreCase).Where(x => x.Count() > 1)
        .Select(x => x.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);

    [GeneratedRegex("^[0-9]{6}$")]
    private static partial Regex EmployeeNumberPattern();

    [GeneratedRegex("^[A-Z][A-Z0-9-]{0,29}$")]
    private static partial Regex OrganizationCodePattern();
}
