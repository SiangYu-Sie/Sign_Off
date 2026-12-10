using System.IO.Compression;
using System.Text;
using ApprovalFlow.Infrastructure.PersonnelImport;

namespace ApprovalFlow.UnitTests.Infrastructure;

public sealed class PersonnelWorkbookReaderTests
{
    [Fact]
    public void Reader_PreservesLeadingZeroAndSkipsFooterAndUnusedTelephoneColumns()
    {
        using var file = Workbook("""
            <row r="1"><c r="A1" t="inlineStr"><is><t>標題</t></is></c></row>
            <row r="2"><c r="A2" t="inlineStr"><is><t>部門</t></is></c><c r="B2" t="inlineStr"><is><t>員工編號</t></is></c><c r="C2" t="inlineStr"><is><t>員工姓名</t></is></c><c r="D2" t="inlineStr"><is><t>分機號</t></is></c><c r="E2" t="inlineStr"><is><t>私人電話</t></is></c><c r="G2" t="inlineStr"><is><t>E-mail address</t></is></c><c r="H2" t="inlineStr"><is><t>工作地</t></is></c></row>
            <row r="3"><c r="A3" t="inlineStr"><is><t>業務部</t></is></c><c r="B3" t="inlineStr"><is><t>099008</t></is></c><c r="C3" t="inlineStr"><is><t>甲</t></is></c><c r="D3" t="inlineStr"><is><t>KH</t></is></c><c r="E3" t="inlineStr"><is><t>PRIVATE</t></is></c><c r="G3" t="inlineStr"><is><t>a@example.com</t></is></c></row>
            <row r="4"><c r="C4" t="inlineStr"><is><t>辦公室</t></is></c></row>
            <row r="5"><c r="A5" t="inlineStr"><is><t>公司</t></is></c><c r="B5" t="inlineStr"><is><t>統編</t></is></c><c r="C5"><v>12345678</v></c></row>
            """);
        var result = PersonnelWorkbookReader.Read(file);
        var row = Assert.Single(result.Rows);
        Assert.Equal("099008", row.EmployeeNumber);
        Assert.Equal("KH", row.Extension);
        Assert.Equal(3, row.SourceRow);
        Assert.Equal(2, result.SkippedNonPersonnelRows);
        Assert.DoesNotContain("PRIVATE", System.Text.Json.JsonSerializer.Serialize(result));
    }

    [Fact]
    public void Reader_RejectsMissingHeadersInsteadOfReturningEmptySuccess()
    {
        using var file = Workbook("<row r=\"1\"><c r=\"A1\"><v>1</v></c></row>");
        Assert.Throws<InvalidDataException>(() => PersonnelWorkbookReader.Read(file));
    }

    private static MemoryStream Workbook(string rows)
    {
        var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
        {
            Write("xl/workbook.xml", """
                <workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><sheets><sheet name="大量先進智能" sheetId="1" r:id="rId1"/></sheets></workbook>
                """);
            Write("xl/_rels/workbook.xml.rels", """
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Target="worksheets/sheet1.xml"/></Relationships>
                """);
            Write("xl/worksheets/sheet1.xml", $"<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData>{rows}</sheetData></worksheet>");
            void Write(string name, string content)
            {
                using var writer = new StreamWriter(zip.CreateEntry(name).Open(), Encoding.UTF8);
                writer.Write(content);
            }
        }
        stream.Position = 0;
        return stream;
    }
}
