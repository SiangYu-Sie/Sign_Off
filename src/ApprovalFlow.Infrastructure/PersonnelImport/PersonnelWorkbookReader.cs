using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;
using ApprovalFlow.Application.PersonnelImport;

namespace ApprovalFlow.Infrastructure.PersonnelImport;

public sealed record PersonnelWorkbookReadResult(
    string SheetName, IReadOnlyList<PersonnelSourceRow> Rows, int SkippedNonPersonnelRows);

/// <summary>Reads the roster table only; private and mobile telephone columns are never retained.</summary>
public static class PersonnelWorkbookReader
{
    private static readonly XNamespace Spreadsheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace Relationships = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly string[] RequiredHeaders =
        ["部門", "員工編號", "員工姓名", "分機號", "E-mail address", "工作地"];

    public static PersonnelWorkbookReadResult Read(Stream input, string sheetName = "大量先進智能")
    {
        using var archive = new ZipArchive(input, ZipArchiveMode.Read, leaveOpen: true);
        var workbook = Load(archive, "xl/workbook.xml");
        var sheet = workbook.Descendants(Spreadsheet + "sheet")
            .SingleOrDefault(x => (string?)x.Attribute("name") == sheetName)
            ?? throw new InvalidDataException($"找不到人員工作表「{sheetName}」。");
        var relationId = (string?)sheet.Attribute(Relationships + "id");
        var relations = Load(archive, "xl/_rels/workbook.xml.rels");
        var target = relations.Root!.Elements().Single(x => (string?)x.Attribute("Id") == relationId);
        if ((string?)target.Attribute("TargetMode") == "External")
            throw new InvalidDataException("工作表不可連向外部來源。");
        var sheetTarget = (string?)target.Attribute("Target")
            ?? throw new InvalidDataException("工作表路徑缺失。");
        var partUri = new Uri(new Uri("https://xlsx.local/xl/workbook.xml"), sheetTarget);
        if (partUri.Host != "xlsx.local") throw new InvalidDataException("工作表路徑不合法。");
        var shared = archive.GetEntry("xl/sharedStrings.xml") is null ? []
            : Load(archive, "xl/sharedStrings.xml").Descendants(Spreadsheet + "si")
                .Select(x => string.Concat(x.Descendants(Spreadsheet + "t").Select(t => t.Value))).ToArray();
        var xml = Load(archive, partUri.AbsolutePath.TrimStart('/'));
        Dictionary<string, string>? columns = null;
        var people = new List<PersonnelSourceRow>();
        var skipped = 0;
        var tableEnded = false;
        foreach (var row in xml.Descendants(Spreadsheet + "sheetData").Elements(Spreadsheet + "row"))
        {
            var rowNumber = (int?)row.Attribute("r") ?? throw new InvalidDataException("缺少來源列號。");
            var cells = row.Elements(Spreadsheet + "c").ToDictionary(
                c => string.Concat(((string?)c.Attribute("r") ?? "").TakeWhile(char.IsLetter)),
                c => Value(c, shared));
            if (columns is null)
            {
                if (!RequiredHeaders.All(h => cells.Values.Count(v => v.Trim() == h) == 1)) continue;
                columns = RequiredHeaders.ToDictionary(h => h, h => cells.Single(x => x.Value.Trim() == h).Key);
                continue;
            }
            string Get(string header) => cells.GetValueOrDefault(columns[header], "").Trim();
            var employeeNumber = Get("員工編號");
            var email = Get("E-mail address");
            var name = Get("員工姓名");
            var department = Get("部門");
            var candidate = employeeNumber.Length > 0 && employeeNumber.All(char.IsAsciiDigit)
                || email.Contains('@')
                || !tableEnded && department.Length > 0 && name.Length > 0;
            if (!candidate)
            {
                if (cells.Values.Any(v => !string.IsNullOrWhiteSpace(v))) skipped++;
                if (people.Count > 0) tableEnded = true;
                continue;
            }
            // A contiguous table ends before addresses and footnotes. Do not silently lose later personnel.
            if (tableEnded) throw new InvalidDataException($"第 {rowNumber} 列在人員表結束後仍像人員資料，請整理表格後重試。");
            people.Add(new(rowNumber, department, employeeNumber, name, email, Get("分機號"), Get("工作地")));
        }
        if (columns is null || people.Count == 0) throw new InvalidDataException("找不到有效人員表頭或資料。");
        return new(sheetName, people, skipped);
    }

    private static string Value(XElement cell, string[] shared)
    {
        var type = (string?)cell.Attribute("t");
        if (type == "inlineStr") return string.Concat(cell.Descendants(Spreadsheet + "t").Select(x => x.Value));
        var raw = cell.Element(Spreadsheet + "v")?.Value ?? "";
        if (type != "s") return raw;
        if (!int.TryParse(raw, out var index) || index < 0 || index >= shared.Length)
            throw new InvalidDataException("Excel 共用文字索引不合法。");
        return shared[index];
    }

    private static XDocument Load(ZipArchive archive, string part)
    {
        var entry = archive.GetEntry(part) ?? throw new InvalidDataException($"Excel 缺少 {part}。");
        if (entry.Length > 20_000_000) throw new InvalidDataException("Excel 內容超出人員匯入大小限制。");
        using var stream = entry.Open();
        using var reader = XmlReader.Create(stream, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 20_000_000
        });
        return XDocument.Load(reader);
    }
}
