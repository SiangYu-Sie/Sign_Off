using ApprovalFlow.Application.PersonnelImport;

namespace ApprovalFlow.UnitTests.Application;

public sealed class PersonnelImportPlannerTests
{
    private static readonly OrganizationImportMap Map = new("org.pdf", true,
        [new("TLS-GM", "總經理室", null, []), new("TLS-SALES", "營業部", "TLS-GM", ["業務部"])]);

    [Fact]
    public void Preview_PreservesFiveDigitNumberAndMapsConfirmedAlias()
    {
        var result = Plan([new(24, "業務部", "99008", "測試人員", "test@example.com", "KH", "桃園")]);
        var person = Assert.Single(result.People);
        Assert.Equal("99008", person.EmployeeNumber);
        Assert.Equal("TLS-SALES", person.OrganizationCode);
        Assert.Equal("KH", person.Extension);
        Assert.Contains(person.Issues, x => x.Code == "EmployeeNumberFormat");
        Assert.Contains(person.Issues, x => x.Code == "DepartmentAlias");
        Assert.DoesNotContain(person.Issues, x => x.Severity == "Error");
    }

    [Fact]
    public void Preview_BlocksEveryRowWithDuplicateIdentifierOrEmailIgnoringCase()
    {
        var result = Plan([
            new(3, "營業部", "100001", "甲", "SAME@example.com", "", ""),
            new(4, "營業部", "100001", "乙", "same@example.com", "", "")]);
        Assert.All(result.People, p =>
        {
            Assert.Equal("Conflict", p.Change);
            Assert.Contains(p.Issues, x => x.Code == "DuplicateEmployeeNumber");
            Assert.Contains(p.Issues, x => x.Code == "DuplicateEmail");
        });
    }

    [Fact]
    public void Preview_ExistingEmailIsReviewOnlyNeverAutomaticIdentityMatch()
    {
        var account = new ExistingPersonnelAccount(Guid.NewGuid(), "TEST@EXAMPLE.COM", "舊姓名", "舊部門", false);
        var result = Plan([new(3, "營業部", "100001", "甲", "test@example.com", "", "")], [account]);
        var person = Assert.Single(result.People);
        Assert.Equal(account.Id, person.ExistingAccountId);
        Assert.Contains(person.Issues, x => x.Code == "ExistingAccountReview");
        Assert.Equal("New", person.Change); // New staging row, not an account creation instruction.
    }

    [Fact]
    public void Preview_RepeatIsUnchangedAndChangedValuesAreReported()
    {
        PersonnelSourceRow row = new(3, "業務部", "100001", "甲", "test@example.com", "300", "桃園");
        var first = Plan([row]);
        var second = Plan([row], previous: first.People);
        Assert.Equal("Unchanged", Assert.Single(second.People).Change);
        var third = Plan([row with { WorkLocation = "台中" }], previous: second.People);
        Assert.Equal("Updated", Assert.Single(third.People).Change);
        Assert.Equal(2, third.Organizations.Count);
    }

    [Fact]
    public void Preview_UnknownDepartmentAndMalformedEmailAreErrors()
    {
        var result = Plan([new(3, "不存在", "100001", "甲", "invalid", "", "")]);
        Assert.Equal("Conflict", Assert.Single(result.People).Change);
        Assert.Contains(result.People[0].Issues, x => x.Code == "UnknownDepartment");
        Assert.Contains(result.People[0].Issues, x => x.Code == "InvalidEmail");
    }

    [Fact]
    public void Preview_AbsentRowsAreFlaggedWithoutDeactivation()
    {
        var first = Plan([new(3, "營業部", "100001", "甲", "test@example.com", "", "")]);
        var next = Plan([], previous: first.People);
        Assert.Empty(next.People);
        Assert.Contains(next.Issues, x => x.Code == "AbsentFromSource");
    }

    [Fact]
    public void Map_RejectsCyclesAndAmbiguousAliases()
    {
        Assert.Throws<ArgumentException>(() => PersonnelImportPlanner.ValidateMap(new("org.pdf", true,
            [new("A", "甲", "B", []), new("B", "乙", "A", [])])));
        Assert.Throws<ArgumentException>(() => PersonnelImportPlanner.ValidateMap(new("org.pdf", true,
            [new("A", "甲", null, ["共用"]), new("B", "乙", "A", ["共用"])])));
    }

    [Fact]
    public void Map_RejectsMissingParent()
    {
        Assert.Throws<ArgumentException>(() => PersonnelImportPlanner.ValidateMap(new("org.pdf", true,
            [new("A", "甲", "MISSING", [])])));
    }

    private static PersonnelImportPreview Plan(IReadOnlyList<PersonnelSourceRow> rows,
        IReadOnlyList<ExistingPersonnelAccount>? accounts = null, IReadOnlyList<PersonnelStagingRow>? previous = null)
        => PersonnelImportPlanner.Create(rows, Map, accounts ?? [], [], previous ?? [],
            "source.xlsx", "人員", "hash", "pdfhash", "maphash", 0, true, DateTime.UtcNow);
}
