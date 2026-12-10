using ApprovalFlow.Application.Routing;
using ApprovalFlow.Domain.Enums;

namespace ApprovalFlow.UnitTests.Routing;

public sealed class ApprovalRouteResolverTests
{
    private readonly ApprovalRouteResolver _resolver = new();

    [Fact]
    public void Resolve_SkipsDuplicateAndApplicantApprovers()
    {
        var applicantId = Guid.NewGuid();
        var managerId = Guid.NewGuid();
        var definitions = new[]
        {
            Step(1, "直屬主管", WorkflowAssigneeType.DirectManager),
            Step(2, "部門主管", WorkflowAssigneeType.DepartmentManager),
            Step(3, "指定申請人", WorkflowAssigneeType.SpecificUser, applicantId)
        };

        var result = _resolver.Resolve(
            definitions,
            Context(applicantId, managerId, managerId, Guid.NewGuid()));

        Assert.Equal([managerId], result.ApproverIds);
        Assert.Equal("直屬主管", result.Steps[0].Name);
    }

    [Theory]
    [InlineData(50000, 2)]
    [InlineData(50000.01, 3)]
    public void Resolve_UsesGenericFieldCondition(decimal total, int expectedSteps)
    {
        var definitions = new[]
        {
            Step(1, "直屬主管", WorkflowAssigneeType.DirectManager),
            Step(2, "部門主管", WorkflowAssigneeType.DepartmentManager),
            new WorkflowRouteStepDefinition(
                3,
                "最高組織主管",
                WorkflowAssigneeType.RootOrganizationManager,
                null,
                [
                    new WorkflowRouteCondition(
                        "purchase.totalAmount",
                        WorkflowConditionOperator.GreaterThan,
                        "50000")
                ])
        };

        var result = _resolver.Resolve(
            definitions,
            Context(
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                new Dictionary<string, object?>
                {
                    ["purchase.totalAmount"] = total
                }));

        Assert.Equal(expectedSteps, result.Steps.Count);
    }

    [Fact]
    public void Resolve_AllowsDifferentFormsToUseDifferentFields()
    {
        var rootManagerId = Guid.NewGuid();
        var definitions = new[]
        {
            new WorkflowRouteStepDefinition(
                1,
                "長假複核",
                WorkflowAssigneeType.RootOrganizationManager,
                null,
                [
                    new WorkflowRouteCondition(
                        "leave.hours",
                        WorkflowConditionOperator.GreaterThanOrEqual,
                        "24")
                ])
        };

        var result = _resolver.Resolve(
            definitions,
            Context(
                Guid.NewGuid(),
                null,
                null,
                rootManagerId,
                new Dictionary<string, object?> { ["leave.hours"] = 24m }));

        Assert.Equal(rootManagerId, Assert.Single(result.Steps).ApproverId);
    }

    private static WorkflowRouteStepDefinition Step(
        int sequence,
        string name,
        WorkflowAssigneeType assigneeType,
        Guid? assigneeUserId = null) =>
        new(sequence, name, assigneeType, assigneeUserId, []);

    private static WorkflowRouteContext Context(
        Guid applicantId,
        Guid? directManagerId,
        Guid? departmentManagerId,
        Guid? rootManagerId,
        IReadOnlyDictionary<string, object?>? values = null) =>
        new(
            applicantId,
            directManagerId,
            departmentManagerId,
            rootManagerId,
            values ?? new Dictionary<string, object?>());
}
