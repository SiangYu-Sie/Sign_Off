using ApprovalFlow.Domain.Entities;

namespace ApprovalFlow.UnitTests.Domain;

public sealed class OrganizationUnitTests
{
    [Fact]
    public void Update_RejectsSelfAsParent()
    {
        var unit = new OrganizationUnit("RD", "研發部");

        Assert.Throws<ArgumentException>(() =>
            unit.Update("RD", "研發部", unit.Id, null));
    }

    [Fact]
    public void Update_TrimsCodeAndName()
    {
        var unit = new OrganizationUnit("RD", "研發部");

        unit.Update(" RD2 ", " 產品研發部 ", null, null);

        Assert.Equal("RD2", unit.Code);
        Assert.Equal("產品研發部", unit.Name);
    }
}
